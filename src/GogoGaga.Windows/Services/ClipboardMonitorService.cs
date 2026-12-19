using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Security;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Windows.Services;

public sealed class ClipboardMonitorService : IDisposable
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly IActivityBus _activityBus;
    private readonly INotificationService? _notifications;
    private HwndSource? _source;
    private string _lastHash = string.Empty;
    private bool _suppressNext;
    private bool _isListening;

    public string? LastCapturedEntryId { get; private set; }
    public event EventHandler<ClipboardEntry>? EntryCaptured;

    public ClipboardMonitorService(
        IStorageRepository repository,
        ISettingsService settings,
        IActivityBus activityBus,
        INotificationService? notifications = null)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
        _notifications = notifications;
    }

    public void Start()
    {
        if (_isListening) return;
        var parameters = new HwndSourceParameters("GogoGagaClipboardHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
        Win32Native.AddClipboardFormatListener(_source.Handle);
        _isListening = true;
    }

    public void Stop()
    {
        if (!_isListening || _source == null) return;
        Win32Native.RemoveClipboardFormatListener(_source.Handle);
        _source.RemoveHook(WndProc);
        _source.Dispose();
        _source = null;
        _isListening = false;
    }

    public void SuppressNextCapture() => _suppressNext = true;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Native.WM_CLIPBOARDUPDATE)
        {
            _ = HandleClipboardChangedAsync();
        }
        return IntPtr.Zero;
    }

    private async Task HandleClipboardChangedAsync()
    {
        var p = _settings.Current;
        if (!p.ClipboardMonitoringEnabled) return;
        if (_suppressNext)
        {
            _suppressNext = false;
            return;
        }

        try
        {
            ClipboardEntry? entry = null;
            string notifTitle = string.Empty;
            string notifBody = string.Empty;

            if (System.Windows.Clipboard.ContainsFileDropList())
            {
                var files = System.Windows.Clipboard.GetFileDropList();
                var paths = files.Cast<string>().Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                if (paths.Count == 0) return;

                var joined = string.Join(Environment.NewLine, paths);
                var hash = ComputeSha256(joined);
                if (hash == _lastHash) return;
                _lastHash = hash;

                string firstName = Path.GetFileName(paths[0]);
                string summary = paths.Count == 1
                    ? firstName
                    : $"{paths.Count} files ({firstName} + {paths.Count - 1} more)";

                entry = new ClipboardEntry
                {
                    EntryType = ClipboardEntryType.Files,
                    Content = joined,
                    PreviewText = summary,
                    Category = "Files",
                    ContentHash = hash,
                    CreatedAtUtc = DateTime.UtcNow
                };

                notifTitle = paths.Count == 1 ? "File copied" : $"{paths.Count} files copied";
                notifBody = summary;
            }
            else if (System.Windows.Clipboard.ContainsText())
            {
                var text = System.Windows.Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(text)) return;

                if (p.ExcludeSensitiveClipboard && SensitiveContentFilter.IsLikelySensitive(text))
                    return;

                var hash = ComputeSha256(text);
                if (hash == _lastHash) return;
                _lastHash = hash;

                bool isRtf = System.Windows.Clipboard.ContainsData(System.Windows.DataFormats.Rtf);
                bool isLink = Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) &&
                             (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

                string category = isLink ? "Links" : (isRtf ? "Rich Text" : (text.Contains('\n') ? "Snippet" : "Text"));
                string preview = text.Trim().Length > 180 ? text.Trim()[..180] + "..." : text.Trim();

                entry = new ClipboardEntry
                {
                    EntryType = isLink ? ClipboardEntryType.Link : (isRtf ? ClipboardEntryType.RichText : ClipboardEntryType.Text),
                    Content = text,
                    PreviewText = preview,
                    Category = category,
                    ContentHash = hash,
                    CreatedAtUtc = DateTime.UtcNow
                };

                if (isLink && uri != null)
                {
                    notifTitle = "Link copied";
                    notifBody = uri.Host;
                }
                else
                {
                    notifTitle = isRtf ? "Rich text copied" : "Text copied";
                    notifBody = p.NotifyClipboardShowTextPreview
                        ? (text.Trim().Length > 64 ? text.Trim()[..64] + "..." : text.Trim())
                        : $"{text.Length} characters";
                }
            }
            else if (System.Windows.Clipboard.ContainsImage())
            {
                var img = System.Windows.Clipboard.GetImage();
                if (img == null) return;

                Directory.CreateDirectory(AppPaths.ClipboardImagesDirectory);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(img));
                using var ms = new MemoryStream();
                encoder.Save(ms);
                var bytes = ms.ToArray();
                var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if (hash == _lastHash) return;
                _lastHash = hash;

                var path = Path.Combine(AppPaths.ClipboardImagesDirectory, $"clip_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{hash[..8]}.png");
                await File.WriteAllBytesAsync(path, bytes);

                entry = new ClipboardEntry
                {
                    EntryType = ClipboardEntryType.Image,
                    Content = path,
                    PreviewText = $"Image ({img.PixelWidth}×{img.PixelHeight})",
                    ImagePath = path,
                    Category = "Images",
                    ContentHash = hash,
                    CreatedAtUtc = DateTime.UtcNow
                };

                notifTitle = "Image copied";
                notifBody = $"{img.PixelWidth}×{img.PixelHeight} px";
            }

            if (entry != null)
            {
                LastCapturedEntryId = entry.Id;
                await _repository.UpsertClipboardEntryAsync(entry);
                EntryCaptured?.Invoke(this, entry);
                _activityBus.Publish(new AppActivityEvent("Clipboard", notifTitle, MascotExpression.Curious, 1600));

                if (_notifications != null && p.NotifyClipboardEnabled)
                {
                    await _notifications.PushAsync(notifTitle, notifBody, NotificationCategory.Clipboard);
                }
            }
        }
        catch
        {
            // Clipboard may briefly be locked by another process
        }
    }

    private static string ComputeSha256(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    public void Dispose() => Stop();
}
