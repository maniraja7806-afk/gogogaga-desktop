using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Security;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

namespace GogoGaga.FileTransfer.Services;

public sealed class SharedDropFile
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
}

public sealed class ActiveTransferProgress
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string FileName { get; init; } = string.Empty;
    public long TotalBytes { get; init; }
    public long BytesTransferred { get; set; }
    public double ProgressPercent => TotalBytes > 0 ? Math.Clamp((double)BytesTransferred / TotalBytes * 100.0, 0, 100) : 0;
    public TransferDirection Direction { get; init; }
    public TransferStatus Status { get; set; } = TransferStatus.InProgress;
    public string PeerInfo { get; init; } = string.Empty;
    public string LocalPath { get; init; } = string.Empty;
    public string? ErrorMessage { get; set; }
    internal CancellationTokenSource? Cts { get; set; }
}

public sealed class GogoDropServer : IAsyncDisposable
{
    private readonly IStorageRepository _repository;
    private readonly IActivityBus _activityBus;
    private readonly ConcurrentDictionary<string, SharedDropFile> _sharedFiles = new();
    private readonly ConcurrentDictionary<string, ActiveTransferProgress> _activeTransfers = new();

    private WebApplication? _app;
    private System.Timers.Timer? _expiryTimer;

    public bool IsRunning { get; private set; }
    public string SessionToken { get; private set; } = string.Empty;
    public string ShareUrl { get; private set; } = string.Empty;
    public DateTime? ExpiresAtUtc { get; private set; }
    public long MaxFileSizeBytes { get; set; } = 500L * 1024 * 1024; // 500 MB default
    public string InboxDirectory { get; set; } = AppPaths.DropInboxDirectory;

    public bool AllowClipboardSync { get; set; }
    public string SharedClipboardText { get; private set; } = string.Empty;
    public byte[]? SharedClipboardImagePng { get; private set; }

    public event EventHandler? StateChanged;
    public event EventHandler<ActiveTransferProgress>? TransferUpdated;
    public event EventHandler<(string Kind, string Content, string Peer)>? ClipboardReceived;
    public event EventHandler<PairedDeviceRecord>? DevicePaired;

    public GogoDropServer(IStorageRepository repository, IActivityBus activityBus)
    {
        _repository = repository;
        _activityBus = activityBus;
    }

    public IReadOnlyCollection<SharedDropFile> SharedFiles => _sharedFiles.Values.ToList();
    public IReadOnlyCollection<ActiveTransferProgress> ActiveTransfers => _activeTransfers.Values.ToList();

    public void AddSharedFile(string filePath)
    {
        if (!File.Exists(filePath)) return;
        var fi = new FileInfo(filePath);
        var item = new SharedDropFile
        {
            FilePath = fi.FullName,
            FileName = fi.Name,
            FileSizeBytes = fi.Length
        };
        _sharedFiles[item.Id] = item;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetClipboardTextForDevices(string text)
    {
        SharedClipboardText = text ?? string.Empty;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetClipboardImageForDevices(byte[]? pngBytes)
    {
        SharedClipboardImagePng = pngBytes;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RemoveSharedFile(string fileId)
    {
        _sharedFiles.TryRemove(fileId, out _);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSharedFiles()
    {
        _sharedFiles.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CancelTransfer(string transferId)
    {
        if (_activeTransfers.TryGetValue(transferId, out var t))
        {
            t.Cts?.Cancel();
            t.Status = TransferStatus.Cancelled;
            TransferUpdated?.Invoke(this, t);
        }
    }

    public async Task<string> StartSessionAsync(int sessionMinutes = 30, bool bindLanIp = true)
    {
        await StopSessionAsync();

        Directory.CreateDirectory(InboxDirectory);
        SessionToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        var lanIp = LocalNetworkHelper.GetPreferredLanIpAddress();
        int port = LocalNetworkHelper.FindAvailablePort(52480);
        var bindIp = bindLanIp && IPAddress.TryParse(lanIp, out var parsed) ? parsed : IPAddress.Loopback;

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(opts =>
        {
            opts.Limits.MaxRequestBodySize = MaxFileSizeBytes;
            opts.Listen(bindIp, port);
            if (!bindIp.Equals(IPAddress.Loopback))
            {
                opts.Listen(IPAddress.Loopback, port);
            }
        });

        var app = builder.Build();

        app.Use(async (ctx, next) =>
        {
            var token = ctx.Request.Query["token"].ToString();
            if (string.IsNullOrEmpty(token))
                token = ctx.Request.Headers["X-Drop-Token"].ToString();

            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(token),
                Encoding.UTF8.GetBytes(SessionToken)))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsync("Invalid or expired GogoGaga Drop session token.");
                return;
            }
            await next();
        });

        app.MapGet("/drop", (HttpContext ctx) =>
        {
            var html = BuildMobileWebUiHtml(SessionToken, MaxFileSizeBytes);
            return Results.Content(html, "text/html; charset=utf-8");
        });

        app.MapGet("/api/drop/files", () =>
        {
            var list = _sharedFiles.Values
                .Where(f => File.Exists(f.FilePath))
                .Select(f => new { f.Id, f.FileName, f.FileSizeBytes })
                .ToList();
            return Results.Ok(list);
        });

        app.MapGet("/api/drop/download/{fileId}", async (string fileId, HttpContext ctx) =>
        {
            if (!_sharedFiles.TryGetValue(fileId, out var shared) || !File.Exists(shared.FilePath))
                return Results.NotFound("Shared file not found.");

            var transfer = new ActiveTransferProgress
            {
                FileName = shared.FileName,
                TotalBytes = shared.FileSizeBytes,
                Direction = TransferDirection.Download,
                PeerInfo = ctx.Connection.RemoteIpAddress?.ToString() ?? "Mobile",
                LocalPath = shared.FilePath,
                Cts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted)
            };
            _activeTransfers[transfer.Id] = transfer;
            TransferUpdated?.Invoke(this, transfer);
            _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", $"Sending {shared.FileName}", MascotExpression.Downloading, 2000, IsPersistentState: true));

            try
            {
                ctx.Response.Headers.ContentDisposition = $"attachment; filename=\"{Uri.EscapeDataString(shared.FileName)}\"";
                ctx.Response.ContentType = "application/octet-stream";
                ctx.Response.ContentLength = shared.FileSizeBytes;

                await using var fs = new FileStream(shared.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
                var buffer = new byte[65536];
                int read;
                while ((read = await fs.ReadAsync(buffer, transfer.Cts.Token)) > 0)
                {
                    await ctx.Response.Body.WriteAsync(buffer.AsMemory(0, read), transfer.Cts.Token);
                    transfer.BytesTransferred += read;
                    TransferUpdated?.Invoke(this, transfer);
                }

                transfer.Status = TransferStatus.Completed;
                await RecordTransferAsync(transfer);
                _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", $"Sent {shared.FileName}", MascotExpression.Excited, 2600));
                _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", "Idle", MascotExpression.Neutral, 0, IsPersistentState: true));
                return Results.Empty;
            }
            catch (OperationCanceledException)
            {
                transfer.Status = TransferStatus.Cancelled;
                await RecordTransferAsync(transfer);
                _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", "Idle", MascotExpression.Neutral, 0, IsPersistentState: true));
                return Results.StatusCode(StatusCodes.Status499ClientClosedRequest);
            }
            catch (Exception ex)
            {
                transfer.Status = TransferStatus.Failed;
                transfer.ErrorMessage = ex.Message;
                await RecordTransferAsync(transfer);
                _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", "Idle", MascotExpression.Neutral, 0, IsPersistentState: true));
                return Results.Problem(ex.Message);
            }
            finally
            {
                TransferUpdated?.Invoke(this, transfer);
            }
        });

        app.MapPost("/api/drop/upload", async (HttpContext ctx) =>
        {
            var formFeature = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (formFeature != null) formFeature.MaxRequestBodySize = MaxFileSizeBytes;

            var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
            if (form.Files.Count == 0)
                return Results.BadRequest("No files uploaded.");

            var saved = new List<object>();
            foreach (var file in form.Files)
            {
                if (file.Length > MaxFileSizeBytes)
                    return Results.BadRequest($"File {file.FileName} exceeds max limit of {MaxFileSizeBytes / (1024 * 1024)} MB.");

                var safeName = SensitiveContentFilter.SanitizeFileName(file.FileName);
                var destPath = Path.Combine(InboxDirectory, safeName);
                if (!SensitiveContentFilter.IsPathInsideDirectory(destPath, InboxDirectory))
                    return Results.BadRequest("Invalid file path.");

                destPath = GetUniqueFilePath(destPath);

                var transfer = new ActiveTransferProgress
                {
                    FileName = Path.GetFileName(destPath),
                    TotalBytes = file.Length,
                    Direction = TransferDirection.Upload,
                    PeerInfo = ctx.Connection.RemoteIpAddress?.ToString() ?? "Mobile",
                    LocalPath = destPath,
                    Cts = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted)
                };
                _activeTransfers[transfer.Id] = transfer;
                TransferUpdated?.Invoke(this, transfer);
                _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", $"Receiving {transfer.FileName}", MascotExpression.Downloading, 2000, IsPersistentState: true));

                try
                {
                    await using var source = file.OpenReadStream();
                    await using var target = new FileStream(destPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, useAsync: true);
                    var buffer = new byte[65536];
                    int read;
                    while ((read = await source.ReadAsync(buffer, transfer.Cts.Token)) > 0)
                    {
                        await target.WriteAsync(buffer.AsMemory(0, read), transfer.Cts.Token);
                        transfer.BytesTransferred += read;
                        TransferUpdated?.Invoke(this, transfer);
                    }

                    transfer.Status = TransferStatus.Completed;
                    await RecordTransferAsync(transfer);
                    saved.Add(new { transfer.FileName, transfer.TotalBytes, destPath });
                }
                catch (OperationCanceledException)
                {
                    transfer.Status = TransferStatus.Cancelled;
                    try { File.Delete(destPath); } catch { }
                    await RecordTransferAsync(transfer);
                    return Results.StatusCode(499);
                }
                catch (Exception ex)
                {
                    transfer.Status = TransferStatus.Failed;
                    transfer.ErrorMessage = ex.Message;
                    try { File.Delete(destPath); } catch { }
                    await RecordTransferAsync(transfer);
                    return Results.Problem(ex.Message);
                }
                finally
                {
                    TransferUpdated?.Invoke(this, transfer);
                }
            }

            _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", $"Received {saved.Count} file(s)", MascotExpression.Excited, 2800));
            _activityBus.Publish(new AppActivityEvent("GogoGaga Drop", "Idle", MascotExpression.Neutral, 0, IsPersistentState: true));
            return Results.Ok(new { uploaded = saved });
        });

        app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            string deviceName = ctx.Request.Query["device"].ToString();
            if (string.IsNullOrWhiteSpace(deviceName))
                deviceName = $"Mobile ({ctx.Connection.RemoteIpAddress?.ToString() ?? "LAN"})";

            var hashHex = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SessionToken)));
            var rec = new PairedDeviceRecord
            {
                DeviceName = deviceName.Trim(),
                TokenHash = hashHex,
                PairedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = ExpiresAtUtc ?? DateTime.UtcNow.AddHours(24),
                AllowClipboardSync = AllowClipboardSync
            };
            await _repository.UpsertPairedDeviceAsync(rec);
            DevicePaired?.Invoke(this, rec);
            return Results.Ok(new { rec.Id, rec.DeviceName, rec.ExpiresAtUtc, rec.AllowClipboardSync });
        });

        app.MapGet("/api/clipboard", () =>
        {
            if (!AllowClipboardSync)
                return Results.Json(new { enabled = false, text = string.Empty, hasImage = false });

            return Results.Ok(new
            {
                enabled = true,
                text = SharedClipboardText,
                hasImage = SharedClipboardImagePng is { Length: > 0 }
            });
        });

        app.MapGet("/api/clipboard/image", () =>
        {
            if (!AllowClipboardSync || SharedClipboardImagePng is not { Length: > 0 })
                return Results.NotFound();
            return Results.File(SharedClipboardImagePng, "image/png", "clipboard.png");
        });

        app.MapPost("/api/clipboard", async (HttpContext ctx) =>
        {
            if (!AllowClipboardSync)
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
            var body = await reader.ReadToEndAsync(ctx.RequestAborted);
            if (string.IsNullOrWhiteSpace(body))
                return Results.BadRequest("Clipboard text cannot be empty.");

            string kind = Uri.TryCreate(body.Trim(), UriKind.Absolute, out _) ? "Link" : "Text";
            string peer = ctx.Connection.RemoteIpAddress?.ToString() ?? "Phone";
            SharedClipboardText = body;
            ClipboardReceived?.Invoke(this, (kind, body, peer));
            _activityBus.Publish(new AppActivityEvent("Cross-Device Clipboard", $"Received {kind} from {peer}", MascotExpression.Happy, 2200));
            return Results.Ok(new { received = true, kind, length = body.Length });
        });

        await app.StartAsync();
        _app = app;
        IsRunning = true;
        ShareUrl = $"http://{bindIp}:{port}/drop?token={SessionToken}";
        ExpiresAtUtc = DateTime.UtcNow.AddMinutes(Math.Clamp(sessionMinutes, 1, 240));

        _expiryTimer = new System.Timers.Timer(Math.Clamp(sessionMinutes, 1, 240) * 60_000.0) { AutoReset = false };
        _expiryTimer.Elapsed += async (_, _) => await StopSessionAsync();
        _expiryTimer.Start();

        StateChanged?.Invoke(this, EventArgs.Empty);
        return ShareUrl;
    }

    public async Task StopSessionAsync()
    {
        _expiryTimer?.Stop();
        _expiryTimer?.Dispose();
        _expiryTimer = null;

        foreach (var t in _activeTransfers.Values)
        {
            if (t.Status == TransferStatus.InProgress)
                t.Cts?.Cancel();
        }

        if (_app != null)
        {
            try { await _app.StopAsync(); } catch { }
            try { await _app.DisposeAsync(); } catch { }
            _app = null;
        }

        IsRunning = false;
        SessionToken = string.Empty;
        ShareUrl = string.Empty;
        ExpiresAtUtc = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public byte[] GetSessionQrCodePng()
        => string.IsNullOrEmpty(ShareUrl) ? [] : LocalNetworkHelper.GenerateQrCodePng(ShareUrl);

    private async Task RecordTransferAsync(ActiveTransferProgress transfer)
    {
        try
        {
            await _repository.AddTransferRecordAsync(new TransferRecord
            {
                Id = transfer.Id,
                FileName = transfer.FileName,
                FileSizeBytes = transfer.TotalBytes,
                Direction = transfer.Direction,
                Status = transfer.Status,
                PeerInfo = transfer.PeerInfo,
                LocalPath = transfer.LocalPath,
                ErrorMessage = transfer.ErrorMessage,
                CreatedAtUtc = DateTime.UtcNow
            });
        }
        catch { }
    }

    private static string GetUniqueFilePath(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        int i = 1;
        string candidate;
        do
        {
            candidate = Path.Combine(dir, $"{name} ({i++}){ext}");
        } while (File.Exists(candidate));
        return candidate;
    }

    private static string BuildMobileWebUiHtml(string token, long maxBytes)
    {
        long maxMb = Math.Max(1, maxBytes / (1024 * 1024));
        return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>GogoGaga Drop</title>
  <style>
    body { font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; background: #0f172a; color: #f8fafc; margin: 0; padding: 20px; }
    .card { max-width: 520px; margin: 0 auto; background: #1e293b; border-radius: 18px; padding: 20px; box-shadow: 0 12px 32px rgba(0,0,0,0.4); border: 1px solid #334155; }
    h1 { margin: 0 0 6px; font-size: 22px; color: #38bdf8; }
    p { color: #94a3b8; font-size: 14px; margin: 0 0 16px; }
    .btn { display: inline-block; background: linear-gradient(135deg, #6366f1, #38bdf8); color: #fff; border: none; border-radius: 12px; padding: 12px 18px; font-weight: 600; cursor: pointer; width: 100%; font-size: 15px; }
    .file-row { display: flex; justify-content: space-between; align-items: center; padding: 10px 12px; background: #0f172a; border-radius: 10px; margin-top: 8px; }
    .dl { color: #38bdf8; text-decoration: none; font-weight: 600; }
    progress { width: 100%; height: 10px; margin-top: 12px; display: none; }
    #status { margin-top: 10px; font-size: 13px; color: #cbd5e1; }
  </style>
</head>
<body>
  <div class="card">
    <h1>GogoGaga Drop</h1>
    <p>Local Wi-Fi transfer • Max {{maxMb}} MB per file</p>
    <input type="file" id="fileInput" multiple style="margin-bottom: 12px; width: 100%;" />
    <button class="btn" onclick="uploadFiles()">Send to Windows PC</button>
    <progress id="prog" value="0" max="100"></progress>
    <div id="status"></div>
    <h3 style="margin-top: 22px; font-size: 16px;">Files shared from PC</h3>
    <div id="pcFiles">Loading...</div>
    <h3 style="margin-top: 22px; font-size: 16px;">Cross-Device Clipboard &amp; Pairing</h3>
    <button class="btn" style="background:#334155;margin-bottom:10px;" onclick="pairThisDevice()">Pair This Phone as Trusted Device</button>
    <div id="clipPanel" style="display:none;">
      <textarea id="clipBox" rows="3" style="width:100%;box-sizing:border-box;background:#0f172a;color:#f8fafc;border:1px solid #334155;border-radius:10px;padding:8px;margin-bottom:8px;" placeholder="Paste text or link to send to PC..."></textarea>
      <div style="display:flex;gap:8px;">
        <button class="btn" onclick="sendClipboard()">Send to PC Clipboard</button>
        <button class="btn" style="background:#0f172a;border:1px solid #38bdf8;" onclick="fetchClipboard()">Pull from PC</button>
      </div>
    </div>
    <div id="clipStatus" style="margin-top:8px;font-size:12px;color:#94a3b8;"></div>
  </div>
  <script>
    const token = "{{token}}";
    async function loadClipboardState() {
      try {
        const res = await fetch('/api/clipboard?token=' + encodeURIComponent(token));
        const data = await res.json();
        document.getElementById('clipPanel').style.display = data.enabled ? 'block' : 'none';
        if (data.enabled && data.text) document.getElementById('clipBox').value = data.text;
        document.getElementById('clipStatus').textContent = data.enabled ? 'Cross-device clipboard active' : 'Clipboard sync disabled on PC (enable explicit consent in GogoGaga).';
      } catch {}
    }
    async function pairThisDevice() {
      const name = encodeURIComponent(navigator.userAgent.includes('Android') ? 'Android Phone' : navigator.userAgent.includes('iPhone') ? 'iPhone' : 'Mobile Browser');
      const res = await fetch('/api/pair?token=' + encodeURIComponent(token) + '&device=' + name, { method: 'POST' });
      document.getElementById('clipStatus').textContent = res.ok ? 'Device paired with GogoGaga!' : 'Pairing failed.';
    }
    async function sendClipboard() {
      const txt = document.getElementById('clipBox').value;
      const res = await fetch('/api/clipboard?token=' + encodeURIComponent(token), { method: 'POST', body: txt });
      document.getElementById('clipStatus').textContent = res.ok ? 'Sent to PC clipboard!' : 'Blocked or failed.';
    }
    async function fetchClipboard() {
      await loadClipboardState();
    }
    async function loadFiles() {
      const res = await fetch('/api/drop/files?token=' + encodeURIComponent(token));
      const files = await res.json();
      const el = document.getElementById('pcFiles');
      if (!files.length) { el.innerHTML = '<p>No files currently shared from PC.</p>'; return; }
      el.innerHTML = files.map(f =>
        `<div class="file-row"><span>${escapeHtml(f.fileName)} (${(f.fileSizeBytes/1024).toFixed(1)} KB)</span>
         <a class="dl" href="/api/drop/download/${f.id}?token=${encodeURIComponent(token)}">Download</a></div>`
      ).join('');
    }
    function escapeHtml(s){ return s.replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c])); }
    function uploadFiles() {
      const input = document.getElementById('fileInput');
      if (!input.files.length) { document.getElementById('status').textContent = 'Select at least one file.'; return; }
      const fd = new FormData();
      for (const f of input.files) fd.append('files', f);
      const xhr = new XMLHttpRequest();
      const prog = document.getElementById('prog');
      prog.style.display = 'block';
      xhr.upload.onprogress = e => { if (e.lengthComputable) prog.value = (e.loaded / e.total) * 100; };
      xhr.onload = () => {
        document.getElementById('status').textContent = xhr.status === 200 ? 'Transfer complete!' : ('Failed: ' + xhr.responseText);
        input.value = '';
      };
      xhr.onerror = () => { document.getElementById('status').textContent = 'Network error during upload.'; };
      xhr.open('POST', '/api/drop/upload?token=' + encodeURIComponent(token));
      xhr.send(fd);
    }
    loadFiles();
    loadClipboardState();
  </script>
</body>
</html>
""";
    }

    public async ValueTask DisposeAsync() => await StopSessionAsync();
}
