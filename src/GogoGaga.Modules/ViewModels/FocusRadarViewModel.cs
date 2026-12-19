using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;

namespace GogoGaga.Modules.ViewModels;

public sealed class FocusAppDisplayRow
{
    public string AppName { get; init; } = string.Empty;
    public AppUsageCategory Category { get; init; }
    public int TotalSeconds { get; init; }
    public string DurationDisplay => TimeSpan.FromSeconds(TotalSeconds).ToString(@"hh\:mm\:ss");
}

public sealed class WeeklyFocusBarItem
{
    public string DayLabel { get; init; } = string.Empty;
    public int ProductiveMinutes { get; init; }
    public int TotalMinutes { get; init; }
    public double BarHeight { get; init; }
}

public sealed partial class FocusRadarViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly FocusTrackingService _tracker;
    private readonly TimerProductivityViewModel _timerVm;

    public ObservableCollection<FocusAppDisplayRow> DailyApps { get; } = new();
    public ObservableCollection<WeeklyFocusBarItem> WeeklySummary { get; } = new();
    public IReadOnlyList<AppUsageCategory> Categories { get; } = Enum.GetValues<AppUsageCategory>();

    [ObservableProperty] private bool _trackingConsentGranted;
    [ObservableProperty] private bool _isTrackingPaused;
    [ObservableProperty] private int _dailyGoalMinutes = 120;
    [ObservableProperty] private bool _suppressNotificationsDuringFocus;
    [ObservableProperty] private string _currentActiveApp = "Desktop";
    [ObservableProperty] private string _totalUsageText = "0h 00m";
    [ObservableProperty] private string _activeTimeTodayText = "0h 00m";
    [ObservableProperty] private string _idleTimeTodayText = "0h 00m";
    [ObservableProperty] private string _productiveTimeText = "0h 00m";
    [ObservableProperty] private string _distractingTimeText = "0h 00m";
    [ObservableProperty] private int _completedFocusSessions;
    [ObservableProperty] private double _goalProgressPercent;
    [ObservableProperty] private string _goalSummaryText = "0 / 120 min";

    public TimerProductivityViewModel FocusTimer => _timerVm;

    public FocusRadarViewModel(
        IStorageRepository repository,
        ISettingsService settings,
        FocusTrackingService tracker,
        TimerProductivityViewModel timerVm)
    {
        _repository = repository;
        _settings = settings;
        _tracker = tracker;
        _timerVm = timerVm;
        _tracker.UsageUpdated += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(LoadAsync);
    }

    partial void OnTrackingConsentGrantedChanged(bool value)
    {
        if (_settings.Current.FocusTrackingConsentGranted == value) return;
        var p = _settings.Current.Clone();
        p.FocusTrackingConsentGranted = value;
        _ = _settings.SaveAsync(p);
    }

    partial void OnDailyGoalMinutesChanged(int value)
    {
        int clamped = Math.Clamp(value, 15, 720);
        if (_settings.Current.FocusDailyGoalMinutes != clamped)
        {
            var p = _settings.Current.Clone();
            p.FocusDailyGoalMinutes = clamped;
            _ = _settings.SaveAsync(p);
        }
    }

    partial void OnSuppressNotificationsDuringFocusChanged(bool value)
    {
        if (_settings.Current.FocusSuppressNotifications == value) return;
        var p = _settings.Current.Clone();
        p.FocusSuppressNotifications = value;
        if (value && _timerVm.IsRunning)
            p.DoNotDisturb = true;
        _ = _settings.SaveAsync(p);
    }

    public async Task LoadAsync()
    {
        TrackingConsentGranted = _settings.Current.FocusTrackingConsentGranted;
        IsTrackingPaused = _tracker.IsPaused;
        DailyGoalMinutes = _settings.Current.FocusDailyGoalMinutes;
        SuppressNotificationsDuringFocus = _settings.Current.FocusSuppressNotifications;
        CurrentActiveApp = _tracker.IsUserCurrentlyIdle ? "Idle" : _tracker.CurrentActiveApp;

        var todayKey = DateTime.Today.ToString("yyyy-MM-dd");
        var dailySummary = await _repository.GetScreenTimeDailyAsync(todayKey);
        var todayList = await _repository.GetFocusAppUsageAsync(todayKey);

        DailyApps.Clear();
        int totalSec = 0, prodSec = 0, distSec = 0;
        foreach (var item in todayList)
        {
            totalSec += item.TotalSeconds;
            if (item.Category == AppUsageCategory.Productive) prodSec += item.TotalSeconds;
            else if (item.Category == AppUsageCategory.Distracting) distSec += item.TotalSeconds;

            DailyApps.Add(new FocusAppDisplayRow
            {
                AppName = item.AppName,
                Category = item.Category,
                TotalSeconds = item.TotalSeconds
            });
        }

        int activeSecs = dailySummary != null && dailySummary.ActiveSeconds > 0 ? dailySummary.ActiveSeconds : totalSec;
        int idleSecs = dailySummary?.IdleSeconds ?? 0;
        ActiveTimeTodayText = FormatDuration(activeSecs);
        IdleTimeTodayText = FormatDuration(idleSecs);
        TotalUsageText = FormatDuration(totalSec);
        ProductiveTimeText = FormatDuration(prodSec);
        DistractingTimeText = FormatDuration(distSec);

        var sessions = await _repository.GetTimerSessionsAsync(100);
        var todaySessions = sessions.Where(s => s.Completed && s.CompletedAtUtc.ToLocalTime().Date == DateTime.Today).ToList();
        CompletedFocusSessions = todaySessions.Count;
        int focusMins = todaySessions.Sum(s => s.DurationSeconds) / 60 + prodSec / 60;
        GoalProgressPercent = Math.Clamp(focusMins * 100.0 / Math.Max(1, DailyGoalMinutes), 0, 100);
        GoalSummaryText = $"{focusMins} / {DailyGoalMinutes} min ({GoalProgressPercent:0}%)";

        // Weekly chart (last 7 days)
        var startDate = DateTime.Today.AddDays(-6);
        var range = await _repository.GetFocusAppUsageRangeAsync(startDate.ToString("yyyy-MM-dd"), todayKey);
        WeeklySummary.Clear();
        int maxDayMins = 60;
        var dayTotals = new List<(DateTime Day, int ProdMin, int TotMin)>();
        for (int i = 0; i < 7; i++)
        {
            var d = startDate.AddDays(i);
            var dk = d.ToString("yyyy-MM-dd");
            var rows = range.Where(r => r.DateKey == dk).ToList();
            int pm = rows.Where(r => r.Category == AppUsageCategory.Productive).Sum(r => r.TotalSeconds) / 60;
            int tm = rows.Sum(r => r.TotalSeconds) / 60;
            maxDayMins = Math.Max(maxDayMins, tm);
            dayTotals.Add((d, pm, tm));
        }

        foreach (var (day, pm, tm) in dayTotals)
        {
            WeeklySummary.Add(new WeeklyFocusBarItem
            {
                DayLabel = day.ToString("ddd"),
                ProductiveMinutes = pm,
                TotalMinutes = tm,
                BarHeight = Math.Max(4, tm * 90.0 / maxDayMins)
            });
        }
    }

    [RelayCommand]
    public async Task SetAppCategoryAsync((string AppName, AppUsageCategory Category) args)
    {
        await _repository.SetFocusAppCategoryAsync(args.AppName, args.Category);
        await LoadAsync();
    }

    [RelayCommand]
    public void TogglePauseTracking()
    {
        if (_tracker.IsPaused) _tracker.Resume();
        else _tracker.Pause();
        IsTrackingPaused = _tracker.IsPaused;
    }

    public async Task ChangeCategoryAsync(string appName, AppUsageCategory category)
    {
        await _repository.SetFocusAppCategoryAsync(appName, category);
        await LoadAsync();
    }

    private static string FormatDuration(int seconds)
    {
        var ts = TimeSpan.FromSeconds(seconds);
        return $"{(int)ts.TotalHours}h {ts.Minutes:00}m";
    }
}
