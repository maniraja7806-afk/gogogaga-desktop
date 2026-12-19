using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.ViewModels;

public sealed partial class CustomBannerViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;

    public ObservableCollection<CustomBannerItem> SavedBanners { get; } = new();
    public IReadOnlyList<MessageBannerPosition> Positions { get; } = Enum.GetValues<MessageBannerPosition>();
    public IReadOnlyList<MessageBannerStyle> Styles { get; } = Enum.GetValues<MessageBannerStyle>();

    [ObservableProperty] private string _editingId = string.Empty;
    [ObservableProperty] private string _title = "Focus Mode";
    [ObservableProperty] private string _message = "Focus mode is active.";
    [ObservableProperty] private MessageBannerPosition _selectedPosition = MessageBannerPosition.BelowNotch;
    [ObservableProperty] private int _durationSeconds = 5;
    [ObservableProperty] private string _accentColorHex = "#8585FF";
    [ObservableProperty] private MessageBannerStyle _selectedStyle = MessageBannerStyle.Accent;
    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public event EventHandler<CustomBannerItem>? PreviewBannerRequested;
    public event EventHandler? DismissBannerRequested;

    public CustomBannerViewModel(IStorageRepository repository)
    {
        _repository = repository;
    }

    public async Task LoadAsync()
    {
        var items = await _repository.GetCustomBannersAsync();
        SavedBanners.Clear();
        foreach (var item in items) SavedBanners.Add(item);
    }

    [RelayCommand]
    public void PreviewCurrent()
    {
        var draft = BuildDraft();
        PreviewBannerRequested?.Invoke(this, draft);
        StatusMessage = $"Previewing '{draft.Title}'.";
    }

    [RelayCommand]
    public void DismissActive()
    {
        DismissBannerRequested?.Invoke(this, EventArgs.Empty);
        StatusMessage = "Banner dismissed.";
    }

    [RelayCommand]
    public async Task SaveBannerAsync()
    {
        var item = BuildDraft();
        await _repository.UpsertCustomBannerAsync(item);
        EditingId = item.Id;
        await LoadAsync();
        StatusMessage = $"Saved banner '{item.Title}'.";
    }

    [RelayCommand]
    public void ShowSavedBanner(CustomBannerItem? item)
    {
        if (item == null) return;
        EditingId = item.Id;
        Title = item.Title;
        Message = item.Message;
        SelectedPosition = item.Position;
        DurationSeconds = item.DurationSeconds;
        AccentColorHex = item.AccentColorHex;
        SelectedStyle = item.Style;
        IsPinned = item.IsPinned;
        PreviewBannerRequested?.Invoke(this, item);
        StatusMessage = $"Showing '{item.Title}'.";
    }

    [RelayCommand]
    public async Task DeleteBannerAsync(CustomBannerItem? item)
    {
        if (item == null) return;
        await _repository.DeleteCustomBannerAsync(item.Id);
        await LoadAsync();
        StatusMessage = "Banner deleted.";
    }

    private CustomBannerItem BuildDraft() => new()
    {
        Id = string.IsNullOrWhiteSpace(EditingId) ? Guid.NewGuid().ToString("N") : EditingId,
        Title = string.IsNullOrWhiteSpace(Title) ? "GogoGaga" : Title.Trim(),
        Message = string.IsNullOrWhiteSpace(Message) ? "Focus mode is active." : Message.Trim(),
        Position = SelectedPosition,
        DurationSeconds = Math.Clamp(DurationSeconds, 1, 60),
        AccentColorHex = string.IsNullOrWhiteSpace(AccentColorHex) ? "#8585FF" : AccentColorHex.Trim(),
        Style = SelectedStyle,
        IsPinned = IsPinned
    };
}

public sealed partial class ModuleManagerViewModel : ObservableObject
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;

    public ObservableCollection<ModuleConfigItem> Modules { get; } = new();
    [ObservableProperty] private string _statusMessage = string.Empty;

    private static readonly IReadOnlyList<(string Id, string Title, string Cat)> DefaultCatalog =
    [
        ("System Monitor", "System Monitor", "System"),
        ("Music Player", "Music & Media", "Media"),
        ("Clipboard", "Clipboard History", "Productivity"),
        ("Focus Radar", "Screen Time & Focus", "Productivity"),
        ("Notifications", "Notification Center", "System"),
        ("Notes", "Notes & Checklists", "Productivity"),
        ("Calendar", "Calendar & Reminders", "Productivity"),
        ("File Shelf", "File Shelf 2.0", "Files"),
        ("GogoGaga Drop", "GogoGaga Drop (LAN)", "Files"),
        ("File Converter", "Image File Converter", "Files"),
        ("Custom Banners", "Custom Message Banner", "Companion"),
        ("AI Coding Monitor", "AI Coding Activity", "Developer"),
        ("Game Mode", "Game Mode HUD", "System"),
        ("Analytics & Revenue", "Website & Revenue", "Business"),
        ("Developer Utilities", "Developer Utilities", "Developer"),
        ("Weather & Converter", "Weather & Unit Converter", "Productivity"),
        ("Calculator & Timer", "Calculator & Timers", "Productivity"),
        ("Links & Search", "Bookmarks & Quick Search", "Productivity"),
        ("Capture & System", "Capture & Controls", "System"),
        ("Smart Desktop Search", "Smart Desktop Search", "Files")
    ];

    public ModuleManagerViewModel(IStorageRepository repository, ISettingsService settings)
    {
        _repository = repository;
        _settings = settings;
    }

    public async Task LoadAsync()
    {
        var saved = await _repository.GetModuleConfigsAsync();
        Modules.Clear();

        if (saved.Count == 0)
        {
            int idx = 0;
            foreach (var (id, title, cat) in DefaultCatalog)
            {
                Modules.Add(new ModuleConfigItem
                {
                    Id = id,
                    DisplayName = title,
                    Category = cat,
                    IsEnabled = true,
                    ShowInNotch = id is "System Monitor" or "Music Player" or "Clipboard",
                    IsPinnedFavorite = idx < 8,
                    SortOrder = idx++
                });
            }
            await _repository.SaveModuleConfigsAsync(Modules);
        }
        else
        {
            foreach (var m in saved) Modules.Add(m);
            foreach (var (id, title, cat) in DefaultCatalog)
            {
                if (Modules.All(x => !string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)))
                {
                    Modules.Add(new ModuleConfigItem
                    {
                        Id = id,
                        DisplayName = title,
                        Category = cat,
                        IsEnabled = true,
                        SortOrder = Modules.Count
                    });
                }
            }
        }
    }

    [RelayCommand]
    public void MoveUp(ModuleConfigItem? item)
    {
        if (item == null) return;
        int idx = Modules.IndexOf(item);
        if (idx <= 0) return;
        Modules.Move(idx, idx - 1);
    }

    [RelayCommand]
    public void MoveDown(ModuleConfigItem? item)
    {
        if (item == null) return;
        int idx = Modules.IndexOf(item);
        if (idx < 0 || idx >= Modules.Count - 1) return;
        Modules.Move(idx, idx + 1);
    }

    [RelayCommand]
    public async Task SaveModulesAsync()
    {
        await _repository.SaveModuleConfigsAsync(Modules);
        var pinned = Modules.Where(m => m.IsEnabled && m.IsPinnedFavorite).Select(m => m.Id).Take(8).ToList();
        var prof = _settings.Current.Clone();
        if (pinned.Count > 0)
            prof.QuickAccessRoutesCsv = string.Join(",", pinned);
        await _settings.SaveAsync(prof);
        StatusMessage = "Saved module preferences & updated Dashboard Quick Access shortcuts.";
    }
}
