using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using GogoGaga.Modules.ViewModels;

namespace GogoGaga.App;

public partial class GameModeOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private readonly GameModeViewModel _vm;

    public GameModeOverlayWindow(GameModeViewModel vm)
    {
        InitializeComponent();
        _vm = vm;

        _vm.Telemetry.MetricsUpdated += (_, _) => Dispatcher.InvokeAsync(UpdateMetricsText);
        _vm.OverlayToggleRequested += (_, enabled) => Dispatcher.InvokeAsync(() =>
        {
            if (enabled)
            {
                UpdateMetricsText();
                if (!IsVisible) Show();
                ApplyClickThrough(_vm.IsClickThroughEnabled);
            }
            else if (IsVisible)
            {
                Hide();
            }
        });
        _vm.ClickThroughChanged += (_, ct) => Dispatcher.InvokeAsync(() => ApplyClickThrough(ct));
        SourceInitialized += (_, _) => ApplyClickThrough(_vm.IsClickThroughEnabled);
    }

    public void ApplyClickThrough(bool clickThrough)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        int ext = GetWindowLong(hwnd, GWL_EXSTYLE);
        if (clickThrough)
            SetWindowLong(hwnd, GWL_EXSTYLE, ext | WS_EX_TRANSPARENT);
        else
            SetWindowLong(hwnd, GWL_EXSTYLE, ext & ~WS_EX_TRANSPARENT);
    }

    private void UpdateMetricsText()
    {
        var t = _vm.Telemetry;
        var parts = new List<string>
        {
            $"CPU {t.CpuPercent:0}%",
            $"RAM {t.RamPercent:0}%"
        };
        if (t.HasGpu) parts.Add($"GPU {t.GpuPercent:0}%");
        if (t.HasTemperature) parts.Add($"{t.TemperatureCelsius:0}°C");
        parts.Add($"NET ↓{t.NetworkDownKbps:0}K");
        HudMetricsText.Text = string.Join("  •  ", parts);
    }
}
