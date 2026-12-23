using System.IO;
using System.Windows;
using GogoGaga.Core.Configuration;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Services;
using GogoGaga.FileTransfer.Services;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.UI.Theming;
using GogoGaga.Windows.Services;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace GogoGaga.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private ServiceProvider? _services;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private IslandWindow? _islandWindow;
    private DashboardWindow? _dashboardWindow;
    private CommandPaletteWindow? _paletteWindow;
    private CustomBannerWindow? _bannerWindow;
    private GameModeOverlayWindow? _gameOverlayWindow;

    public IServiceProvider Services => _services!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        string sanitizedUser = new string((Environment.UserName ?? "default").Where(char.IsLetterOrDigit).ToArray());
        _singleInstanceMutex = new Mutex(true, $@"Local\GogoGaga_Desktop_SingleInstance_{sanitizedUser}", out bool createdNew);
        if (!createdNew)
        {
            Shutdown(0);
            return;
        }

        base.OnStartup(e);
        AppPaths.EnsureDirectories();

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(AppPaths.LogsDirectory, "gogogaga-.log"), rollingInterval: RollingInterval.Day)
            .WriteTo.Debug()
            .CreateLogger();

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI exception");
            args.Handled = true;
        };

        var sc = new ServiceCollection();
        ConfigureServices(sc);
        _services = sc.BuildServiceProvider();

        var repo = _services.GetRequiredService<IStorageRepository>();
        await repo.InitializeAsync();

        var settings = _services.GetRequiredService<ISettingsService>();
        await settings.LoadAsync();
        await _services.GetRequiredService<IslandPositioningService>().InitializeAsync();

        ThemeManager.ApplyTheme(settings.Current.ThemeMode, settings.Current.AccentColorHex, settings.Current.IslandTransparency);
        settings.ProfileChanged += (_, p) =>
        {
            Dispatcher.Invoke(() => ThemeManager.ApplyTheme(p.ThemeMode, p.AccentColorHex, p.IslandTransparency));
        };

        // Preload key ViewModels
        await _services.GetRequiredService<MascotStudioViewModel>().LoadAsync();
        await _services.GetRequiredService<NotesViewModel>().LoadAsync();
        await _services.GetRequiredService<ClipboardViewModel>().LoadAsync();
        await _services.GetRequiredService<FileShelfViewModel>().LoadAsync();
        await _services.GetRequiredService<TimerProductivityViewModel>().LoadAsync();
        await _services.GetRequiredService<CalendarViewModel>().LoadAsync();
        await _services.GetRequiredService<WorldClockViewModel>().LoadAsync();
        await _services.GetRequiredService<CustomizationStudioViewModel>().LoadAsync();
        await _services.GetRequiredService<MiniWidgetsViewModel>().LoadAsync();
        _ = _services.GetRequiredService<MusicPlayerViewModel>().LoadAsync();
        _ = _services.GetRequiredService<WeatherViewModel>().LoadAsync();
        _ = _services.GetRequiredService<ConverterViewModel>().LoadAsync();
        _ = _services.GetRequiredService<FocusRadarViewModel>().LoadAsync();
        _ = _services.GetRequiredService<ModuleManagerViewModel>().LoadAsync();

        // Wire Floating Custom Message Banner & Anti-Cheat-Safe Game Mode Overlay
        _bannerWindow = _services.GetRequiredService<CustomBannerWindow>();
        var bannerVm = _services.GetRequiredService<CustomBannerViewModel>();
        bannerVm.PreviewBannerRequested += (_, item) => Dispatcher.Invoke(() => _bannerWindow.ShowBanner(item));
        bannerVm.DismissBannerRequested += (_, _) => Dispatcher.Invoke(() => _bannerWindow.Hide());
        _bannerWindow.BannerClicked += (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("Custom Banners"));

        _gameOverlayWindow = _services.GetRequiredService<GameModeOverlayWindow>();
        if (settings.Current.GameModeEnabled)
            _gameOverlayWindow.Show();

        // Start Windows hooks & background companion services
        _services.GetRequiredService<MascotReactionService>();
        _services.GetRequiredService<FocusTrackingService>();
        _services.GetRequiredService<DesktopActivityIntegrationService>();
        _services.GetRequiredService<ProfileManagementService>();
        _services.GetRequiredService<PerformanceOptimizationService>();
        _services.GetRequiredService<DevicePairingService>();
        _services.GetRequiredService<BackupRestoreService>();
        _services.GetRequiredService<ClipboardMonitorService>().Start();

        var paletteService = _services.GetRequiredService<CommandPaletteService>();
        paletteService.NavigateFeature = route => Dispatcher.Invoke(() => OpenDashboardTab(route));
        paletteService.StartQuickTimerMinutes = mins => Dispatcher.Invoke(() =>
        {
            var tvm = _services.GetRequiredService<TimerProductivityViewModel>();
            tvm.CountdownMinutes = mins;
            tvm.SelectMode("Countdown");
            if (!tvm.IsRunning) tvm.StartPauseCommand.Execute(null);
        });

        _services.GetRequiredService<FileShelfViewModel>().OpenDropRequested += (_, _) =>
            Dispatcher.Invoke(() => OpenDashboardTab("GogoGaga Drop"));

        var hotkey = _services.GetRequiredService<GlobalHotkeyService>();
        hotkey.HotkeyPressed += (_, _) => Dispatcher.Invoke(ToggleIslandOrDashboard);
        hotkey.PaletteHotkeyPressed += (_, _) => Dispatcher.Invoke(OpenCommandPalette);
        hotkey.Register(settings.Current.GlobalHotkey);
        hotkey.RegisterPalette(settings.Current.CommandPaletteHotkey);

        CreateTrayIcon();

        _islandWindow = _services.GetRequiredService<IslandWindow>();
        _islandWindow.ApplyInitialStartupPlacement();
        _islandWindow.Show();
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IStorageRepository>(_ => new SqliteStorageRepository(AppPaths.DatabasePath));
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<FloatingIslandSettingsService>();
        services.AddSingleton<IActivityBus, ActivityBus>();
        services.AddSingleton<SmartNotificationService>();
        services.AddSingleton<INotificationService>(sp => sp.GetRequiredService<SmartNotificationService>());

        services.AddSingleton<GlobalHotkeyService>();
        services.AddSingleton<ClipboardMonitorService>();
        services.AddSingleton<SystemMonitorService>();
        services.AddSingleton<ScreenCaptureAndRecordingService>();
        services.AddSingleton<LocalSpeechService>();

        services.AddSingleton<MascotEngineController>();
        services.AddSingleton<GogoDropServer>();
        services.AddSingleton<WeatherService>();
        services.AddSingleton<CurrencyRateService>();
        services.AddSingleton<MusicPlayerService>();
        services.AddSingleton<WindowsSystemMediaService>();
        services.AddSingleton<WindowsAudioService>();
        services.AddSingleton<MascotReactionService>();
        services.AddSingleton<FocusTrackingService>();
        services.AddSingleton<DesktopActivityIntegrationService>();
        services.AddSingleton<ProfileManagementService>();
        services.AddSingleton<GestureRecognitionService>();
        services.AddSingleton<PerformanceOptimizationService>();
        services.AddSingleton<DevicePairingService>();
        services.AddSingleton<IslandPositioningService>();
        services.AddSingleton<DesktopSearchService>();
        services.AddSingleton<BackupRestoreService>();
        services.AddSingleton<MiniWidgetService>();

        services.AddSingleton<NotchStudioViewModel>();
        services.AddSingleton<SystemMonitorDashboardViewModel>();
        services.AddSingleton<FocusRadarViewModel>();
        services.AddSingleton<NotificationsCenterViewModel>();
        services.AddSingleton<DesktopIntegrationsViewModel>();
        services.AddSingleton<ProfilesViewModel>();
        services.AddSingleton<EdgeGesturesViewModel>();
        services.AddSingleton<BatterySaverViewModel>();
        services.AddSingleton<CrossDeviceClipboardViewModel>();
        services.AddSingleton<DesktopSearchViewModel>();
        services.AddSingleton<BackupRestoreViewModel>();
        services.AddSingleton<MiniWidgetsViewModel>();
        services.AddSingleton<CommandPaletteService>();
        services.AddSingleton<CommandPaletteViewModel>();
        services.AddSingleton<MascotStudioViewModel>();
        services.AddSingleton<ClipboardViewModel>();
        services.AddSingleton<NotesViewModel>();
        services.AddSingleton<LinksSearchViewModel>();
        services.AddSingleton<WeatherViewModel>();
        services.AddSingleton<ConverterViewModel>();
        services.AddSingleton<DropViewModel>();
        services.AddSingleton<FileShelfViewModel>();
        services.AddSingleton<MusicPlayerViewModel>();
        services.AddSingleton<CaptureAndSystemViewModel>();
        services.AddSingleton<CalculatorViewModel>();
        services.AddSingleton<TimerProductivityViewModel>();
        services.AddSingleton<CalendarViewModel>();
        services.AddSingleton<DevUtilitiesViewModel>();
        services.AddSingleton<FileUtilitiesViewModel>();
        services.AddSingleton<AppLauncherViewModel>();
        services.AddSingleton<WorldClockViewModel>();
        services.AddSingleton<ExtraUtilitiesViewModel>();
        services.AddSingleton<CustomizationStudioViewModel>();
        services.AddSingleton<CustomBannerViewModel>();
        services.AddSingleton<ModuleManagerViewModel>();
        services.AddSingleton<FileConverterViewModel>();
        services.AddSingleton<AiCodingMonitorViewModel>();
        services.AddSingleton<GameModeViewModel>();
        services.AddSingleton<AnalyticsAndRevenueViewModel>();

        services.AddSingleton<IslandWindow>();
        services.AddSingleton<DashboardWindow>();
        services.AddSingleton<CommandPaletteWindow>();
        services.AddSingleton<CustomBannerWindow>();
        services.AddSingleton<GameModeOverlayWindow>();
    }

    public async void OpenClipboardEntryHighlight()
    {
        OpenDashboardTab("Clipboard");
        if (_services != null)
            await _services.GetRequiredService<ClipboardViewModel>().HighlightLatestAsync();
    }

    public void OpenDashboardTab(string? tabName = null)
    {
        _dashboardWindow ??= _services!.GetRequiredService<DashboardWindow>();
        if (!_dashboardWindow.IsVisible)
            _dashboardWindow.Show();
        if (_dashboardWindow.WindowState == WindowState.Minimized)
            _dashboardWindow.WindowState = WindowState.Normal;
        _dashboardWindow.EnsureWithinVisibleWorkArea();
        _dashboardWindow.Activate();
        if (!string.IsNullOrEmpty(tabName))
            _dashboardWindow.SelectSection(tabName);
    }

    private async void ToggleIslandOrDashboard()
    {
        if (_islandWindow == null) return;
        var settings = _services!.GetRequiredService<ISettingsService>();
        if (!settings.Current.ShowNotch || settings.Current.VisibilityMode == Domain.Enums.NotchVisibilityMode.Hidden)
        {
            var prof = settings.Current.Clone();
            prof.ShowNotch = true;
            if (prof.VisibilityMode == Domain.Enums.NotchVisibilityMode.Hidden)
                prof.VisibilityMode = Domain.Enums.NotchVisibilityMode.Always;
            await settings.SaveAsync(prof);
        }
        if (!_islandWindow.IsVisible) _islandWindow.Show();
        _islandWindow.ToggleExpandFromHotkey();
    }

    public async void OpenCommandPalette()
    {
        if (_services == null) return;
        _paletteWindow ??= _services.GetRequiredService<CommandPaletteWindow>();
        await _paletteWindow.OpenAndFocusAsync();
    }

    private void CreateTrayIcon()
    {
        System.Drawing.Icon? icon = null;
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
                icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
        }
        catch { }

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = icon ?? System.Drawing.SystemIcons.Application,
            Text = "GogoGaga — Your Desktop, Your Companion",
            Visible = true
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Show / Toggle Floating Notch", null, (_, _) => Dispatcher.Invoke(ToggleIslandOrDashboard));
        menu.Items.Add("Open Dashboard", null, (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("Overview")));
        menu.Items.Add("Notch Studio", null, (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("Notch Studio")));
        menu.Items.Add("Mascot & Eye Studio", null, (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("Mascot Studio")));
        menu.Items.Add("System Monitor", null, (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("System Monitor")));
        menu.Items.Add("GogoGaga Drop (Wi-Fi Share)", null, (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("GogoGaga Drop")));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Exit GogoGaga", null, (_, _) => Dispatcher.Invoke(ShutdownApp));

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(() => OpenDashboardTab("Overview"));
    }

    private async void ShutdownApp()
    {
        try
        {
            if (_services != null)
            {
                await _services.GetRequiredService<GogoDropServer>().StopSessionAsync();
                _services.GetRequiredService<WindowsSystemMediaService>().Dispose();
                _services.GetRequiredService<MusicPlayerService>().Dispose();
                _services.GetRequiredService<ScreenCaptureAndRecordingService>().Dispose();
                _services.GetRequiredService<ClipboardMonitorService>().Dispose();
                _services.GetRequiredService<GlobalHotkeyService>().Dispose();
                _services.GetRequiredService<LocalSpeechService>().Dispose();
                _services.GetRequiredService<TimerProductivityViewModel>().Dispose();
                _services.GetRequiredService<CalendarViewModel>().Dispose();
                _services.GetRequiredService<CaptureAndSystemViewModel>().Dispose();
                _services.GetRequiredService<SystemMonitorDashboardViewModel>().Dispose();
                _services.GetRequiredService<FocusTrackingService>().Dispose();
                _services.GetRequiredService<DesktopActivityIntegrationService>().Dispose();
                _services.GetRequiredService<ProfileManagementService>().Dispose();
                _services.GetRequiredService<PerformanceOptimizationService>().Dispose();
                _services.GetRequiredService<BackupRestoreService>().Dispose();
                _services.GetRequiredService<IslandPositioningService>().Dispose();
                _services.GetRequiredService<MascotReactionService>().Dispose();
                _services.GetRequiredService<WindowsAudioService>().Dispose();
                _services.GetRequiredService<WorldClockViewModel>().Dispose();
            }
        }
        catch { }
        finally
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
            _singleInstanceMutex?.Dispose();
            _singleInstanceMutex = null;
            Log.CloseAndFlush();
            Shutdown();
        }
    }
}
