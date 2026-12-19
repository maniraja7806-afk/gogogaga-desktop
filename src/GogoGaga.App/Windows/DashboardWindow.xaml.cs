using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using GogoGaga.App.Views;
using GogoGaga.Core.Interfaces;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;
using GogoGaga.Windows.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GogoGaga.App;

public partial class DashboardWindow : Window
{
    private const string MaximizePathData = "M 0,0.5 H 9.5 V 10 H 0 Z";
    private const string RestorePathData = "M 2.5,0.5 H 9.5 V 7.5 M 0.5,2.5 H 7.5 V 9.5 H 0.5 Z";

    private readonly IServiceProvider _sp;
    private readonly Dictionary<string, System.Windows.Controls.UserControl> _views = new();
    private bool _sidebarCollapsed;
    private Rect _savedRestoreBounds = new(100, 80, 1260, 800);

    public Rect LastSavedRestoreBounds => _savedRestoreBounds;

    public DashboardWindow(IServiceProvider sp)
    {
        InitializeComponent();
        _sp = sp;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        };
        Loaded += (_, _) =>
        {
            EnsureWithinVisibleWorkArea();
            UpdateMaximizeRestoreVisualState();
        };
        StateChanged += (_, _) => UpdateMaximizeRestoreVisualState();
        SelectSection("Overview");
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Native.WM_GETMINMAXINFO && DesktopWindowHelper.HandleMaximizeMinMaxInfo(hwnd, lParam))
        {
            handled = false; // Allow WPF tracking while clamping ptMaxPosition/ptMaxSize to monitor rcWork
        }
        return IntPtr.Zero;
    }

    public void EnsureWithinVisibleWorkArea()
    {
        if (WindowState == WindowState.Maximized || WindowState == WindowState.Minimized) return;
        double w = double.IsNaN(Width) || Width <= 0 ? 1260 : Width;
        double h = double.IsNaN(Height) || Height <= 0 ? 800 : Height;
        var clamped = DesktopWindowHelper.ClampWindowRectToVisibleWorkArea(new Rect(Left, Top, w, h));
        Left = clamped.Left;
        Top = clamped.Top;
        Width = clamped.Width;
        Height = clamped.Height;
        _savedRestoreBounds = clamped;
    }

    public void MinimizeDashboard()
    {
        WindowState = WindowState.Minimized;
    }

    public void ToggleMaximizeRestore()
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            if (_savedRestoreBounds.Width >= MinWidth && _savedRestoreBounds.Height >= MinHeight)
            {
                var clamped = DesktopWindowHelper.ClampWindowRectToVisibleWorkArea(_savedRestoreBounds);
                Left = clamped.Left;
                Top = clamped.Top;
                Width = clamped.Width;
                Height = clamped.Height;
            }
        }
        else
        {
            double curW = ActualWidth > 0 ? ActualWidth : Width;
            double curH = ActualHeight > 0 ? ActualHeight : Height;
            if (curW >= MinWidth && curH >= MinHeight)
                _savedRestoreBounds = new Rect(Left, Top, curW, curH);
            WindowState = WindowState.Maximized;
        }
        UpdateMaximizeRestoreVisualState();
    }

    public void UpdateMaximizeRestoreVisualState()
    {
        bool isMax = WindowState == WindowState.Maximized;
        MaxRestoreGlyph.Data = System.Windows.Media.Geometry.Parse(isMax ? RestorePathData : MaximizePathData);
        BtnMaximizeRestore.ToolTip = isMax ? "Restore Down" : "Maximize";
        WindowRootGrid.Margin = isMax ? new Thickness(6) : new Thickness(0);
    }

    public void CloseDashboard() => Close();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => MinimizeDashboard();
    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) => ToggleMaximizeRestore();
    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseDashboard();

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;

        // Safe-save valid unsaved studio changes before hiding only the dashboard window
        var notchVm = _sp.GetService<NotchStudioViewModel>();
        if (notchVm != null && notchVm.HasUnsavedChanges && string.IsNullOrEmpty(notchVm.EdgeLightColorError))
        {
            _ = notchVm.SaveChangesAsync();
        }

        var customVm = _sp.GetService<CustomizationStudioViewModel>();
        if (customVm != null && customVm.HasUnsavedChanges && string.IsNullOrEmpty(customVm.AccentColorError))
        {
            _ = customVm.ApplyAndSaveAsync();
        }

        var settings = _sp.GetService<ISettingsService>();
        if (settings != null && settings.HasActivePreview)
        {
            // Fallback clean revert if validation prevented saving a draft
            if ((notchVm?.HasUnsavedChanges ?? false) || (customVm?.HasUnsavedChanges ?? false))
                settings.CancelPreview();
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
        TitleSectionText.Text = name;
        UpdateActiveNavHighlight(name);
        if (IsLoaded)
            GogoGaga.Animations.AnimationHelpers.AnimatePageEntrance(view, 170);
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
