using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Windows.Services;

namespace GogoGaga.Modules.Services;

public sealed class GestureRecognitionService
{
    private readonly ISettingsService _settings;
    private readonly WindowsAudioService _audio;
    private readonly IActivityBus _activityBus;

    public event EventHandler<(string Gesture, string Outcome)>? GestureTriggered;

    public GestureRecognitionService(
        ISettingsService settings,
        WindowsAudioService audio,
        IActivityBus activityBus)
    {
        _settings = settings;
        _audio = audio;
        _activityBus = activityBus;
    }

    public int AdjustVolumeByScroll(int wheelDelta)
    {
        if (!_settings.Current.GestureVolumeScrollEnabled) return _audio.GetSnapshot().MasterVolumePercent;
        var current = _audio.GetSnapshot().MasterVolumePercent;
        int step = wheelDelta > 0 ? 4 : -4;
        int next = Math.Clamp(current + step, 0, 100);
        _audio.SetMasterVolume(next);
        Report("Scroll Wheel Volume", $"Volume -> {next}%");
        _activityBus.Publish(new AppActivityEvent("Gesture", $"Volume {next}%", MascotExpression.MusicListening, 1600));
        return next;
    }

    public void Report(string gestureName, string outcome)
        => GestureTriggered?.Invoke(this, (gestureName, outcome));
}

public sealed partial class EdgeGesturesViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly GestureRecognitionService _service;

    [ObservableProperty] private bool _topEdgeRevealEnabled;
    [ObservableProperty] private bool _doubleClickExpandEnabled;
    [ObservableProperty] private bool _volumeScrollEnabled;
    [ObservableProperty] private bool _dragFileOpenShelfEnabled;
    [ObservableProperty] private bool _holdQuickActionsEnabled;
    [ObservableProperty] private bool _moveAwayCollapseEnabled;
    [ObservableProperty] private int _hoverDelayMs;
    [ObservableProperty] private int _autoCollapseDelayMs;
    [ObservableProperty] private string _testFeedback = "Interact with the Gesture Testing Pad below to verify each gesture in real time.";
    [ObservableProperty] private string _saveStatus = string.Empty;

    public EdgeGesturesViewModel(ISettingsService settings, GestureRecognitionService service)
    {
        _settings = settings;
        _service = service;
        _service.GestureTriggered += (_, evt) =>
            TestFeedback = $"[{DateTime.Now:HH:mm:ss}] {evt.Gesture}: {evt.Outcome}";
        LoadFromProfile();
    }

    public void LoadFromProfile()
    {
        var p = _settings.Current;
        TopEdgeRevealEnabled = p.GestureTopEdgeRevealEnabled;
        DoubleClickExpandEnabled = p.GestureDoubleClickExpandEnabled;
        VolumeScrollEnabled = p.GestureVolumeScrollEnabled;
        DragFileOpenShelfEnabled = p.GestureDragFileOpenShelfEnabled;
        HoldQuickActionsEnabled = p.GestureHoldQuickActionsEnabled;
        MoveAwayCollapseEnabled = p.GestureMoveAwayCollapseEnabled;
        HoverDelayMs = p.HoverDelayMs;
        AutoCollapseDelayMs = p.AutoCollapseDelayMs;
    }

    public void RecordTestInteraction(string gesture, string detail)
        => _service.Report(gesture, detail);

    public int TestScrollVolume(int delta)
        => _service.AdjustVolumeByScroll(delta);

    [RelayCommand]
    public async Task SaveAsync()
    {
        var p = _settings.Current.Clone();
        p.GestureTopEdgeRevealEnabled = TopEdgeRevealEnabled;
        p.GestureDoubleClickExpandEnabled = DoubleClickExpandEnabled;
        p.GestureVolumeScrollEnabled = VolumeScrollEnabled;
        p.GestureDragFileOpenShelfEnabled = DragFileOpenShelfEnabled;
        p.GestureHoldQuickActionsEnabled = HoldQuickActionsEnabled;
        p.GestureMoveAwayCollapseEnabled = MoveAwayCollapseEnabled;
        p.HoverDelayMs = Math.Clamp(HoverDelayMs, 0, 1000);
        p.AutoCollapseDelayMs = Math.Clamp(AutoCollapseDelayMs, 250, 8000);
        await _settings.SaveAsync(p);
        SaveStatus = "Edge gesture settings saved and applied immediately.";
    }
}
