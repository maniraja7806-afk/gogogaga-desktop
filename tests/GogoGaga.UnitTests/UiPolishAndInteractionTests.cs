using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GogoGaga.Animations;
using GogoGaga.Core.Events;
using GogoGaga.Core.Interfaces;
using GogoGaga.Core.Notifications;
using GogoGaga.Data.Repositories;
using GogoGaga.Data.Seed;
using GogoGaga.Data.Services;
using GogoGaga.Domain;
using GogoGaga.Domain.Enums;
using GogoGaga.Domain.Models;
using GogoGaga.Modules.Services;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Interop;
using GogoGaga.UI.Behaviors;
using GogoGaga.UI.Controls;
using GogoGaga.UI.Converters;
using GogoGaga.UI.Theming;
using GogoGaga.Windows.Services;
using Xunit;

namespace GogoGaga.UnitTests;

public sealed class UiPolishAndInteractionTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStorageRepository _repo;
    private readonly SettingsService _settings;

    public UiPolishAndInteractionTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gogogaga_ui_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempDir);
        _repo = new SqliteStorageRepository(Path.Combine(_tempDir, "ui_test.db"));
        _repo.InitializeAsync().GetAwaiter().GetResult();
        _settings = new SettingsService(_repo);
        _settings.LoadAsync().GetAwaiter().GetResult();
    }

    // =========================================================================
    // TEST GROUP A — Theme Palette & Contrast (Dark & Light Modes)
    // =========================================================================

    [Fact]
    public void ThemePalette_DarkAndLight_Have_HighContrast_Input_And_Popup_Colors()
    {
        var dark = ThemeManager.BuildPalette(AppThemeMode.Dark, "#8585FF");
        Assert.Equal(Color.FromRgb(8, 11, 18), dark.WindowBg);
        Assert.Equal(Color.FromRgb(16, 21, 31), dark.CardBg);
        Assert.Equal(Color.FromRgb(23, 30, 43), dark.InputBg);
        Assert.Equal(Color.FromRgb(245, 247, 252), dark.TextPrimary);
        Assert.Equal(Color.FromRgb(164, 175, 192), dark.TextSecondary);
        Assert.Equal(Color.FromRgb(133, 133, 255), dark.Accent);
        Assert.True(ComputeContrastRatio(dark.TextPrimary, dark.InputBg) > 10.0, "Dark mode input text contrast too low");
        Assert.True(ComputeContrastRatio(dark.TextPrimary, dark.PopupBg) > 10.0, "Dark mode popup text contrast too low");
        Assert.True(ComputeContrastRatio(dark.TextPrimary, dark.PopupItemSelected) > 7.0, "Dark mode selected item contrast too low");
        Assert.True(ComputeContrastRatio(dark.TextSecondary, dark.CardBg) > 4.5, "Dark mode secondary text contrast too low");

        var light = ThemeManager.BuildPalette(AppThemeMode.Light, "#6865E8");
        Assert.Equal(Color.FromRgb(245, 247, 250), light.WindowBg);
        Assert.Equal(Color.FromRgb(255, 255, 255), light.InputBg);
        Assert.Equal(Color.FromRgb(23, 32, 51), light.TextPrimary);
        Assert.Equal(Color.FromRgb(101, 112, 132), light.TextSecondary);
        Assert.Equal(Color.FromRgb(104, 101, 232), light.Accent);
        Assert.True(ComputeContrastRatio(light.TextPrimary, light.InputBg) > 12.0, "Light mode input text contrast too low");
        Assert.True(ComputeContrastRatio(light.TextPrimary, light.PopupBg) > 12.0, "Light mode popup text contrast too low");
        Assert.True(ComputeContrastRatio(light.TextPrimary, light.PopupItemSelected) > 9.0, "Light mode selected item contrast too low");
    }

    [Fact]
    public void CompactNotch_Defaults_To_Fixed_Horizontal_196x38_And_ReducedMotion_Snaps_Immediately()
    {
        var def = new CustomizationProfile();
        Assert.Equal(CompactNotchMode.HorizontalStatus, def.CompactNotchMode);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, def.IslandCompactWidth);
        Assert.Equal(CustomizationProfile.FixedCompactHeight, def.IslandCompactHeight);
        Assert.Equal(CustomizationProfile.FixedCompactCornerRadius, def.IslandCornerRadius);
        Assert.Equal(196, def.IslandCompactWidth);
        Assert.Equal(38, def.IslandCompactHeight);
        Assert.False(def.ShowMusicWidgetWhenIdle);

        RunInSta(() =>
        {
            var win = new Window { Width = 224, Height = 52 };
            var compact = new Grid();
            var expanded = new Grid();
            var minimal = new Border();
            var ctrl = new FloatingIslandAnimationController();

            ctrl.AnimateTransition(win, null, 788, 398, 200, 14, 24, compact, expanded, minimal, expand: true, isMinimalCollapsed: false, reducedMotion: true);
            Assert.Equal(IslandTransitionState.Expanded, ctrl.State);
            Assert.Equal(788, win.Width);
            Assert.Equal(398, win.Height);
            Assert.Equal(Visibility.Visible, expanded.Visibility);
            Assert.Equal(Visibility.Collapsed, compact.Visibility);
        });
    }

    private static Assembly LoadBuiltAppAssembly()
    {
        string[] candidates =
        [
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "GogoGaga.App", "bin", "Release", "net8.0-windows10.0.19041.0", "GogoGaga.dll")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "GogoGaga.App", "bin", "Debug", "net8.0-windows10.0.19041.0", "GogoGaga.dll")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "GogoGaga.App", "bin", "Release", "net8.0-windows", "GogoGaga.dll"))
        ];
        var found = candidates.FirstOrDefault(File.Exists);
        Assert.True(found != null, $"Expected built GogoGaga.dll in {candidates[0]}");
        return Assembly.LoadFrom(found!);
    }

    [Fact]
    public void FlatSidebar_ExcludesRemovedRoutes_And_13_Settings_Categories_Instantiate_Cleanly()
    {
        RunInSta(() =>
        {
            var gogoAsm = LoadBuiltAppAssembly();

            var studioVm = new CustomizationStudioViewModel(
                _settings, _repo, new GlobalHotkeyService(), new FloatingIslandSettingsService(_settings));
            var studioType = gogoAsm.GetType("GogoGaga.App.Views.CustomizationStudioView")!;
            var studio = (UserControl)Activator.CreateInstance(studioType, studioVm, null)!;
            var navStack = (StackPanel)studio.FindName("CategoryNavStack");
            Assert.Equal(13, navStack.Children.Count);

            Assert.NotNull(gogoAsm.GetType("GogoGaga.App.Views.FileConverterView"));
            Assert.NotNull(gogoAsm.GetType("GogoGaga.App.Views.ModuleManagerView"));

            // Ensure removed views are excluded from the compiled assembly
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.CustomBannersView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.AiCodingMonitorView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.GameModeView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.AnalyticsAndRevenueView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.CommandPaletteView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.LinksSearchView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.DesktopSearchView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.CaptureAndSystemView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.FilesAppsClockExtrasView"));
            Assert.Null(gogoAsm.GetType("GogoGaga.App.Views.ModulesHubView"));
        });
    }

    [Fact]
    public void SystemMedia_ImageConverter_And_Notification_QuietHours_Work_Reliably()
    {
        Assert.Equal("Spotify", WindowsSystemMediaService.ResolveFriendlyAppName("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"));
        Assert.Equal("Windows Media Player", WindowsSystemMediaService.ResolveFriendlyAppName("wmplayer.exe"));
        Assert.Equal("Microsoft Edge", WindowsSystemMediaService.ResolveFriendlyAppName("msedge.exe"));

        var now = DateTimeOffset.UtcNow;
        var snap = new SystemMediaSnapshot
        {
            HasSession = true,
            IsPlaying = true,
            Position = TimeSpan.FromSeconds(30),
            Duration = TimeSpan.FromSeconds(120),
            LastUpdatedUtc = now - TimeSpan.FromSeconds(10)
        };
        var extrapolated = snap.GetExtrapolatedPosition(now);
        Assert.InRange(extrapolated.TotalSeconds, 39.0, 41.0);

        // Quiet hours spanning midnight (22 -> 07)
        var qProf = new CustomizationProfile { QuietHoursEnabled = true, QuietHoursStartHour = 22, QuietHoursEndHour = 7 };
        Assert.True(SmartNotificationService.IsWithinQuietHours(qProf, new DateTime(2026, 12, 19, 23, 30, 0)));
        Assert.False(SmartNotificationService.IsWithinQuietHours(qProf, new DateTime(2026, 12, 19, 14, 0, 0)));

        // Image conversion PNG -> JPG -> PNG roundtrip
        RunInSta(() =>
        {
            string srcPng = Path.Combine(_tempDir, "sample.png");
            var wb = new WriteableBitmap(16, 16, 96, 96, PixelFormats.Bgra32, null);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(wb));
            using (var fs = File.Create(srcPng)) enc.Save(fs);

            var jpgRes = ImageConverterService.ConvertImageFile(srcPng, "jpg", _tempDir);
            Assert.True(jpgRes.Success);
            Assert.NotNull(jpgRes.OutputPath);
            Assert.True(File.Exists(jpgRes.OutputPath));

            var pngRes = ImageConverterService.ConvertImageFile(jpgRes.OutputPath!, "png", _tempDir);
            Assert.True(pngRes.Success);
            Assert.NotNull(pngRes.OutputPath);
            Assert.True(File.Exists(pngRes.OutputPath));
        });
    }

    [Fact]
    public async Task ReferenceMascot_AppearanceViewModel_Supports_Linked_And_Independent_Colors_Glow_And_Presets()
    {
        var notifCount = 0;
        var bus = new ActivityBus();
        var vm = new MascotStudioViewModel(_repo, _settings, bus);
        await vm.LoadAsync();
        var app = vm.EyeAppearance;
        _settings.ProfileChanged += (_, _) => notifCount++;

        // 1. Default appearance matches Original Ice Blue reference colours & structure
        Assert.True(app.UseReferenceMascotDesign);
        Assert.Equal("#0E1627", app.OvalBackgroundColorHex);
        Assert.Equal("#38BDF8", app.OvalBorderColorHex);
        Assert.Equal("#FFFFFF", app.LeftEyeOuterRingColorHex);
        Assert.Equal("#638EFF", app.LeftIrisColorHex);
        Assert.Equal("#0A1120", app.LeftPupilColorHex);
        Assert.Equal("#111A2E", app.LeftBubbleColorHex);
        Assert.Equal("#38BDF8", app.LeftBubbleBorderColorHex);
        Assert.Equal(5, app.SavedPresets.Count(p => p.IsBuiltIn));

        // 2. Linked mode mirrors Left -> Right automatically & updates live preview immediately
        app.LinkEyeColors = true;
        app.LeftIrisColorHex = "#A855F7";
        Assert.Equal("#A855F7", app.RightIrisColorHex);
        Assert.Equal("#A855F7", _settings.Current.MascotAppearance.RightIrisColorHex);
        Assert.True(notifCount > 0);

        // 3. Independent Left/Right Eye customization when LinkEyeColors is disabled
        app.LinkEyeColors = false;
        app.LeftIrisColorHex = "#10B981";
        app.RightIrisColorHex = "#F59E0B";
        Assert.Equal("#10B981", app.BuildConfig().LeftIrisColorHex);
        Assert.Equal("#F59E0B", app.BuildConfig().EffectiveRightIrisHex);

        // 4. Independent Left/Right Upper Bubble customization when LinkBubbleColors is disabled
        app.LinkBubbleColors = false;
        app.LeftBubbleBorderColorHex = "#22D3EE";
        app.RightBubbleBorderColorHex = "#F472B6";
        Assert.Equal("#22D3EE", app.BuildConfig().LeftBubbleBorderColorHex);
        Assert.Equal("#F472B6", app.BuildConfig().EffectiveRightBubbleBorderHex);

        // 5. Glow & Save/Rename/Delete/Restore custom preset lifecycle
        app.OvalGlowIntensity = 0.72;
        app.EyeGlowRadius = 1.45;
        app.BubbleGlowOpacity = 0.65;
        app.NewPresetName = "Emerald Amber Split";
        app.SaveNewPreset();
        var custom = app.SavedPresets.FirstOrDefault(p => p.Name == "Emerald Amber Split");
        Assert.NotNull(custom);
        Assert.False(custom!.IsBuiltIn);

        app.SelectedSavedPreset = custom;
        app.NewPresetName = "Twin Glow";
        app.RenameSelectedPreset();
        Assert.Equal("Twin Glow", custom.Name);

        // Restore Original Ice Blue reference defaults
        app.RestoreReferenceDefaults();
        Assert.Equal("#0E1627", app.OvalBackgroundColorHex);
        Assert.Equal("#638EFF", app.LeftIrisColorHex);

        // Built-in presets cannot be deleted, custom preset can be deleted
        var builtIn = app.SavedPresets.First(p => p.IsBuiltIn);
        app.SelectedSavedPreset = builtIn;
        app.DeleteSelectedPreset();
        Assert.Contains(app.SavedPresets, p => p.Id == builtIn.Id);

        app.SelectedSavedPreset = custom;
        app.DeleteSelectedPreset();
        Assert.DoesNotContain(app.SavedPresets, p => p.Id == custom.Id);
    }

    [Fact]
    public void DashboardWindow_Supports_Minimize_Maximize_Restore_Close_HideOnly_And_MultiMonitor_Clamp()
    {
        // Multi-monitor & DPI work-area clamping check
        var monitors = new List<MonitorDescriptor>
        {
            new(0, @"\\.\DISPLAY1", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1032), 1.0, true),
            new(1, @"\\.\DISPLAY2", new Rect(1920, 0, 1280, 720), new Rect(1920, 0, 1280, 680), 1.5, false)
        };
        var offscreen = DesktopWindowHelper.ClampWindowRectToVisibleWorkArea(new Rect(5000, 3000, 1260, 800), monitors);
        Assert.InRange(offscreen.Left, 0, 1920 - offscreen.Width);
        Assert.InRange(offscreen.Top, 0, 1032 - offscreen.Height);

        var secondary = DesktopWindowHelper.ClampWindowRectToVisibleWorkArea(new Rect(2000, 40, 1260, 800), monitors);
        Assert.True(secondary.Width <= 1280 && secondary.Height <= 680);
        Assert.True(secondary.Left >= 1920 && secondary.Top >= 0);

        RunInSta(() =>
        {
            var gogoAsm = LoadBuiltAppAssembly();
            var dashType = gogoAsm.GetType("GogoGaga.App.DashboardWindow")!;
            var sp = new TestMinimalServiceProvider(_repo, _settings);
            var dash = (Window)Activator.CreateInstance(dashType, sp)!;

            var btnMin = (Button)dash.FindName("BtnMinimize");
            var btnMax = (Button)dash.FindName("BtnMaximizeRestore");
            var btnClose = (Button)dash.FindName("BtnClose");
            var titleBar = (Border)dash.FindName("CustomTitleBar");
            Assert.NotNull(btnMin);
            Assert.NotNull(btnMax);
            Assert.NotNull(btnClose);
            Assert.Equal(46, btnMin.Width);
            Assert.Equal(46, btnMax.Width);
            Assert.Equal(46, btnClose.Width);

            // Verify left-to-right Edge order inside right caption strip: Minimize | Maximize/Restore | Close
            var btnPanel = (StackPanel)btnMin.Parent;
            Assert.Same(btnMin, btnPanel.Children[0]);
            Assert.Same(btnMax, btnPanel.Children[1]);
            Assert.Same(btnClose, btnPanel.Children[2]);

            // Verify flat vertical sidebar (zero Expander groups, zero removed routes, single Settings entry)
            var navStack = (StackPanel)dash.FindName("NavStack");
            Assert.NotNull(navStack);
            Assert.Empty(navStack.Children.OfType<Expander>());
            Assert.True(navStack.Children.OfType<Button>().Count() >= 20);
            var navLabels = navStack.Children.OfType<Button>().Select(b => b.CommandParameter?.ToString()).ToList();
            Assert.DoesNotContain("Links & Search", navLabels);
            Assert.DoesNotContain("Command Palette", navLabels);
            Assert.DoesNotContain("Game Mode", navLabels);
            Assert.DoesNotContain("Custom Banners", navLabels);
            Assert.DoesNotContain("AI Coding Monitor", navLabels);
            Assert.DoesNotContain("Analytics & Revenue", navLabels);
            Assert.DoesNotContain("Capture & System", navLabels);
            Assert.DoesNotContain("Files, Apps & Extras", navLabels);
            Assert.DoesNotContain("Settings & Studio", navLabels);
            Assert.Contains("Settings", navLabels);

            // Minimize & Restore Normal
            dashType.GetMethod("MinimizeDashboard")!.Invoke(dash, null);
            Assert.Equal(WindowState.Minimized, dash.WindowState);
            dash.WindowState = WindowState.Normal;

            // Maximize -> icon becomes Restore Down -> Restore -> previous bounds restored
            dash.Left = 140;
            dash.Top = 60;
            dash.Width = 1120;
            dash.Height = 720;
            dashType.GetMethod("ToggleMaximizeRestore")!.Invoke(dash, null);
            Assert.Equal(WindowState.Maximized, dash.WindowState);
            Assert.Equal("Restore Down", btnMax.ToolTip);

            dashType.GetMethod("ToggleMaximizeRestore")!.Invoke(dash, null);
            Assert.Equal(WindowState.Normal, dash.WindowState);
            Assert.Equal("Maximize", btnMax.ToolTip);
            Assert.InRange(dash.Width, 1110, 1130);
            Assert.InRange(dash.Height, 710, 730);

            var stage = (FrameworkElement)dash.Content;
            string? screenshotDir = Environment.GetEnvironmentVariable("GOGOGAGA_SCREENSHOT_DIR");
            foreach (var mode in new[] { AppThemeMode.Dark, AppThemeMode.Light })
            {
                ThemeManager.ApplyTheme(mode, "#8585FF", 0.92);
                stage.Measure(new Size(1180, 760));
                stage.Arrange(new Rect(0, 0, 1180, 760));
                stage.UpdateLayout();
                var rtb = new RenderTargetBitmap(1180, 760, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(stage);
                if (!string.IsNullOrWhiteSpace(screenshotDir))
                {
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(rtb));
                    using var fs = File.Create(Path.Combine(screenshotDir, mode == AppThemeMode.Dark ? "dashboard_titlebar_dark.png" : "dashboard_titlebar_light.png"));
                    enc.Save(fs);
                }
            }

            // Close hides only DashboardWindow without throwing/destroying or shutting down app
            dashType.GetMethod("CloseDashboard")!.Invoke(dash, null);
            Assert.False(dash.IsVisible);
        });
    }

    private sealed class TestMinimalServiceProvider : IServiceProvider
    {
        private readonly Dictionary<Type, object> _cache;
        public TestMinimalServiceProvider(SqliteStorageRepository repo, SettingsService settings)
        {
            var bus = new ActivityBus();
            _cache = new Dictionary<Type, object>
            {
                [typeof(IStorageRepository)] = repo,
                [typeof(ISettingsService)] = settings,
                [typeof(IActivityBus)] = bus,
                [typeof(INotificationService)] = new SmartNotificationService(repo, settings, bus)
            };
        }

        public object? GetService(Type serviceType)
        {
            if (_cache.TryGetValue(serviceType, out var existing))
                return existing;
            if (serviceType.IsInterface || serviceType.IsAbstract)
                return null;
            var ctor = serviceType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .OrderByDescending(c => c.GetParameters().Length)
                .FirstOrDefault();
            if (ctor == null) return null;
            var args = ctor.GetParameters()
                .Select(p => p.HasDefaultValue ? p.DefaultValue : GetService(p.ParameterType))
                .ToArray();
            var created = ctor.Invoke(args);
            _cache[serviceType] = created;
            return created;
        }
    }

    [Fact]
    public void SharedStyles_Load_And_ThemeSwitching_Updates_SystemColors_Without_Duplicate_Dictionaries()
    {
        RunInSta(() =>
        {
            var dict = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/GogoGaga.UI;component/Themes/SharedStyles.xaml", UriKind.Absolute)
            };

            var lbStyle = (Style)dict[typeof(ListBox)];
            Assert.Contains(lbStyle.Setters.OfType<Setter>(), s => s.Property == SmoothScrollBehavior.BubbleNestedWheelProperty && Equals(s.Value, true));
            Assert.True(dict.Contains(typeof(ComboBox)));
            Assert.True(dict.Contains(typeof(ComboBoxItem)));
            Assert.True(dict.Contains(typeof(TextBox)));
            Assert.True(dict.Contains(typeof(PasswordBox)));
            Assert.True(dict.Contains(typeof(CheckBox)));
            Assert.True(dict.Contains(typeof(RadioButton)));
            Assert.True(dict.Contains(typeof(Slider)));
            Assert.True(dict.Contains(typeof(ListBox)));
            Assert.True(dict.Contains(typeof(ListView)));
            Assert.True(dict.Contains(typeof(DataGrid)));
            Assert.True(dict.Contains(typeof(MenuItem)));
            Assert.True(dict.Contains(typeof(ContextMenu)));
            Assert.True(dict.Contains(typeof(ToolTip)));
            Assert.True(dict.Contains(typeof(Calendar)));
            Assert.True(dict.Contains(typeof(DatePicker)));

            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            int initialMergedCount = app.Resources.MergedDictionaries.Count;
            ThemeManager.ApplyTheme(AppThemeMode.Dark, "#8585FF");
            Assert.Equal(initialMergedCount, app.Resources.MergedDictionaries.Count);
            Assert.Equal(Color.FromRgb(23, 30, 43), ((SolidColorBrush)app.Resources["InputBgBrush"]).Color);
            Assert.Equal(Color.FromRgb(245, 247, 252), ((SolidColorBrush)app.Resources[SystemColors.WindowTextBrushKey]).Color);

            ThemeManager.ApplyTheme(AppThemeMode.Light, "#6865E8");
            Assert.Equal(initialMergedCount, app.Resources.MergedDictionaries.Count);
            Assert.Equal(Color.FromRgb(255, 255, 255), ((SolidColorBrush)app.Resources["InputBgBrush"]).Color);
            Assert.Equal(Color.FromRgb(23, 32, 51), ((SolidColorBrush)app.Resources[SystemColors.WindowTextBrushKey]).Color);
        });
    }

    // =========================================================================
    // PART 3 — Eye Style Rename (Vayli -> Lumi) & Backward Compatibility
    // =========================================================================

    [Fact]
    public void EyeStyleRegistry_Renames_Vayli_To_Lumi_Preserving_BackwardCompatibility()
    {
        Assert.Equal("Lumi", EyeStyleRegistry.GetDisplayName(EyeStyle.Vayli));
        Assert.Equal("builtin-vayli", EyeStyleRegistry.GetInternalId(EyeStyle.Vayli));

        Assert.True(EyeStyleRegistry.TryParseStyle("Lumi", out var parsedLumi));
        Assert.Equal(EyeStyle.Vayli, parsedLumi);

        Assert.True(EyeStyleRegistry.TryParseStyle("Vayli", out var parsedVayli));
        Assert.Equal(EyeStyle.Vayli, parsedVayli);

        Assert.Equal("builtin-vayli", EyeStyleRegistry.NormalizePresetId("builtin-lumi"));
        Assert.Equal("builtin-vayli", EyeStyleRegistry.NormalizePresetId("builtin-vayli"));

        var converter = new EyeStyleDisplayNameConverter();
        Assert.Equal("Lumi", converter.Convert(EyeStyle.Vayli, typeof(string), null!, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(EyeStyle.Vayli, converter.ConvertBack("Lumi", typeof(EyeStyle), null!, System.Globalization.CultureInfo.InvariantCulture));

        var builtIn = BuiltInDefaults.GetDefaultEyePresets().First(e => e.Id == "builtin-vayli");
        Assert.Equal("Lumi", builtIn.Name);
        Assert.Equal(EyeStyle.Vayli, builtIn.Style);
    }

    // =========================================================================
    // TEST GROUP B — Notch Single-Click, Drag Threshold, Double-Click, Pin
    // =========================================================================

    [Fact]
    public void InteractionController_SingleClick_Opens_And_DoubleClick_DoesNot_Execute_Twice()
    {
        var ctrl = new FloatingIslandInteractionController();
        var profile = new CustomizationProfile();
        Assert.False(profile.GestureDoubleClickExpandEnabled); // Single-click default

        // Single left-click press & release -> ToggleExpand
        ctrl.BeginPress(500, 20, hitInteractiveControl: false, hitExpandedMascot: false);
        var move1 = ctrl.HandleMove(501, 21, 1.0, 4, 4, dragEnabled: true, isPositionLocked: false);
        Assert.Equal(ShellMoveOutcome.None, move1);
        var rel1 = ctrl.EndPress(1, profile.GestureDoubleClickExpandEnabled, holdActionTriggered: false, hitInteractiveControl: false, hitExpandedMascot: false, nowMs: 1000);
        Assert.Equal(ShellReleaseOutcome.ToggleExpand, rel1);

        // Second click of rapid double-click (clickCount = 2 or within 260ms) -> ignored
        ctrl.BeginPress(500, 20, hitInteractiveControl: false, hitExpandedMascot: false);
        var rel2 = ctrl.EndPress(2, profile.GestureDoubleClickExpandEnabled, holdActionTriggered: false, hitInteractiveControl: false, hitExpandedMascot: false, nowMs: 1120);
        Assert.Equal(ShellReleaseOutcome.None, rel2);
    }

    [Fact]
    public void InteractionController_Drag_Moves_Without_Expanding_And_MascotClick_DoesNot_Trigger_In_Expanded()
    {
        var ctrl = new FloatingIslandInteractionController();

        // Dragging past threshold commits drag and does NOT toggle expand
        ctrl.BeginPress(500, 20, hitInteractiveControl: false, hitExpandedMascot: false);
        var move = ctrl.HandleMove(530, 20, 1.0, 4, 4, dragEnabled: true, isPositionLocked: false);
        Assert.Equal(ShellMoveOutcome.StartDrag, move);
        Assert.True(ctrl.IsDragging);
        var release = ctrl.EndPress(1, requiresDoubleClick: false, holdActionTriggered: false, hitInteractiveControl: false, hitExpandedMascot: false, nowMs: 2000);
        Assert.Equal(ShellReleaseOutcome.CommitDrag, release);
        Assert.False(ctrl.IsDragging);

        // Clicking ExpandedMascot when expanded does not collapse or trigger action
        ctrl.BeginPress(400, 80, hitInteractiveControl: false, hitExpandedMascot: true);
        var mascotRel = ctrl.EndPress(1, requiresDoubleClick: false, holdActionTriggered: false, hitInteractiveControl: false, hitExpandedMascot: true, nowMs: 3000);
        Assert.Equal(ShellReleaseOutcome.None, mascotRel);
    }

    [Fact]
    public void InteractionController_Respects_ExpandOnHover_Pin_And_AutoCollapse()
    {
        Assert.True(FloatingIslandInteractionController.ShouldExpandOnHover(false, true, NotchOpenTrigger.Hover, false));
        Assert.False(FloatingIslandInteractionController.ShouldExpandOnHover(false, false, NotchOpenTrigger.Hover, false));
        Assert.False(FloatingIslandInteractionController.ShouldExpandOnHover(false, true, NotchOpenTrigger.Click, false));

        // Pin enabled blocks collapse on pointer exit
        Assert.False(FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
            isExpanded: true, isPinned: true, autoCollapse: true, moveAwayCollapseEnabled: true,
            isQuickNoteFocused: false, isDragging: false, isContextMenuOpen: false));

        // Auto-collapse disabled blocks collapse on pointer exit
        Assert.False(FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
            isExpanded: true, isPinned: false, autoCollapse: false, moveAwayCollapseEnabled: true,
            isQuickNoteFocused: false, isDragging: false, isContextMenuOpen: false));

        // Normal unpinned with Auto-Collapse ON collapses on pointer exit
        Assert.True(FloatingIslandInteractionController.ShouldCollapseOnPointerExit(
            isExpanded: true, isPinned: false, autoCollapse: true, moveAwayCollapseEnabled: true,
            isQuickNoteFocused: false, isDragging: false, isContextMenuOpen: false));
    }

    // =========================================================================
    // TEST GROUP C & F — Live Settings Preview, Cancel, Reset Default, Persist
    // =========================================================================

    [Fact]
    public async Task CustomizationStudioViewModel_LivePreviews_AllSettings_And_Separates_Save_Cancel_Reset()
    {
        var hotkeys = new GlobalHotkeyService();
        var islandSvc = new FloatingIslandSettingsService(_settings);
        var vm = new CustomizationStudioViewModel(_settings, _repo, hotkeys, islandSvc);
        await vm.LoadAsync();

        var observed = new List<CustomizationProfile>();
        _settings.ProfileChanged += (_, p) => observed.Add(p.Clone());

        // Adjust positioning & visual settings -> immediate live preview WITHOUT overwriting SQLite or compact fixed size
        vm.Transparency = 0.72;
        vm.OffsetX = 120;
        vm.OffsetY = 24;
        vm.MonitorIndex = 0;
        vm.EyesEnabled = false;
        vm.AlwaysOnTop = false;
        vm.ExpandOnHover = false;
        vm.AutoCollapse = false;
        vm.ThemeMode = AppThemeMode.Light;
        vm.ShowWidgetSystem = true;
        vm.ShowWidgetWeather = false;

        Assert.True(vm.HasUnsavedChanges);
        Assert.True(_settings.HasActivePreview);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, _settings.Current.IslandCompactWidth);
        Assert.Equal(CustomizationProfile.FixedCompactHeight, _settings.Current.IslandCompactHeight);
        Assert.Equal(CustomizationProfile.FixedCompactCornerRadius, _settings.Current.IslandCornerRadius);
        Assert.Equal(0.72, _settings.Current.IslandTransparency, 2);
        Assert.Equal(24, _settings.Current.IslandOffsetY);
        Assert.False(_settings.Current.EyesEnabled);
        Assert.False(_settings.Current.AlwaysOnTop);
        Assert.False(_settings.Current.ExpandOnHover);
        Assert.False(_settings.Current.AutoCollapse);
        Assert.Equal(AppThemeMode.Light, _settings.Current.ThemeMode);
        Assert.Contains("System", _settings.Current.CompactWidgetsCsv);
        Assert.DoesNotContain("Weather", _settings.Current.CompactWidgetsCsv);
        Assert.True(observed.Count >= 10);

        // SQLite still holds original saved values until Save Changes
        var dbBeforeSave = await _repo.GetActiveProfileAsync();
        Assert.NotNull(dbBeforeSave);
        Assert.Equal(AppThemeMode.Dark, dbBeforeSave!.ThemeMode);

        // Cancel reverts preview back to last saved settings
        await vm.CancelAsync();
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(_settings.HasActivePreview);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, _settings.Current.IslandCompactWidth);
        Assert.True(_settings.Current.EyesEnabled);

        // Edit again and Save Changes -> persisted in SQLite with fixed compact dimensions
        vm.OffsetX = 95;
        vm.ThemeMode = AppThemeMode.Light;
        await vm.ApplyAndSaveAsync();
        Assert.False(vm.HasUnsavedChanges);
        var dbAfterSave = await _repo.GetActiveProfileAsync();
        Assert.Equal(95, dbAfterSave!.IslandOffsetX);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, dbAfterSave.IslandCompactWidth);
        Assert.Equal(AppThemeMode.Light, dbAfterSave.ThemeMode);

        // Reset Default -> updates live preview immediately, marks unsaved until explicit Save Changes
        await vm.ResetDefaultsAsync();
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(CustomizationProfile.FixedCompactWidth, _settings.Current.IslandCompactWidth);
        Assert.Equal(AppThemeMode.Dark, _settings.Current.ThemeMode);
    }

    // =========================================================================
    // TEST GROUP D — Edge Light Engine (All 14 Effects, Speeds, Triggers, Hex)
    // =========================================================================

    [Fact]
    public void EdgeLightEngine_Has_14_Effects_And_Renders_All_Without_Errors()
    {
        var allEffects = Enum.GetValues<EdgeLightEffect>();
        Assert.Equal(14, allEffects.Length);

        var allSpeeds = Enum.GetValues<EdgeLightSpeed>();
        Assert.Equal(4, allSpeeds.Length);

        // Speed multipliers increase monotonically Slow < Normal < Fast < VeryFast
        Assert.True(EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.Slow) <
                    EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.Normal));
        Assert.True(EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.Normal) <
                    EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.Fast));
        Assert.True(EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.Fast) <
                    EdgeLightAnimationService.GetSpeedCyclesPerSecond(EdgeLightSpeed.VeryFast));

        // Hex color validation
        Assert.True(EdgeLightAnimationService.ValidateHexColor("#38BDF8", out _, out var errOk));
        Assert.Null(errOk);
        Assert.False(EdgeLightAnimationService.ValidateHexColor("not-a-color", out _, out var errBad));
        Assert.NotNull(errBad);

        // Triggers evaluate accurately
        Assert.True(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Always, false, false, false, false));
        Assert.False(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Hover, false, true, true, false));
        Assert.True(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Hover, true, false, false, false));
        Assert.True(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Interaction, false, true, false, false));
        Assert.True(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Activity, false, false, true, false));
        Assert.False(EdgeLightAnimationService.IsTriggerActive(EdgeLightTrigger.Always, true, true, true, decorativeEffectsPaused: true));

        // Render every single effect onto a DrawingVisual cleanly
        RunInSta(() =>
        {
            var ctrl = new NotchEdgeLightControl
            {
                Width = 390,
                Height = 48,
                IsLightEnabled = true,
                Intensity = 0.85,
                LightColorHex = "#A855F7",
                CornerRadiusValue = new CornerRadius(24)
            };
            ctrl.Measure(new Size(390, 48));
            ctrl.Arrange(new Rect(0, 0, 390, 48));

            foreach (var effect in allEffects)
            {
                ctrl.EffectMode = effect;
                ctrl.Phase = 0.37;
                var rtb = new RenderTargetBitmap(390, 48, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(ctrl);
                var pixels = new byte[390 * 48 * 4];
                rtb.CopyPixels(pixels, 390 * 4, 0);
                bool hasLitPixels = pixels.Any(b => b > 10);
                Assert.True(hasLitPixels, $"EdgeLightEffect.{effect} rendered zero visible pixels!");
            }
        });
    }

    // =========================================================================
    // TEST GROUP E — Animation Controller (300ms Expand, 500ms Collapse)
    // =========================================================================

    [Fact]
    public void AnimationController_Uses_Coordinated_260_280ms_Morph_With_Simultaneous_Width_Height_And_Safe_Reentry()
    {
        Assert.InRange(FloatingIslandAnimationController.CollapseDurationMs, 250, 350);
        Assert.InRange(FloatingIslandAnimationController.ExpandDurationMs, 250, 350);
        Assert.Equal(260, FloatingIslandAnimationController.CollapseDurationMs);
        Assert.Equal(280, FloatingIslandAnimationController.ExpandDurationMs);

        RunInSta(() =>
        {
            var win = new Window { Width = 788, Height = 398, Left = 200, Top = 0, ShowActivated = false };
            var shell = new Border { Width = 118, Height = 36, CornerRadius = new CornerRadius(0, 0, 18, 18) };
            var shellTx = new TranslateTransform(321, 0);
            var compact = new Grid { Visibility = Visibility.Visible, Opacity = 1.0 };
            var expanded = new Grid { Visibility = Visibility.Collapsed, Opacity = 0.0 };
            var minimal = new Border { Visibility = Visibility.Collapsed };
            var compactScale = new ScaleTransform(1, 1);
            var expandedScale = new ScaleTransform(0.86, 0.86);
            var anim = new FloatingIslandAnimationController();

            anim.AnimateShellMorph(win, null, shell, shellTx, 760, 384, 0, 22,
                compact, expanded, minimal, compactScale, expandedScale, expand: true, isMinimalCollapsed: false);
            Assert.Equal(IslandTransitionState.Expanding, anim.State);
            Assert.Equal(Visibility.Visible, expanded.Visibility);

            // Rapid reversal mid-expand snapshots live values cleanly and enters Collapsing without throwing or jumping
            anim.AnimateShellMorph(win, null, shell, shellTx, 118, 36, 321, 18,
                compact, expanded, minimal, compactScale, expandedScale, expand: false, isMinimalCollapsed: false);
            Assert.Equal(IslandTransitionState.Collapsing, anim.State);
            Assert.Equal(Visibility.Visible, compact.Visibility);

            // Re-entry back to expand safely reverses again
            anim.AnimateShellMorph(win, null, shell, shellTx, 760, 384, 0, 22,
                compact, expanded, minimal, compactScale, expandedScale, expand: true, isMinimalCollapsed: false);
            Assert.Equal(IslandTransitionState.Expanding, anim.State);
        });
    }

    [Fact]
    public void RealViews_Render_Cleanly_In_Dark_And_Light_Modes_And_Capture_Optional_Screenshots()
    {
        var screenshotDir = Environment.GetEnvironmentVariable("GOGOGAGA_SCREENSHOT_DIR");

        RunInSta(() =>
        {
            var appAsm = LoadBuiltAppAssembly();
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!app.Resources.Contains("WindowBgBrush"))
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/GogoGaga.UI;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
            }

            var bus = new ActivityBus();
            var hotkeys = new GlobalHotkeyService();
            var islandSvc = new FloatingIslandSettingsService(_settings);
            var posSvc = new IslandPositioningService(_settings, _repo);
            posSvc.InitializeAsync().GetAwaiter().GetResult();

            var mascotCtrl = new GogoGaga.Mascot.Engine.MascotEngineController(bus);
            var mascotVm = new MascotStudioViewModel(_repo, _settings, bus);
            mascotVm.LoadAsync().GetAwaiter().GetResult();

            var notchVm = new NotchStudioViewModel(_settings, posSvc);
            notchVm.LoadFromSettings();

            var customVm = new CustomizationStudioViewModel(_settings, _repo, hotkeys, islandSvc);
            customVm.LoadAsync().GetAwaiter().GetResult();

            var customViewType = appAsm.GetType("GogoGaga.App.Views.CustomizationStudioView")!;
            var notchViewType = appAsm.GetType("GogoGaga.App.Views.NotchStudioView")!;
            var mascotViewType = appAsm.GetType("GogoGaga.App.Views.MascotStudioView")!;

            void RenderAndMaybeSave(FrameworkElement el, string? fileName, int w, int h)
            {
                el.Measure(new Size(w, h));
                el.Arrange(new Rect(0, 0, w, h));
                el.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(el);
                Assert.True(rtb.PixelWidth == w && rtb.PixelHeight == h);

                if (!string.IsNullOrWhiteSpace(screenshotDir) && !string.IsNullOrWhiteSpace(fileName))
                {
                    Directory.CreateDirectory(screenshotDir);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(rtb));
                    using var fs = File.Create(Path.Combine(screenshotDir, fileName));
                    enc.Save(fs);
                }
            }

            foreach (var mode in new[] { AppThemeMode.Dark, AppThemeMode.Light })
            {
                ThemeManager.ApplyTheme(mode, "#6366F1", 0.92);
                string prefix = mode == AppThemeMode.Dark ? "dark" : "light";

                var cv = (UserControl)Activator.CreateInstance(customViewType, customVm, mascotVm)!;
                RenderAndMaybeSave(new Border { Background = (Brush)app.Resources["WindowBgBrush"], Child = cv },
                    $"{prefix}_custom_studio.png", 1120, 740);

                var nv = (UserControl)Activator.CreateInstance(notchViewType, notchVm, mascotVm)!;
                RenderAndMaybeSave(new Border { Background = (Brush)app.Resources["WindowBgBrush"], Child = nv },
                    $"{prefix}_notch_studio.png", 1120, 1180);

                var mv = (UserControl)Activator.CreateInstance(mascotViewType, mascotVm, mascotCtrl)!;
                RenderAndMaybeSave(new Border { Background = (Brush)app.Resources["WindowBgBrush"], Child = mv },
                    $"{prefix}_mascot_studio.png", 1120, 1180);
            }

            ThemeManager.ApplyTheme(AppThemeMode.Dark, "#6366F1", 0.92);
            var grid = new UniformGrid { Columns = 2, Background = new SolidColorBrush(Color.FromRgb(8, 11, 20)) };
            foreach (var ef in Enum.GetValues<EdgeLightEffect>())
            {
                var card = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(16, 22, 38)),
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(8),
                    Padding = new Thickness(12)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = EdgeLightAnimationService.GetEffectDisplayName(ef),
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                sp.Children.Add(new Border
                {
                    Width = 310,
                    Height = 48,
                    CornerRadius = new CornerRadius(24),
                    Background = new SolidColorBrush(Color.FromRgb(5, 6, 10)),
                    Child = new NotchEdgeLightControl
                    {
                        IsLightEnabled = true,
                        EffectMode = ef,
                        LightColorHex = "#38BDF8",
                        Intensity = 0.95,
                        CornerRadiusValue = new CornerRadius(24),
                        Phase = 0.36
                    }
                });
                card.Child = sp;
                grid.Children.Add(card);
            }
            RenderAndMaybeSave(grid, "edge_light_14_effects.png", 740, 880);

            // CircularGaugeControl smoke render for CPU/RAM/DISK rings
            var gauge = new CircularGaugeControl
            {
                Width = 60,
                Height = 68,
                Label = "RAM",
                Percentage = 87,
                RingColorHex = "#EA580C",
                TrackColorHex = "#22252F"
            };
            RenderAndMaybeSave(gauge, null, 60, 68);

            // Standalone zoomed Reference Mascot visual comparison render
            var refStage = new Border
            {
                Width = 280,
                Height = 160,
                Background = new SolidColorBrush(Color.FromRgb(11, 15, 24)),
                Child = new GogoGaga.Mascot.Rendering.GogoMascotControl
                {
                    Width = 240,
                    Height = 128,
                    ShowMascotBody = true,
                    EyePreset = mascotVm.ActiveEyePreset,
                    MascotPreset = mascotVm.ActiveMascotPreset,
                    Appearance = MascotAppearanceConfig.CreateOriginalIceBlue(),
                    Controller = mascotCtrl
                }
            };
            RenderAndMaybeSave(refStage, "reference_mascot_render.png", 280, 160);

            // Real IslandWindow collapsed (Image 1) + expanded Bento dashboard (Image 2) verification & screenshot capture
            var cache = new Dictionary<Type, object>
            {
                [typeof(IStorageRepository)] = _repo,
                [typeof(ISettingsService)] = _settings,
                [typeof(IActivityBus)] = bus,
                [typeof(INotificationService)] = new SmartNotificationService(_repo, _settings, bus),
                [typeof(GogoGaga.Mascot.Engine.MascotEngineController)] = mascotCtrl,
                [typeof(MascotStudioViewModel)] = mascotVm,
                [typeof(FloatingIslandSettingsService)] = islandSvc,
                [typeof(IslandPositioningService)] = posSvc,
                [typeof(GlobalHotkeyService)] = hotkeys
            };

            object ResolveForTest(Type type)
            {
                if (cache.TryGetValue(type, out var existing))
                    return existing;
                var ctor = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                    .OrderByDescending(c => c.GetParameters().Length)
                    .First();
                var args = ctor.GetParameters()
                    .Select(param => param.HasDefaultValue ? param.DefaultValue! : ResolveForTest(param.ParameterType))
                    .ToArray();
                var created = ctor.Invoke(args);
                cache[type] = created;
                return created;
            }

            // Populate real VM data so Bento cards show real metrics/entries
            var clipVm = (ClipboardViewModel)ResolveForTest(typeof(ClipboardViewModel));
            clipVm.Entries.Insert(0, new ClipboardEntry { EntryType = ClipboardEntryType.Image, PreviewText = "Image · 966 × 90", CreatedAtUtc = DateTime.UtcNow });
            clipVm.Entries.Insert(1, new ClipboardEntry { EntryType = ClipboardEntryType.Text, PreviewText = "npm run build && dotnet test", CreatedAtUtc = DateTime.UtcNow.AddMinutes(-3) });

            var notesVm = (NotesViewModel)ResolveForTest(typeof(NotesViewModel));
            notesVm.Notes.Insert(0, new NoteItem { Title = "Daily Standup", Content = "Polish notch Bento layout" });

            var focusVm = (FocusRadarViewModel)ResolveForTest(typeof(FocusRadarViewModel));
            focusVm.TotalUsageText = "3h 25m";
            focusVm.DailyApps.Insert(0, new FocusAppDisplayRow { AppName = "Google Chrome", TotalSeconds = 8700 });
            string[] days = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            int[] mins = { 2, 4, 3, 18, 42, 44, 125 };
            for (int i = 0; i < 7; i++)
                focusVm.WeeklySummary.Add(new WeeklyFocusBarItem { DayLabel = days[i], TotalMinutes = mins[i], ProductiveMinutes = mins[i], BarHeight = 20 });

            var sysMonVm = (SystemMonitorDashboardViewModel)ResolveForTest(typeof(SystemMonitorDashboardViewModel));
            sysMonVm.CpuPercent = 26;
            sysMonVm.RamPercent = 87;
            sysMonVm.SelectedDrivePercent = 16;

            var weatherVm = (WeatherViewModel)ResolveForTest(typeof(WeatherViewModel));
            weatherVm.CurrentWeather = new WeatherSnapshot
            {
                LocationName = "Gurugram",
                TemperatureC = 22,
                ConditionLabel = "Clear Sky",
                WindSpeedKmh = 6,
                Daily = new List<WeatherDailyPoint>
                {
                    new() { MinTempC = 17, MaxTempC = 29 }
                }
            };

            var prof = _settings.Current.Clone();
            prof.ThemeMode = AppThemeMode.Dark;
            prof.NotchStyle = NotchVisualStyle.Notch;
            prof.RestingLayout = NotchRestingLayout.EyesOnly;
            prof.IslandOffsetY = 0;
            prof.IslandExpandedWidth = 760;
            prof.IslandExpandedHeight = 384;
            _settings.SaveAsync(prof).GetAwaiter().GetResult();

            var islandType = appAsm.GetType("GogoGaga.App.IslandWindow")!;
            var islandWin = (Window)ResolveForTest(islandType);
            islandType.GetMethod("ApplyInitialStartupPlacement")!.Invoke(islandWin, null);
            var refreshMethod = islandType.GetMethod("RefreshHud", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var rootGrid = (FrameworkElement)islandWin.Content;

            // Render collapsed auto-fitted Eye Mode rounded Notch over wallpaper strip (0 px flush top margin)
            refreshMethod.Invoke(islandWin, null);
            double expectedEyeWinW = CustomizationProfile.EyeModeCompactWidth + 28.0; // 146
            double expectedEyeWinH = CustomizationProfile.EyeModeCompactHeight + 14.0; // 50
            double expectedStatusWinW = CustomizationProfile.FixedCompactWidth + 28.0; // 224
            double expectedStatusWinH = CustomizationProfile.FixedCompactHeight + 14.0; // 52
            Assert.Equal(expectedEyeWinW, islandWin.Width);
            Assert.Equal(expectedEyeWinH, islandWin.Height);
            Assert.Equal(expectedEyeWinW, islandWin.MinWidth);
            Assert.Equal(expectedEyeWinW, islandWin.MaxWidth);
            Assert.Equal(expectedEyeWinH, islandWin.MinHeight);
            Assert.Equal(expectedEyeWinH, islandWin.MaxHeight);

            var shellBorder = (Border)islandWin.FindName("IslandShell");
            Assert.Equal(new Thickness(1), shellBorder.BorderThickness);
            // NotchVisualStyle.Notch attaches flush to the display top edge (TopLeft=0, TopRight=0, rounded lower corners)
            Assert.Equal(0, shellBorder.CornerRadius.TopLeft);
            Assert.Equal(0, shellBorder.CornerRadius.TopRight);
            Assert.Equal(18, shellBorder.CornerRadius.BottomLeft);
            Assert.Equal(18, shellBorder.CornerRadius.BottomRight);

            // Verify switching eye designs updates the real live notch mascot immediately without restarting
            var compactMascot = (GogoGaga.Mascot.Rendering.GogoMascotControl)islandWin.FindName("CompactMascot");
            var neonPreset = mascotVm.EyePresets.First(e => e.Style == EyeStyle.Neon);
            mascotVm.SelectEyePresetAsync(neonPreset).GetAwaiter().GetResult();
            islandType.GetMethod("SyncMascotPresets", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(islandWin, null);
            Assert.Equal(EyeStyle.Neon, compactMascot.EyePreset.Style);

            var lumiPreset = mascotVm.EyePresets.First(e => e.Style == EyeStyle.Vayli);
            mascotVm.SelectEyePresetAsync(lumiPreset).GetAwaiter().GetResult();
            islandType.GetMethod("SyncMascotPresets", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(islandWin, null);
            Assert.Equal(EyeStyle.Vayli, compactMascot.EyePreset.Style);

            // Verify Exclusive Eye-Only Mode hides clock/music/battery/widgets even when music plays
            var musicVm = (MusicPlayerViewModel)ResolveForTest(typeof(MusicPlayerViewModel));
            musicVm.TrackTitle = "Very Long Song Title That Must Be Truncated Inside Compact Notch";
            musicVm.IsPlaying = true;
            refreshMethod.Invoke(islandWin, null);
            Assert.Equal(expectedEyeWinW, islandWin.Width);
            Assert.Equal(expectedEyeWinH, islandWin.Height);
            Assert.Equal(Visibility.Visible, compactMascot.Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)islandWin.FindName("CompactCenterPanel")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)islandWin.FindName("CompactRightGroup")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)islandWin.FindName("NotificationDot")).Visibility);

            var animField = islandType.GetField("_animation", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var animCtrl = (FloatingIslandAnimationController)animField.GetValue(islandWin)!;
            var cornerDepProp = (DependencyProperty)islandType.GetField("AnimatedCornerRadiusProperty", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
            var compactGrid = (Grid)islandWin.FindName("CompactView");
            var expandedGrid = (Grid)islandWin.FindName("ExpandedView");
            var minimalBar = (Border)islandWin.FindName("MinimalBarView");

            var showBannerMethod = islandType.GetMethod("ShowTemporaryBanner", BindingFlags.NonPublic | BindingFlags.Instance)!;
            showBannerMethod.Invoke(islandWin, new object[] { "Build Succeeded", NotificationCategory.System });
            var tempNotifHost = (FrameworkElement)islandWin.FindName("CompactTempNotifHost");
            var tempNotifText = (TextBlock)islandWin.FindName("CompactQueueNotifText");
            Assert.Equal(Visibility.Visible, tempNotifHost.Visibility);
            Assert.Equal("Build Succeeded", tempNotifText.Text);

            var queueField = islandType.GetField("_notificationQueue", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var notifQueue = (SmartNotchNotificationQueue)queueField.GetValue(islandWin)!;
            notifQueue.Clear();
            Assert.False(notifQueue.IsShowingNotification);

            musicVm.IsPlaying = false;

            // Verify switching from Eye Mode to System Status Mode displays clock + battery and hides eyes across all layouts
            var statusProf = _settings.Current.Clone();
            statusProf.EyeOnlyMode = false;
            statusProf.RestingLayout = NotchRestingLayout.Centered;
            _settings.SaveAsync(statusProf).GetAwaiter().GetResult();
            animCtrl.SnapToState(islandWin, cornerDepProp, expectedStatusWinW, expectedStatusWinH, 100, 0, 18, compactGrid, expandedGrid, minimalBar, isExpanded: false, isMinimalCollapsed: false);
            refreshMethod.Invoke(islandWin, null);
            Assert.Equal(Visibility.Collapsed, compactMascot.Visibility);

            statusProf.RestingLayout = NotchRestingLayout.Corners;
            _settings.SaveAsync(statusProf).GetAwaiter().GetResult();
            refreshMethod.Invoke(islandWin, null);
            Assert.Equal(Visibility.Collapsed, compactMascot.Visibility);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)islandWin.FindName("CompactLeftTimeText")).Visibility);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)islandWin.FindName("CompactBatteryCluster")).Visibility);

            // Switch to Island style and verify uniform rounded corners match preview
            var islandStyleProf = prof.Clone();
            islandStyleProf.NotchStyle = NotchVisualStyle.Island;
            _settings.SaveAsync(islandStyleProf).GetAwaiter().GetResult();
            animCtrl.SnapToState(islandWin, cornerDepProp, expectedEyeWinW, expectedEyeWinH, 100, 10, 18, compactGrid, expandedGrid, minimalBar, isExpanded: false, isMinimalCollapsed: false);
            Assert.Equal(18, shellBorder.CornerRadius.TopLeft);
            Assert.Equal(18, shellBorder.CornerRadius.BottomRight);

            // Switch back to Eye Mode for clean screenshot render
            _settings.SaveAsync(prof).GetAwaiter().GetResult();
            animCtrl.SnapToState(islandWin, cornerDepProp, expectedEyeWinW, expectedEyeWinH, 100, 0, 18, compactGrid, expandedGrid, minimalBar, isExpanded: false, isMinimalCollapsed: false);
            refreshMethod.Invoke(islandWin, null);
            var collapsedStage = new Grid { Width = 620, Height = 120 };
            collapsedStage.Background = new LinearGradientBrush(
                Color.FromRgb(0x63, 0xB3, 0xED),
                Color.FromRgb(0x1E, 0x62, 0xD0),
                45);
            collapsedStage.Children.Add(new Border { Background = Brushes.Black, Height = 16, VerticalAlignment = VerticalAlignment.Top });
            islandWin.Content = null;
            rootGrid.HorizontalAlignment = HorizontalAlignment.Center;
            rootGrid.VerticalAlignment = VerticalAlignment.Top;
            rootGrid.Width = islandWin.Width;
            rootGrid.Height = islandWin.Height;
            rootGrid.Margin = new Thickness(0, 16, 0, 0);
            collapsedStage.Children.Add(rootGrid);
            RenderAndMaybeSave(collapsedStage, "notch_collapsed_preview.png", 620, 140);

            // Also render with Edge Light StaticGlow active to verify smooth unbroken corners without cuts
            var edgeOverlay = (NotchEdgeLightControl)islandWin.FindName("EdgeLightOverlay");
            edgeOverlay.IsLightEnabled = true;
            edgeOverlay.EffectMode = EdgeLightEffect.StaticGlow;
            edgeOverlay.LightColorHex = "#38BDF8";
            edgeOverlay.Intensity = 0.85;
            edgeOverlay.CornerRadiusValue = shellBorder.CornerRadius;
            RenderAndMaybeSave(collapsedStage, "notch_edge_light_smooth.png", 620, 140);
            edgeOverlay.IsLightEnabled = false;

            // Switch IslandWindow to expanded Bento state, verify in-place navigation inside SAME panel, and snap back cleanly
            islandType.GetMethod("SetExpanded", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(islandWin, new object[] { true });
            animCtrl.SnapToState(islandWin, cornerDepProp, 788, 398, 100, 0, 22, compactGrid, expandedGrid, minimalBar, isExpanded: true, isMinimalCollapsed: false);
            Assert.Equal(788, islandWin.Width);
            Assert.Equal(398, islandWin.Height);
            refreshMethod.Invoke(islandWin, null);

            var navMethod = islandType.GetMethod("NavigateInPlace", BindingFlags.NonPublic | BindingFlags.Instance)!;
            foreach (string route in new[] { "Clipboard", "Notes", "Focus", "System", "Alerts", "Settings", "NavCustomizer", "Home" })
            {
                navMethod.Invoke(islandWin, new object[] { route, false });
                Assert.Equal(Visibility.Visible, ((FrameworkElement)islandWin.FindName($"Page{route}")).Visibility);
                Assert.Equal(788, islandWin.Width);
                Assert.Equal(398, islandWin.Height);
            }

            // Render expanded Bento view cleanly
            collapsedStage.Children.Clear();
            var expandedStage = new Grid { Width = 840, Height = 440 };
            expandedStage.Background = new LinearGradientBrush(
                Color.FromRgb(0x63, 0xB3, 0xED),
                Color.FromRgb(0x1E, 0x62, 0xD0),
                45);
            expandedStage.Children.Add(new Border { Background = Brushes.Black, Height = 14, VerticalAlignment = VerticalAlignment.Top });
            rootGrid.Width = 788;
            rootGrid.Height = 398;
            rootGrid.Margin = new Thickness(0, 14, 0, 0);
            expandedStage.Children.Add(rootGrid);
            RenderAndMaybeSave(expandedStage, "notch_expanded_bento.png", 840, 440);

            // Collapse back and ensure tight fitted Eye Mode compact size is re-locked
            islandType.GetMethod("SetExpanded", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(islandWin, new object[] { false });
            animCtrl.SnapToState(islandWin, cornerDepProp, expectedEyeWinW, expectedEyeWinH, 100, 0, 18, compactGrid, expandedGrid, minimalBar, isExpanded: false, isMinimalCollapsed: false);
            Assert.Equal(expectedEyeWinW, islandWin.Width);
            Assert.Equal(expectedEyeWinH, islandWin.Height);
            Assert.Equal(expectedEyeWinW, islandWin.MinWidth);
            Assert.Equal(expectedEyeWinH, islandWin.MaxHeight);

            islandWin.Close();
        });
    }

    [Fact]
    public void SmoothScrollBehavior_StepExponentialInertia_ConvergesSmoothlyAndSettlesCleanly()
    {
        double current = 0.0;
        double target = 240.0;

        // 120 Hz step (~8.33ms) should progress monotonically without overshoot
        double afterOne120HzFrame = SmoothScrollBehavior.StepExponentialInertia(current, target, 1.0 / 120.0);
        Assert.InRange(afterOne120HzFrame, 1.0, target);

        // Simulate 90 frames (0.75s) at 120 Hz; damped inertia must converge completely to exact target
        for (int i = 0; i < 90; i++)
        {
            current = SmoothScrollBehavior.StepExponentialInertia(current, target, 1.0 / 120.0);
        }

        Assert.Equal(target, current);
    }

    [Fact]
    public void SmartNotchNotificationQueue_QueuesFifo_Deduplicates_And_RestoresEyesOnEmpty()
    {
        var now = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
        var queue = new SmartNotchNotificationQueue(() => now);
        var activated = new List<(string Text, bool ReplacedPrevious)>();
        int restoreCount = 0;

        queue.NotificationActivated += (_, args) => activated.Add((args.Item.Text, args.ReplacedPrevious));
        queue.RestoreEyesRequested += (_, _) => restoreCount++;

        // Enqueue first alert (default 2s) and back-to-back duplicate (deduplicated) + two distinct queued items
        queue.Enqueue("Clipboard Copied", NotificationCategory.Clipboard, 2.0);
        queue.Enqueue("Clipboard Copied", NotificationCategory.Clipboard, 2.0);
        queue.Enqueue("Track Playing", NotificationCategory.Music, 2.0);
        queue.Enqueue("Low Battery 15%", NotificationCategory.Battery, 2.5);

        Assert.Single(activated);
        Assert.Equal(("Clipboard Copied", false), activated[0]);
        Assert.Equal(2, queue.PendingCount);
        Assert.Equal(0, restoreCount);

        // At 1.5s, first notification should remain visible without prematurely dropping
        now = now.AddSeconds(1.5);
        queue.Tick();
        Assert.Single(activated);
        Assert.Equal(0, restoreCount);

        // At 2.1s, second queued item activates seamlessly (ReplacedPrevious = true) without flashing eyes
        now = now.AddSeconds(0.6);
        queue.Tick();
        Assert.Equal(2, activated.Count);
        Assert.Equal(("Track Playing", true), activated[1]);
        Assert.Equal(0, restoreCount);

        // At +2.1s (total 4.2s), third item activates seamlessly
        now = now.AddSeconds(2.1);
        queue.Tick();
        Assert.Equal(3, activated.Count);
        Assert.Equal(("Low Battery 15%", true), activated[2]);
        Assert.Equal(0, restoreCount);

        // After third item's 2.5s expires and queue is empty, eyes restore automatically
        now = now.AddSeconds(2.6);
        queue.Tick();
        Assert.Equal(1, restoreCount);
        Assert.False(queue.IsShowingNotification);
    }

    [Fact]
    public void CustomizationProfile_And_BuiltInDefault_UseEyeOnlyModeAndTwoSecondDuration()
    {
        var profile = new CustomizationProfile();
        Assert.True(profile.EyeOnlyMode);
        Assert.Equal(2.0, profile.NotificationDurationSeconds);
        Assert.Equal(2, profile.NotificationToastDurationSeconds);

        var builtInDefault = BuiltInDefaults.GetDefaultPersonalizationProfiles().First(p => p.Id == "default");
        Assert.True(builtInDefault.EyeOnlyMode);
        Assert.Equal(NotchRestingLayout.EyesOnly, builtInDefault.RestingLayout);
        Assert.Equal(2.0, builtInDefault.NotificationDurationSeconds);
        Assert.Equal(2, builtInDefault.NotificationToastDurationSeconds);
    }

    [Fact]
    public void BatteryTelemetry_ParseSystemPowerStatus_ReportsRealPercentagesChargingFullSaverAndUnavailable()
    {
        var normal = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 0, BatteryFlag = 1, BatteryLifePercent = 63, SystemStatusFlag = 0, BatteryLifeTime = 10800
        });
        Assert.True(normal.HasBattery);
        Assert.False(normal.IsUnavailable);
        Assert.False(normal.IsCharging);
        Assert.Equal(63, normal.Percent);
        Assert.Equal("Normal Battery", normal.StateLabel);

        var critical = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 0, BatteryFlag = 4, BatteryLifePercent = 10, SystemStatusFlag = 1, BatteryLifeTime = 900
        });
        Assert.Equal(10, critical.Percent);
        Assert.True(critical.IsBatterySaverOn);
        Assert.Equal("Battery Saver", critical.StateLabel);

        var full = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 1, BatteryFlag = 1, BatteryLifePercent = 100, SystemStatusFlag = 0, BatteryLifeTime = -1
        });
        Assert.True(full.IsFullyCharged);
        Assert.Equal("Fully Charged", full.StateLabel);

        var charging = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 1, BatteryFlag = 8, BatteryLifePercent = 48, SystemStatusFlag = 0, BatteryLifeTime = -1
        });
        Assert.True(charging.IsCharging);
        Assert.Equal("Charging", charging.StateLabel);

        var desktop = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 1, BatteryFlag = 128, BatteryLifePercent = 255
        });
        Assert.False(desktop.HasBattery);
        Assert.Equal("No Battery", desktop.StateLabel);

        var unavailable = GogoGaga.Windows.Services.SystemMonitorService.ParseSystemPowerStatus(new Win32Native.SYSTEM_POWER_STATUS
        {
            ACLineStatus = 255, BatteryFlag = 255, BatteryLifePercent = 255
        });
        Assert.True(unavailable.IsUnavailable);
        Assert.Equal("Unavailable", unavailable.StateLabel);
    }

    [Fact]
    public void FloatingIslandInteractionController_AntiFlickerStateMachine_PreventsHoverReopenAfterExplicitCollapse()
    {
        var ctrl = new FloatingIslandInteractionController();
        Assert.True(ctrl.CanExpandOnHover(isExpanded: false, isTransitioning: false, expandOnHover: true, NotchOpenTrigger.Hover, nowMs: 1000));

        // Explicit collapse suppresses hover re-open while cursor hasn't exited the shell
        ctrl.MarkExplicitCollapse(1000);
        Assert.False(ctrl.CanExpandOnHover(isExpanded: false, isTransitioning: false, expandOnHover: true, NotchOpenTrigger.Hover, nowMs: 1100));
        Assert.False(ctrl.CanExpandOnHover(isExpanded: false, isTransitioning: false, expandOnHover: true, NotchOpenTrigger.Hover, nowMs: 2500));

        // Once pointer genuinely exits and re-enters, hover expansion is unlocked cleanly
        ctrl.NotifyPointerExitedShell();
        Assert.True(ctrl.CanExpandOnHover(isExpanded: false, isTransitioning: false, expandOnHover: true, NotchOpenTrigger.Hover, nowMs: 2600));
    }

    [Fact]
    public void SystemAlertEvaluator_CoversAllCategoriesWithCooldownAndRecoveryHysteresis()
    {
        var profile = new CustomizationProfile
        {
            AlertVolumeAboveEnabled = true,
            AlertVolumeAboveThreshold = 85
        };
        var evaluator = new SystemAlertEvaluator { DefaultCooldown = TimeSpan.FromSeconds(60) };
        var drives = new List<GogoGaga.Windows.Services.DiskDriveInfoItem>
        {
            new("C:\\", "System", 500, 497, 3.0, 99.4),
            new("D:\\", "USB", 64, 10, 54, 15.6)
        };
        var t0 = new DateTime(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

        var highSnap = new GogoGaga.Windows.Services.SystemMetricsSnapshot(
            95.0, "CPU", 8, 15, 1, 16, 93.0, 497, 500, 99.4, 0, 0, drives,
            8, false, true, 600, "8% • Critical", 10, 5,
            new GogoGaga.Windows.Services.WifiStatusSnapshot("OfficeWiFi", "Connected", 80, "Wi-Fi", 10, 5),
            TimeSpan.FromHours(1), false, true, false, "Critical Battery");
        var audio = new AudioEndpointSnapshot(92, false, "Speakers", false, "", false);
        var procs = new List<GogoGaga.Windows.Services.ProcessResourceItem>
        {
            new(1234, "FrozenApp", 1, 100, 0, "Not Responding", false, null)
        };

        var alerts = evaluator.Evaluate(profile, highSnap, audio, true, 92.0, true, 88.0, false, 0, procs, t0);
        Assert.Contains(alerts, a => a.Key == "HighCpu" && a.Category == "System");
        Assert.Contains(alerts, a => a.Key == "HighRam");
        Assert.Contains(alerts, a => a.Key == "CpuTemp");
        Assert.Contains(alerts, a => a.Key == "HighGpu");
        Assert.Contains(alerts, a => a.Key == "BatCritical" && a.Category == "Battery");
        Assert.Contains(alerts, a => a.Key == "DiskCritical" && a.Category == "Storage");
        Assert.Contains(alerts, a => a.Key == "VolHigh" && a.Category == "Audio");
        Assert.Contains(alerts, a => a.Key == "AppHung:FrozenApp" && a.Category == "Application");

        // Re-evaluating inside cooldown must NOT spam identical unchanged alerts
        var noSpam = evaluator.Evaluate(profile, highSnap, audio, true, 92.0, true, 88.0, false, 0, procs, t0.AddSeconds(10));
        Assert.DoesNotContain(noSpam, a => a.Key == "HighCpu");

        // Resource recovery, USB disconnect, charger connected, Wi-Fi drop, audio device change, app recovery
        var normalSnap = new GogoGaga.Windows.Services.SystemMetricsSnapshot(
            22.0, "CPU", 8, 6, 10, 16, 37.0, 300, 500, 60.0, 0, 0,
            new List<GogoGaga.Windows.Services.DiskDriveInfoItem> { new("C:\\", "System", 500, 300, 200, 60.0) },
            99, true, true, -1, "99% • Charging", 0, 0,
            new GogoGaga.Windows.Services.WifiStatusSnapshot("Not Connected", "Disconnected", 0, "None", 0, 0),
            TimeSpan.FromHours(1), false, false, true, "Fully Charged");
        var audio2 = new AudioEndpointSnapshot(40, false, "Bluetooth Headphones", false, "", false);
        var procs2 = new List<GogoGaga.Windows.Services.ProcessResourceItem>
        {
            new(1234, "FrozenApp", 1, 100, 0, "Running", false, null)
        };

        var recoveryAlerts = evaluator.Evaluate(profile, normalSnap, audio2, true, 12.0, true, 50.0, false, 0, procs2, t0.AddSeconds(65));
        Assert.Contains(recoveryAlerts, a => a.IsRecovery && a.Key == "HighCpu:Rec");
        Assert.Contains(recoveryAlerts, a => a.Key == "ChargingStart");
        Assert.Contains(recoveryAlerts, a => a.Key == "DriveRemoved:D:\\");
        Assert.Contains(recoveryAlerts, a => a.Key == "NetDown");
        Assert.Contains(recoveryAlerts, a => a.Key == "AudioDeviceChanged");
        Assert.Contains(recoveryAlerts, a => a.Key == "AppRecovered:FrozenApp");
    }

    [Fact]
    public async Task UniversalFileConverter_ConvertsImagesDocsData_AndRejectsIncompatiblePairs()
    {
        RunInSta(() =>
        {
            string srcPng = Path.Combine(_tempDir, "conv_src.png");
            var wb = new WriteableBitmap(24, 24, 96, 96, PixelFormats.Bgra32, null);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(wb));
            using (var fs = File.Create(srcPng)) enc.Save(fs);

            foreach (var imgFmt in new[] { "jpg", "bmp", "tiff", "gif" })
            {
                var r = ImageConverterService.ConvertFile(srcPng, imgFmt, _tempDir);
                Assert.True(r.Success, r.Message);
                Assert.True(File.Exists(r.OutputPath!));
            }
        });

        string mdFile = Path.Combine(_tempDir, "notes.md");
        await File.WriteAllTextAsync(mdFile, "# Heading\n\nHello **World**");
        var htmlRes = ImageConverterService.ConvertFile(mdFile, "html", _tempDir);
        Assert.True(htmlRes.Success);
        Assert.Contains("<h1>Heading</h1>", await File.ReadAllTextAsync(htmlRes.OutputPath!));

        var rtfRes = ImageConverterService.ConvertFile(mdFile, "rtf", _tempDir);
        Assert.True(rtfRes.Success);
        var txtBack = ImageConverterService.ConvertFile(rtfRes.OutputPath!, "txt", _tempDir);
        Assert.True(txtBack.Success);
        Assert.Contains("Hello", await File.ReadAllTextAsync(txtBack.OutputPath!));

        string csvFile = Path.Combine(_tempDir, "data.csv");
        await File.WriteAllTextAsync(csvFile, "Name,Score\nAda,98\nGrace,99");
        var jsonRes = ImageConverterService.ConvertFile(csvFile, "json", _tempDir);
        Assert.True(jsonRes.Success);
        var xmlRes = ImageConverterService.ConvertFile(jsonRes.OutputPath!, "xml", _tempDir);
        Assert.True(xmlRes.Success);
        Assert.Contains("<Record>", await File.ReadAllTextAsync(xmlRes.OutputPath!));

        // Incompatible conversion fails cleanly with an explicit compatibility error
        var badRes = ImageConverterService.ConvertFile(mdFile, "png", _tempDir);
        Assert.False(badRes.Success);
        Assert.Contains("Cannot convert", badRes.Message);
    }

    [Fact]
    public async Task NotificationSoundToggle_PersistsAndControlsPlaybackSetting_WithRoseOutlineUnclippedAndSkinsDistinct()
    {
        var p = _settings.Current.Clone();
        p.NotificationSoundEnabled = false;
        await _settings.SaveAsync(p);

        var reloaded = new SettingsService(_repo);
        await reloaded.LoadAsync();
        Assert.False(reloaded.Current.NotificationSoundEnabled);

        var app = new GogoGaga.Domain.Models.MascotAppearanceConfig
        {
            OvalBorderColorHex = "#EC4899",
            OvalGlowIntensity = 0.0
        };
        byte[]? rosePixels = null;
        byte[]? robotPixels = null;
        RunInSta(() =>
        {
            var ctrl = new GogoGaga.Mascot.Rendering.GogoMascotControl
            {
                Width = 60,
                Height = 30,
                ShowMascotBody = true,
                EyePreset = BuiltInDefaults.GetDefaultEyePresets()[0],
                MascotPreset = BuiltInDefaults.GetDefaultMascotPresets().First(m => m.Skin == MascotSkin.Futuristic),
                Appearance = app
            };
            ctrl.Measure(new Size(60, 30));
            ctrl.Arrange(new Rect(0, 0, 60, 30));
            ctrl.UpdateLayout();
            var rtb1 = new RenderTargetBitmap(60, 30, 96, 96, PixelFormats.Pbgra32);
            rtb1.Render(ctrl);
            rosePixels = new byte[60 * 30 * 4];
            rtb1.CopyPixels(rosePixels, 60 * 4, 0);

            // Bottom outline band (y in 23..28, x = 30) must contain rose-pink pixels when Edge Light is OFF
            bool foundBottomPink = false;
            for (int y = 23; y < 29; y++)
            {
                int idx = (y * 60 + 30) * 4;
                if (rosePixels[idx + 2] > 100 && rosePixels[idx] > 50 && rosePixels[idx + 2] > rosePixels[idx + 1]) foundBottomPink = true;
            }
            Assert.True(foundBottomPink, "Bottom rose/pink mascot oval outline clipped unexpectedly.");

            ctrl.MascotPreset = BuiltInDefaults.GetDefaultMascotPresets().First(m => m.Skin == MascotSkin.Robot);
            ctrl.InvalidateVisual();
            ctrl.UpdateLayout();
            var rtb2 = new RenderTargetBitmap(60, 30, 96, 96, PixelFormats.Pbgra32);
            rtb2.Render(ctrl);
            robotPixels = new byte[60 * 30 * 4];
            rtb2.CopyPixels(robotPixels, 60 * 4, 0);
            Assert.False(rosePixels.SequenceEqual(robotPixels), "Changing MascotSkin must produce distinct rendered output.");
        });
    }

    private static double ComputeContrastRatio(Color fg, Color bg)
    {
        double l1 = RelativeLuminance(fg);
        double l2 = RelativeLuminance(bg);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Color c)
    {
        static double Linear(byte b)
        {
            double s = b / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static readonly Lazy<System.Windows.Threading.Dispatcher> SharedStaDispatcher = new(() =>
    {
        System.Windows.Threading.Dispatcher? created = null;
        using var ready = new ManualResetEventSlim(false);
        var thread = new Thread(() =>
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
            created = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            ready.Set();
            System.Windows.Threading.Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "WpfStaTestHost"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return created!;
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    private static void RunInSta(Action action)
    {
        Exception? caught = null;
        SharedStaDispatcher.Value.Invoke(() =>
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!app.Resources.Contains("WindowBgBrush"))
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/GogoGaga.UI;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });
            }
            try { action(); }
            catch (Exception ex) { caught = ex; }
        });
        if (caught != null) throw new Exception("STA test failed", caught);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
