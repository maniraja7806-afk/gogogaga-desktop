using System.ComponentModel;
using System.Windows;
using GogoGaga.App.Views;
using GogoGaga.Core.Interfaces;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GogoGaga.App;

public partial class DashboardWindow : Window
{
    private readonly IServiceProvider _sp;
    private readonly Dictionary<string, System.Windows.Controls.UserControl> _views = new();
    private bool _sidebarCollapsed;

    public DashboardWindow(IServiceProvider sp)
    {
        InitializeComponent();
        _sp = sp;
        SelectSection("Overview");
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        var settings = _sp.GetService<ISettingsService>();
        if (settings != null && settings.HasActivePreview)
        {
            settings.CancelPreview();
            var notchVm = _sp.GetService<NotchStudioViewModel>();
            if (notchVm != null && notchVm.HasUnsavedChanges)
                notchVm.LoadFromSettings();
            var customVm = _sp.GetService<CustomizationStudioViewModel>();
            if (customVm != null && customVm.HasUnsavedChanges)
                _ = customVm.LoadAsync();
        }
        Hide();
    }

    public void SelectSection(string name)
    {
        if (!_views.TryGetValue(name, out var view))
        {
            view = name switch
            {
                "Overview" => new OverviewView(
                    _sp.GetRequiredService<INotificationService>(),
                    _sp.GetRequiredService<IStorageRepository>(),
                    _sp.GetService<SystemMonitorDashboardViewModel>(),
                    _sp.GetService<MusicPlayerViewModel>(),
                    _sp.GetService<TimerProductivityViewModel>(),
                    _sp.GetService<FocusRadarViewModel>(),
                    _sp.GetService<ISettingsService>()),
                "Additional Modules" => new ModulesHubView(),
                "Custom Banners" => new CustomBannersView(_sp.GetRequiredService<CustomBannerViewModel>()),
                "Module Manager" => new ModuleManagerView(_sp.GetRequiredService<ModuleManagerViewModel>()),
                "File Converter" => new FileConverterView(_sp.GetRequiredService<FileConverterViewModel>()),
                "AI Coding Monitor" => new AiCodingMonitorView(_sp.GetRequiredService<AiCodingMonitorViewModel>()),
                "Game Mode" => new GameModeView(_sp.GetRequiredService<GameModeViewModel>()),
                "Analytics & Revenue" => new AnalyticsAndRevenueView(_sp.GetRequiredService<AnalyticsAndRevenueViewModel>()),
                "Notch Studio" => new NotchStudioView(_sp.GetRequiredService<NotchStudioViewModel>(), _sp.GetRequiredService<MascotStudioViewModel>()),
                "Mascot Studio" or "Mascot Creator" => new MascotStudioView(_sp.GetRequiredService<MascotStudioViewModel>(), _sp.GetRequiredService<MascotEngineController>()),
                "Mini Widgets" => new MiniWidgetsView(_sp.GetRequiredService<MiniWidgetsViewModel>()),
                "Focus Radar" => new FocusRadarView(_sp.GetRequiredService<FocusRadarViewModel>()),
                "Notifications" => new NotificationsCenterView(_sp.GetRequiredService<NotificationsCenterViewModel>()),
                "Command Palette" => new CommandPaletteView(_sp.GetRequiredService<CommandPaletteViewModel>()),
                "Desktop Integrations" => new DesktopIntegrationsView(_sp.GetRequiredService<DesktopIntegrationsViewModel>()),
                "Profiles" => new ProfilesView(_sp.GetRequiredService<ProfilesViewModel>()),
                "Edge Gestures" => new EdgeGesturesView(_sp.GetRequiredService<EdgeGesturesViewModel>()),
                "Battery Saver" => new BatterySaverView(_sp.GetRequiredService<BatterySaverViewModel>()),
                "Cross-Device Clipboard" => new CrossDeviceClipboardView(_sp.GetRequiredService<CrossDeviceClipboardViewModel>()),
                "Smart Desktop Search" => new DesktopSearchView(_sp.GetRequiredService<DesktopSearchViewModel>()),
                "Backup & Restore" => new BackupRestoreView(_sp.GetRequiredService<BackupRestoreViewModel>()),
                "System Monitor" => new SystemMonitorView(_sp.GetRequiredService<SystemMonitorDashboardViewModel>()),
                "Clipboard" => new ClipboardView(_sp.GetRequiredService<ClipboardViewModel>()),
                "Notes" => new NotesView(_sp.GetRequiredService<NotesViewModel>()),
                "Links & Search" => new LinksSearchView(_sp.GetRequiredService<LinksSearchViewModel>()),
                "File Shelf" => new FileShelfView(_sp.GetRequiredService<FileShelfViewModel>()),
                "GogoGaga Drop" => new DropView(_sp.GetRequiredService<DropViewModel>()),
                "Music Player" => new MusicPlayerView(_sp.GetRequiredService<MusicPlayerViewModel>()),
                "Weather & Converter" => new WeatherAndConverterView(_sp.GetRequiredService<WeatherViewModel>(), _sp.GetRequiredService<ConverterViewModel>()),
                "Calculator & Timer" => new CalculatorAndTimerView(_sp.GetRequiredService<CalculatorViewModel>(), _sp.GetRequiredService<TimerProductivityViewModel>()),
                "Calendar" => new CalendarView(_sp.GetRequiredService<CalendarViewModel>()),
                "Capture & System" => new CaptureAndSystemView(_sp.GetRequiredService<CaptureAndSystemViewModel>(), _sp.GetRequiredService<ScreenCaptureAndRecordingService>()),
                "Developer Utilities" => new DevUtilitiesView(_sp.GetRequiredService<DevUtilitiesViewModel>()),
                "Files, Apps & Extras" => new FilesAppsClockExtrasView(
                    _sp.GetRequiredService<FileUtilitiesViewModel>(),
                    _sp.GetRequiredService<AppLauncherViewModel>(),
                    _sp.GetRequiredService<WorldClockViewModel>(),
                    _sp.GetRequiredService<ExtraUtilitiesViewModel>()),
                "Settings" => new CustomizationStudioView(
                    _sp.GetRequiredService<CustomizationStudioViewModel>(),
                    _sp.GetService<MascotStudioViewModel>()),
                _ => new OverviewView(
                    _sp.GetRequiredService<INotificationService>(),
                    _sp.GetRequiredService<IStorageRepository>(),
                    _sp.GetService<SystemMonitorDashboardViewModel>(),
                    _sp.GetService<MusicPlayerViewModel>(),
                    _sp.GetService<TimerProductivityViewModel>(),
                    _sp.GetService<FocusRadarViewModel>(),
                    _sp.GetService<ISettingsService>())
            };
            _views[name] = view;
        }

        MainContentHost.Content = view;
        UpdateActiveNavHighlight(name);
    }

    private void UpdateActiveNavHighlight(string activeName)
    {
        foreach (var btn in EnumerateSidebarButtons())
        {
            btn.Tag = string.Equals(btn.CommandParameter?.ToString(), activeName, StringComparison.OrdinalIgnoreCase)
                ? "ACTIVE"
                : null;
        }
    }

    private void OnNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.CommandParameter is string route)
            SelectSection(route);
    }

    private void OnToggleSidebarClick(object sender, RoutedEventArgs e)
    {
        _sidebarCollapsed = !_sidebarCollapsed;
        SidebarCol.Width = new GridLength(_sidebarCollapsed ? 68 : 244);
        var labelVis = _sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        BrandTextStack.Visibility = labelVis;
        foreach (var btn in EnumerateSidebarButtons())
        {
            if (btn.Content is System.Windows.Controls.StackPanel sp && sp.Children.Count > 1)
                sp.Children[1].Visibility = labelVis;
        }
    }

    private IEnumerable<System.Windows.Controls.Button> EnumerateSidebarButtons()
    {
        foreach (var child in NavStack.Children)
        {
            if (child is System.Windows.Controls.Button directBtn)
            {
                yield return directBtn;
            }
            else if (child is System.Windows.Controls.Expander exp && exp.Content is System.Windows.Controls.Panel panel)
            {
                foreach (var inner in panel.Children)
                {
                    if (inner is System.Windows.Controls.Button btn)
                        yield return btn;
                }
            }
        }
    }
}
