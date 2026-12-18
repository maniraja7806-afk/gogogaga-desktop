using System.IO;
using GogoGaga.Core.Events;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using NAudio.Wave;

namespace GogoGaga.Modules.Services;

public sealed class MusicPlayerService : IDisposable
{
    private readonly IActivityBus _activityBus;
    private readonly Random _rng = new();

    private IWavePlayer? _outputDevice;
    private AudioFileReader? _audioFile;
    private readonly List<MusicTrackItem> _queue = new();
    private int _currentIndex = -1;
    private float _volume = 0.75f;
    private bool _manualStop;

    public IReadOnlyList<MusicTrackItem> Queue => _queue;
    public MusicTrackItem? CurrentTrack => (_currentIndex >= 0 && _currentIndex < _queue.Count) ? _queue[_currentIndex] : null;
    public bool IsPlaying { get; private set; }
    public bool ShuffleEnabled { get; set; }
    public RepeatMode RepeatMode { get; set; } = RepeatMode.All;

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = (float)Math.Clamp(value, 0.0, 1.0);
            if (_audioFile != null) _audioFile.Volume = _volume;
        }
    }

    public TimeSpan Position => _audioFile?.CurrentTime ?? TimeSpan.Zero;
    public TimeSpan Duration => _audioFile?.TotalTime ?? CurrentTrack?.Duration ?? TimeSpan.Zero;

    public event EventHandler? PlaybackStateChanged;

    public MusicPlayerService(IActivityBus activityBus)
    {
        _activityBus = activityBus;
    }

    public static MusicTrackItem LoadTrackMetadata(string filePath)
    {
        var item = new MusicTrackItem
        {
            FilePath = filePath,
            Title = Path.GetFileNameWithoutExtension(filePath)
        };

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Title))
                item.Title = tagFile.Tag.Title;
            if (tagFile.Tag.Performers is { Length: > 0 } && !string.IsNullOrWhiteSpace(tagFile.Tag.Performers[0]))
                item.Artist = tagFile.Tag.Performers[0];
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Album))
                item.Album = tagFile.Tag.Album;
            item.Duration = tagFile.Properties.Duration;
            if (tagFile.Tag.Pictures is { Length: > 0 })
                item.AlbumArtBytes = tagFile.Tag.Pictures[0].Data.Data;
        }
        catch { }

        return item;
    }

    public void SetQueue(IEnumerable<string> paths, int startIndex = 0)
    {
        Stop();
        _queue.Clear();
        foreach (var p in paths.Where(File.Exists))
        {
            _queue.Add(LoadTrackMetadata(p));
        }

        if (_queue.Count > 0)
        {
            _currentIndex = Math.Clamp(startIndex, 0, _queue.Count - 1);
            PlayIndex(_currentIndex);
        }
        else
        {
            _currentIndex = -1;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void AddTracks(IEnumerable<string> paths)
    {
        bool wasEmpty = _queue.Count == 0;
        foreach (var p in paths.Where(File.Exists))
        {
            if (_queue.All(t => !string.Equals(t.FilePath, p, StringComparison.OrdinalIgnoreCase)))
                _queue.Add(LoadTrackMetadata(p));
        }
        if (wasEmpty && _queue.Count > 0) _currentIndex = 0;
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void PlayIndex(int index)
    {
        if (index < 0 || index >= _queue.Count) return;
        DisposeAudio();

        _currentIndex = index;
        var track = _queue[index];
        if (!File.Exists(track.FilePath)) return;

        try
        {
            _manualStop = false;
            _audioFile = new AudioFileReader(track.FilePath) { Volume = _volume };
            _outputDevice = new WaveOutEvent();
            _outputDevice.PlaybackStopped += OnDevicePlaybackStopped;
            _outputDevice.Init(_audioFile);
            _outputDevice.Play();
            IsPlaying = true;
            _activityBus.Publish(new AppActivityEvent("Music", $"Playing {track.Title}", MascotExpression.MusicListening, 0, IsPersistentState: true));
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void TogglePlayPause()
    {
        if (_outputDevice == null)
        {
            if (_queue.Count > 0)
                PlayIndex(_currentIndex < 0 ? 0 : _currentIndex);
            return;
        }

        if (IsPlaying)
        {
            _outputDevice.Pause();
            IsPlaying = false;
            _activityBus.Publish(new AppActivityEvent("Music", "Paused", MascotExpression.Neutral, 0, IsPersistentState: true));
        }
        else
        {
            _outputDevice.Play();
            IsPlaying = true;
            _activityBus.Publish(new AppActivityEvent("Music", $"Playing {CurrentTrack?.Title}", MascotExpression.MusicListening, 0, IsPersistentState: true));
        }
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Seek(TimeSpan position)
    {
        if (_audioFile == null) return;
        _audioFile.CurrentTime = position < TimeSpan.Zero ? TimeSpan.Zero
            : (position > _audioFile.TotalTime ? _audioFile.TotalTime : position);
    }

    public void Next()
    {
        if (_queue.Count == 0) return;
        int nextIdx = ShuffleEnabled
            ? _rng.Next(_queue.Count)
            : (_currentIndex + 1) % _queue.Count;
        PlayIndex(nextIdx);
    }

    public void Previous()
    {
        if (_queue.Count == 0) return;
        if (Position.TotalSeconds > 3)
        {
            Seek(TimeSpan.Zero);
            return;
        }
        int prevIdx = (_currentIndex - 1 + _queue.Count) % _queue.Count;
        PlayIndex(prevIdx);
    }

    public void Stop()
    {
        _manualStop = true;
        DisposeAudio();
        IsPlaying = false;
        _activityBus.Publish(new AppActivityEvent("Music", "Stopped", MascotExpression.Neutral, 0, IsPersistentState: true));
        PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnDevicePlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (_manualStop) return;
        if (_audioFile != null && _audioFile.CurrentTime >= _audioFile.TotalTime - TimeSpan.FromMilliseconds(350))
        {
            if (RepeatMode == RepeatMode.One)
                PlayIndex(_currentIndex);
            else if (RepeatMode == RepeatMode.All || _currentIndex + 1 < _queue.Count)
                Next();
            else
            {
                IsPlaying = false;
                _activityBus.Publish(new AppActivityEvent("Music", "Finished", MascotExpression.Neutral, 0, IsPersistentState: true));
                PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void DisposeAudio()
    {
        if (_outputDevice != null)
        {
            _outputDevice.PlaybackStopped -= OnDevicePlaybackStopped;
            _outputDevice.Stop();
            _outputDevice.Dispose();
            _outputDevice = null;
        }
        _audioFile?.Dispose();
        _audioFile = null;
    }

    public void Dispose() => Stop();
}
