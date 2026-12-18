using System.ComponentModel;
using System.Windows;
using GogoGaga.App.Views;
using GogoGaga.Core.Interfaces;
using GogoGaga.Mascot.Engine;
using GogoGaga.Modules.ViewModels;
using GogoGaga.Windows.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GogoGaga.App;

public partial class DashboardWindow : Window
{
    private readonly IServiceProvider _sp;
    private readonly Dictionary<string, System.Windows.Controls.UserControl> _views = new();

    public DashboardWindow(IServiceProvider sp)
    {
        InitializeComponent();
        _sp = sp;
        SelectSection("Overview");
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Hide to keep the floating island & background services alive
        e.Cancel = true;
        Hide();
    }

    public void SelectSection(string name)
    {
        if (!_views.TryGetValue(name, out var view))
        {
            view = name switch
            {
                "Overview" => new OverviewView(_sp.GetRequiredService<INotificationService>(), _sp.GetRequiredService<IStorageRepository>()),
                "Mascot Studio" => new MascotStudioView(_sp.GetRequiredService<MascotStudioViewModel>(), _sp.GetRequiredService<MascotEngineController>()),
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
                "Settings" => new CustomizationStudioView(_sp.GetRequiredService<CustomizationStudioViewModel>()),
                _ => new OverviewView(_sp.GetRequiredService<INotificationService>(), _sp.GetRequiredService<IStorageRepository>())
            };
            _views[name] = view;
        }

        MainContentHost.Content = view;
    }

    private void OnNavClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string tag)
            SelectSection(tag);
    }
}
