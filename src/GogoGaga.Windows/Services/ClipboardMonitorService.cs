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
    private HwndSource? _source;
    private string _lastHash = string.Empty;
    private bool _suppressNext;
    private bool _isListening;

    public event EventHandler<ClipboardEntry>? EntryCaptured;

    public ClipboardMonitorService(
        IStorageRepository repository,
        ISettingsService settings,
        IActivityBus activityBus)
    {
        _repository = repository;
        _settings = settings;
        _activityBus = activityBus;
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
        if (!_settings.Current.ClipboardMonitoringEnabled) return;
        if (_suppressNext)
        {
            _suppressNext = false;
            return;
        }

        try
        {
            ClipboardEntry? entry = null;

            if (System.Windows.Clipboard.ContainsText())
            {
                var text = System.Windows.Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(text)) return;

                if (_settings.Current.ExcludeSensitiveClipboard && SensitiveContentFilter.IsLikelySensitive(text))
                    return;

                var hash = ComputeSha256(text);
                if (hash == _lastHash) return;
                _lastHash = hash;

                var isLink = Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) &&
                             (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

                entry = new ClipboardEntry
                {
                    EntryType = isLink ? ClipboardEntryType.Link : ClipboardEntryType.Text,
                    Content = text,
                    PreviewText = text.Trim().Length > 180 ? text.Trim()[..180] + "..." : text.Trim(),
                    Category = isLink ? "Links" : (text.Contains('\n') ? "Snippet" : "Text"),
                    ContentHash = hash,
                    CreatedAtUtc = DateTime.UtcNow
                };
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
                    PreviewText = $"Image ({img.PixelWidth}x{img.PixelHeight})",
                    ImagePath = path,
                    Category = "Images",
                    ContentHash = hash,
                    CreatedAtUtc = DateTime.UtcNow
                };
            }

            if (entry != null)
            {
                await _repository.UpsertClipboardEntryAsync(entry);
                EntryCaptured?.Invoke(this, entry);
                _activityBus.Publish(new AppActivityEvent("Clipboard", $"Captured {entry.Category}", MascotExpression.Curious, 1600));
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
