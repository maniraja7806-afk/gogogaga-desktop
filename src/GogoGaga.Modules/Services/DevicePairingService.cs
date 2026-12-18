using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.FileTransfer.Services;

namespace GogoGaga.Modules.Services;

public sealed record CrossDeviceClipboardHistoryItem(
    DateTime TimestampLocal,
    string Direction,
    string Kind,
    string Summary,
    string Peer);

public sealed class DevicePairingService
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly GogoDropServer _server;
    private readonly INotificationService _notifications;

    public ObservableCollection<CrossDeviceClipboardHistoryItem> SessionHistory { get; } = new();

    public event EventHandler? DevicesChanged;
    public event EventHandler? HistoryUpdated;

    public DevicePairingService(
        IStorageRepository repository,
        ISettingsService settings,
        GogoDropServer server,
        INotificationService notifications)
    {
        _repository = repository;
        _settings = settings;
        _server = server;
        _notifications = notifications;

        _server.AllowClipboardSync = _settings.Current.CrossDeviceClipboardConsent;
        _settings.ProfileChanged += (_, p) => _server.AllowClipboardSync = p.CrossDeviceClipboardConsent;

        _server.DevicePaired += (_, _) => DevicesChanged?.Invoke(this, EventArgs.Empty);
        _server.ClipboardReceived += async (_, evt) =>
        {
            if (!_settings.Current.CrossDeviceClipboardConsent) return;
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                try { System.Windows.Clipboard.SetText(evt.Content); } catch { }
            });

            SessionHistory.Insert(0, new CrossDeviceClipboardHistoryItem(
                DateTime.Now,
                "Phone -> PC",
                evt.Kind,
                evt.Content.Length > 90 ? evt.Content[..90] + "..." : evt.Content,
                evt.Peer));
            HistoryUpdated?.Invoke(this, EventArgs.Empty);

            await _notifications.PushAsync("Clipboard Received", $"From {evt.Peer}: {evt.Kind}", NotificationCategory.Clipboard);
        };
    }

    public async Task<IReadOnlyList<PairedDeviceRecord>> GetActiveDevicesAsync()
    {
        var list = await _repository.GetPairedDevicesAsync();
        return list.Where(d => d.ExpiresAtUtc > DateTime.UtcNow).ToList();
    }

    public async Task PurgeExpiredDevicesAsync()
    {
        var list = await _repository.GetPairedDevicesAsync();
        foreach (var d in list.Where(x => x.ExpiresAtUtc <= DateTime.UtcNow))
            await _repository.DeletePairedDeviceAsync(d.Id);
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RevokeDeviceAsync(string id)
    {
        await _repository.DeletePairedDeviceAsync(id);
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SendTextToPhone(string text)
    {
        if (!_settings.Current.CrossDeviceClipboardConsent) return;
        _server.SetClipboardTextForDevices(text);
        var kind = Uri.TryCreate(text.Trim(), UriKind.Absolute, out _) ? "Link" : "Text";
        SessionHistory.Insert(0, new CrossDeviceClipboardHistoryItem(
            DateTime.Now,
            "PC -> Phone",
            kind,
            text.Length > 90 ? text[..90] + "..." : text,
            "LAN Session"));
        HistoryUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void SendCurrentPcClipboard(out string summary)
    {
        summary = "Clipboard empty or sync disabled.";
        if (!_settings.Current.CrossDeviceClipboardConsent)
        {
            summary = "Enable Cross-Device Clipboard consent first.";
            return;
        }

        if (System.Windows.Clipboard.ContainsText())
        {
            var txt = System.Windows.Clipboard.GetText();
            SendTextToPhone(txt);
            summary = $"Sent clipboard text ({txt.Length} chars) to paired device session.";
            return;
        }

        if (System.Windows.Clipboard.ContainsImage())
        {
            var img = System.Windows.Clipboard.GetImage();
            if (img != null)
            {
                using var ms = new MemoryStream();
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(img));
                enc.Save(ms);
                _server.SetClipboardImageForDevices(ms.ToArray());
                SessionHistory.Insert(0, new CrossDeviceClipboardHistoryItem(
                    DateTime.Now, "PC -> Phone", "Image", $"{img.PixelWidth}x{img.PixelHeight} PNG", "LAN Session"));
                HistoryUpdated?.Invoke(this, EventArgs.Empty);
                summary = $"Sent clipboard image ({img.PixelWidth}x{img.PixelHeight}) to phone.";
                return;
            }
        }

        if (System.Windows.Clipboard.ContainsFileDropList())
        {
            var files = System.Windows.Clipboard.GetFileDropList();
            int count = 0;
            foreach (var f in files)
            {
                if (!string.IsNullOrEmpty(f) && File.Exists(f))
                {
                    _server.AddSharedFile(f);
                    count++;
                }
            }
            if (count > 0)
            {
                SessionHistory.Insert(0, new CrossDeviceClipboardHistoryItem(
                    DateTime.Now, "PC -> Phone", "Files", $"Queued {count} file(s) from clipboard", "LAN Session"));
                HistoryUpdated?.Invoke(this, EventArgs.Empty);
                summary = $"Queued {count} clipboard file(s) for phone download.";
            }
        }
    }
}

public sealed partial class CrossDeviceClipboardViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly DevicePairingService _pairing;
    private readonly GogoDropServer _dropServer;

    public ObservableCollection<PairedDeviceRecord> PairedDevices { get; } = new();
    public ObservableCollection<CrossDeviceClipboardHistoryItem> ClipboardHistory => _pairing.SessionHistory;

    [ObservableProperty] private bool _clipboardConsentGranted;
    [ObservableProperty] private bool _isSessionRunning;
    [ObservableProperty] private string _shareUrl = string.Empty;
    [ObservableProperty] private ImageSource? _qrImage;
    [ObservableProperty] private string _outgoingText = string.Empty;
    [ObservableProperty] private string _statusMessage = "Cross-device clipboard is opt-in and stays strictly on your local Wi-Fi.";
    [ObservableProperty] private int _pairingHours = 24;

    public CrossDeviceClipboardViewModel(
        ISettingsService settings,
        DevicePairingService pairing,
        GogoDropServer dropServer)
    {
        _settings = settings;
        _pairing = pairing;
        _dropServer = dropServer;

        _pairing.DevicesChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(LoadAsync);
        _dropServer.StateChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.Invoke(SyncServerState);
    }

    partial void OnClipboardConsentGrantedChanged(bool value)
    {
        if (_settings.Current.CrossDeviceClipboardConsent == value) return;
        var p = _settings.Current.Clone();
        p.CrossDeviceClipboardConsent = value;
        _ = _settings.SaveAsync(p);
        _dropServer.AllowClipboardSync = value;
        StatusMessage = value
            ? "Cross-device clipboard sync enabled on LAN sessions."
            : "Cross-device clipboard sync disabled — no clipboard data will be exposed.";
    }

    public async Task LoadAsync()
    {
        ClipboardConsentGranted = _settings.Current.CrossDeviceClipboardConsent;
        SyncServerState();

        PairedDevices.Clear();
        var active = await _pairing.GetActiveDevicesAsync();
        foreach (var d in active) PairedDevices.Add(d);
    }

    private void SyncServerState()
    {
        IsSessionRunning = _dropServer.IsRunning;
        ShareUrl = _dropServer.ShareUrl;
        QrImage = _dropServer.IsRunning ? QrCodeUtility.BytesToBitmapImage(_dropServer.GetSessionQrCodePng()) : null;
    }

    [RelayCommand]
    public async Task ToggleSessionAsync()
    {
        if (_dropServer.IsRunning)
        {
            await _dropServer.StopSessionAsync();
            StatusMessage = "Pairing & transfer session stopped.";
        }
        else
        {
            _dropServer.AllowClipboardSync = ClipboardConsentGranted;
            await _dropServer.StartSessionAsync(Math.Clamp(PairingHours * 60, 15, 240));
            StatusMessage = "Scan QR code on phone browser to pair & share clipboard over local Wi-Fi.";
        }
        SyncServerState();
    }

    [RelayCommand]
    public void SendOutgoingText()
    {
        if (!ClipboardConsentGranted)
        {
            StatusMessage = "Enable Cross-Device Clipboard consent first.";
            return;
        }
        if (string.IsNullOrWhiteSpace(OutgoingText)) return;
        _pairing.SendTextToPhone(OutgoingText);
        StatusMessage = "Sent text/link to paired mobile session.";
        OutgoingText = string.Empty;
    }

    [RelayCommand]
    public void SendCurrentPcClipboard()
    {
        _pairing.SendCurrentPcClipboard(out var msg);
        StatusMessage = msg;
    }

    [RelayCommand]
    public async Task RevokeDeviceAsync(PairedDeviceRecord? device)
    {
        if (device == null) return;
        await _pairing.RevokeDeviceAsync(device.Id);
        StatusMessage = $"Removed paired device '{device.DeviceName}'.";
        await LoadAsync();
    }

    [RelayCommand]
    public async Task PurgeExpiredAsync()
    {
        await _pairing.PurgeExpiredDevicesAsync();
        await LoadAsync();
    }
}
