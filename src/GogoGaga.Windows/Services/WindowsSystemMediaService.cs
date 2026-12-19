using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media.Control;

namespace GogoGaga.Windows.Services;

public sealed record SystemMediaSessionDescriptor(
    string SourceAppId,
    string FriendlyAppName,
    bool IsPlaying,
    string Title,
    string Artist);

public sealed class SystemMediaSnapshot
{
    public static readonly SystemMediaSnapshot Empty = new();

    public bool HasSession { get; init; }
    public string SourceAppId { get; init; } = string.Empty;
    public string SourceAppName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Artist { get; init; } = string.Empty;
    public string AlbumTitle { get; init; } = string.Empty;
    public byte[]? ThumbnailBytes { get; init; }
    public bool IsPlaying { get; init; }
    public string PlaybackStateLabel { get; init; } = "Stopped";
    public TimeSpan Position { get; init; }
    public TimeSpan Duration { get; init; }
    public DateTimeOffset LastUpdatedUtc { get; init; } = DateTimeOffset.UtcNow;
    public bool CanPlay { get; init; }
    public bool CanPause { get; init; }
    public bool CanNext { get; init; }
    public bool CanPrevious { get; init; }
    public bool CanSeek { get; init; }

    public TimeSpan GetExtrapolatedPosition(DateTimeOffset utcNow)
    {
        if (!HasSession) return TimeSpan.Zero;
        if (!IsPlaying || Duration <= TimeSpan.Zero)
            return Duration > TimeSpan.Zero && Position > Duration ? Duration : Position < TimeSpan.Zero ? TimeSpan.Zero : Position;

        var elapsed = utcNow - LastUpdatedUtc;
        if (elapsed < TimeSpan.Zero || elapsed > TimeSpan.FromMinutes(15))
            elapsed = TimeSpan.Zero;

        var estimated = Position + elapsed;
        if (estimated < TimeSpan.Zero) return TimeSpan.Zero;
        return estimated > Duration ? Duration : estimated;
    }
}

public sealed class WindowsSystemMediaService : IDisposable
{
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _activeSession;
    private bool _disposed;

    public string? ManualSelectedAppId { get; private set; }
    public SystemMediaSnapshot CurrentSnapshot { get; private set; } = SystemMediaSnapshot.Empty;
    public IReadOnlyList<SystemMediaSessionDescriptor> Sessions { get; private set; } = [];

    public event EventHandler<SystemMediaSnapshot>? MediaChanged;
    public event EventHandler<IReadOnlyList<SystemMediaSessionDescriptor>>? SessionsUpdated;

    public async Task StartAsync()
    {
        if (_disposed || _manager != null) return;
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.SessionsChanged += OnSessionsChanged;
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            await RefreshSessionsAndActiveAsync();
        }
        catch
        {
            // Safe fallback on OS builds/environments where WinRT SMTC broker is unavailable
        }
    }

    public async Task SelectSessionAsync(string? sourceAppId)
    {
        ManualSelectedAppId = string.IsNullOrWhiteSpace(sourceAppId) ? null : sourceAppId;
        await RefreshSessionsAndActiveAsync();
    }

    public async Task<bool> TryTogglePlayPauseAsync()
    {
        if (CurrentSnapshot.IsPlaying)
            return await TryPauseAsync();
        return await TryPlayAsync();
    }

    public async Task<bool> TryPlayAsync()
    {
        var session = _activeSession;
        if (session == null) return false;
        try
        {
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls != null && !controls.IsPlayEnabled && !controls.IsPauseEnabled)
                return false;

            bool ok = controls?.IsPlayEnabled == true
                ? await session.TryPlayAsync()
                : await session.TryTogglePlayPauseAsync();
            if (ok) await RefreshActiveMetadataOnlyAsync();
            return ok;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TryPauseAsync()
    {
        var session = _activeSession;
        if (session == null) return false;
        try
        {
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls != null && !controls.IsPauseEnabled && !controls.IsPlayEnabled)
                return false;

            bool ok = controls?.IsPauseEnabled == true
                ? await session.TryPauseAsync()
                : await session.TryTogglePlayPauseAsync();
            if (ok) await RefreshActiveMetadataOnlyAsync();
            return ok;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TryNextAsync()
    {
        var session = _activeSession;
        if (session == null) return false;
        try
        {
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls is { IsNextEnabled: false }) return false;
            bool ok = await session.TrySkipNextAsync();
            if (ok) await RefreshActiveMetadataOnlyAsync();
            return ok;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TryPreviousAsync()
    {
        var session = _activeSession;
        if (session == null) return false;
        try
        {
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls is { IsPreviousEnabled: false }) return false;
            bool ok = await session.TrySkipPreviousAsync();
            if (ok) await RefreshActiveMetadataOnlyAsync();
            return ok;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TrySeekAsync(TimeSpan targetPosition)
    {
        var session = _activeSession;
        if (session == null) return false;
        try
        {
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls is { IsPlaybackPositionEnabled: false }) return false;
            long clampedTicks = Math.Max(0, targetPosition.Ticks);
            bool ok = await session.TryChangePlaybackPositionAsync(clampedTicks);
            if (ok) await RefreshActiveMetadataOnlyAsync();
            return ok;
        }
        catch
        {
            return false;
        }
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        => _ = RefreshSessionsAndActiveAsync();

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        => _ = RefreshSessionsAndActiveAsync();

    private void OnActiveMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        if (ReferenceEquals(sender, _activeSession))
            _ = RefreshActiveMetadataOnlyAsync();
    }

    private void OnActivePlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        if (ReferenceEquals(sender, _activeSession))
            _ = RefreshActiveMetadataOnlyAsync();
    }

    private void OnActiveTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
    {
        if (ReferenceEquals(sender, _activeSession))
            _ = RefreshActiveMetadataOnlyAsync();
    }

    private async Task RefreshSessionsAndActiveAsync()
    {
        if (_disposed || _manager == null) return;
        await _syncLock.WaitAsync();
        try
        {
            var rawSessions = _manager.GetSessions();
            var descriptors = new List<SystemMediaSessionDescriptor>(rawSessions.Count);
            GlobalSystemMediaTransportControlsSession? manualMatch = null;
            GlobalSystemMediaTransportControlsSession? firstPlaying = null;

            foreach (var s in rawSessions)
            {
                var info = s.GetPlaybackInfo();
                bool isPlaying = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                string appId = s.SourceAppUserModelId ?? string.Empty;
                string title = string.Empty;
                string artist = string.Empty;
                try
                {
                    var props = await s.TryGetMediaPropertiesAsync();
                    title = props?.Title ?? string.Empty;
                    artist = props?.Artist ?? string.Empty;
                }
                catch { }

                descriptors.Add(new SystemMediaSessionDescriptor(appId, ResolveFriendlyAppName(appId), isPlaying, title, artist));

                if (!string.IsNullOrWhiteSpace(ManualSelectedAppId) &&
                    string.Equals(appId, ManualSelectedAppId, StringComparison.OrdinalIgnoreCase))
                {
                    manualMatch = s;
                }
                if (isPlaying && firstPlaying == null)
                    firstPlaying = s;
            }

            if (manualMatch == null) ManualSelectedAppId = null;

            var chosen = manualMatch
                ?? firstPlaying
                ?? _manager.GetCurrentSession()
                ?? rawSessions.FirstOrDefault();

            BindActiveSession(chosen);
            Sessions = descriptors;
            SessionsUpdated?.Invoke(this, descriptors);

            var snap = await BuildSnapshotAsync(chosen);
            CurrentSnapshot = snap;
            MediaChanged?.Invoke(this, snap);
        }
        catch { }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task RefreshActiveMetadataOnlyAsync()
    {
        if (_disposed) return;
        await _syncLock.WaitAsync();
        try
        {
            var snap = await BuildSnapshotAsync(_activeSession);
            CurrentSnapshot = snap;
            MediaChanged?.Invoke(this, snap);
        }
        catch { }
        finally
        {
            _syncLock.Release();
        }
    }

    private void BindActiveSession(GlobalSystemMediaTransportControlsSession? target)
    {
        if (ReferenceEquals(_activeSession, target)) return;

        if (_activeSession != null)
        {
            _activeSession.MediaPropertiesChanged -= OnActiveMediaPropertiesChanged;
            _activeSession.PlaybackInfoChanged -= OnActivePlaybackInfoChanged;
            _activeSession.TimelinePropertiesChanged -= OnActiveTimelinePropertiesChanged;
        }

        _activeSession = target;
        if (_activeSession != null)
        {
            _activeSession.MediaPropertiesChanged += OnActiveMediaPropertiesChanged;
            _activeSession.PlaybackInfoChanged += OnActivePlaybackInfoChanged;
            _activeSession.TimelinePropertiesChanged += OnActiveTimelinePropertiesChanged;
        }
    }

    private static async Task<SystemMediaSnapshot> BuildSnapshotAsync(GlobalSystemMediaTransportControlsSession? session)
    {
        if (session == null) return SystemMediaSnapshot.Empty;

        string appId = session.SourceAppUserModelId ?? string.Empty;
        var playback = session.GetPlaybackInfo();
        var controls = playback?.Controls;
        var status = playback?.PlaybackStatus ?? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped;
        var timeline = session.GetTimelineProperties();

        string title = string.Empty;
        string artist = string.Empty;
        string album = string.Empty;
        byte[]? thumbBytes = null;

        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            if (props != null)
            {
                title = props.Title ?? string.Empty;
                artist = props.Artist ?? string.Empty;
                album = props.AlbumTitle ?? string.Empty;
                if (props.Thumbnail != null)
                {
                    using var stream = await props.Thumbnail.OpenReadAsync();
                    if (stream.Size > 0 && stream.Size < 6 * 1024 * 1024)
                    {
                        var buffer = new byte[(int)stream.Size];
                        await stream.ReadAsync(buffer.AsBuffer(), (uint)buffer.Length, global::Windows.Storage.Streams.InputStreamOptions.None);
                        thumbBytes = buffer;
                    }
                }
            }
        }
        catch { }

        if (string.IsNullOrWhiteSpace(title) && status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed)
            return SystemMediaSnapshot.Empty;

        return new SystemMediaSnapshot
        {
            HasSession = true,
            SourceAppId = appId,
            SourceAppName = ResolveFriendlyAppName(appId),
            Title = string.IsNullOrWhiteSpace(title) ? "External Media" : title,
            Artist = artist,
            AlbumTitle = album,
            ThumbnailBytes = thumbBytes,
            IsPlaying = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            PlaybackStateLabel = status.ToString(),
            Position = timeline?.Position ?? TimeSpan.Zero,
            Duration = timeline?.EndTime ?? TimeSpan.Zero,
            LastUpdatedUtc = timeline?.LastUpdatedTime ?? DateTimeOffset.UtcNow,
            CanPlay = controls?.IsPlayEnabled ?? false,
            CanPause = controls?.IsPauseEnabled ?? false,
            CanNext = controls?.IsNextEnabled ?? false,
            CanPrevious = controls?.IsPreviousEnabled ?? false,
            CanSeek = controls?.IsPlaybackPositionEnabled ?? false
        };
    }

    public static string ResolveFriendlyAppName(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "Windows Media";
        string lower = appId.ToLowerInvariant();
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("zunemusic") || lower.Contains("wmplayer") || lower.Contains("mediaplayer")) return "Windows Media Player";
        if (lower.Contains("msedge")) return "Microsoft Edge";
        if (lower.Contains("chrome")) return "Google Chrome";
        if (lower.Contains("firefox")) return "Firefox";
        if (lower.Contains("brave")) return "Brave";
        if (lower.Contains("vlc")) return "VLC";
        if (lower.Contains("applemusic") || lower.Contains("itunes")) return "Apple Music";
        int bang = appId.IndexOf('!');
        string clean = bang > 0 ? appId[..bang] : appId;
        if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) clean = clean[..^4];
        int dot = clean.LastIndexOf('.');
        return dot >= 0 && dot < clean.Length - 1 ? clean[(dot + 1)..] : clean;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        BindActiveSession(null);
        if (_manager != null)
        {
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
            _manager = null;
        }
        _syncLock.Dispose();
    }
}
