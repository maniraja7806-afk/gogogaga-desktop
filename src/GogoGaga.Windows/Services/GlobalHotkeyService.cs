using System.Windows.Input;
using System.Windows.Interop;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Windows.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int IslandHotkeyId = 0x4747; // "GG"
    private const int PaletteHotkeyId = 0x4748; // "CP"
    private HwndSource? _source;
    private bool _registered;
    private bool _paletteRegistered;

    public event EventHandler? HotkeyPressed;
    public event EventHandler? PaletteHotkeyPressed;

    public bool Register(string shortcutText)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            return false;

        EnsureMessageWindow();
        Unregister();

        if (!TryParseHotkey(shortcutText, out uint modifiers, out uint vk))
            return false;

        _registered = Win32Native.RegisterHotKey(_source!.Handle, IslandHotkeyId, modifiers, vk);
        return _registered;
    }

    public bool RegisterPalette(string shortcutText)
    {
        EnsureMessageWindow();
        if (_paletteRegistered && _source != null)
        {
            Win32Native.UnregisterHotKey(_source.Handle, PaletteHotkeyId);
            _paletteRegistered = false;
        }

        if (!TryParseHotkey(shortcutText, out uint modifiers, out uint vk))
            return false;

        _paletteRegistered = Win32Native.RegisterHotKey(_source!.Handle, PaletteHotkeyId, modifiers, vk);
        return _paletteRegistered;
    }

    public void Unregister()
    {
        if (_registered && _source != null)
        {
            Win32Native.UnregisterHotKey(_source.Handle, IslandHotkeyId);
            _registered = false;
        }
        if (_paletteRegistered && _source != null)
        {
            Win32Native.UnregisterHotKey(_source.Handle, PaletteHotkeyId);
            _paletteRegistered = false;
        }
    }

    private void EnsureMessageWindow()
    {
        if (_source != null) return;
        var parameters = new HwndSourceParameters("GogoGagaHotkeyHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Native.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == IslandHotkeyId)
            {
                HotkeyPressed?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
            else if (id == PaletteHotkeyId)
            {
                PaletteHotkeyPressed?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public static bool TryParseHotkey(string text, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Key? mainKey = null;

        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= 0x0002;
                    break;
                case "ALT":
                    modifiers |= 0x0001;
                    break;
                case "SHIFT":
                    modifiers |= 0x0004;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= 0x0008;
                    break;
                default:
                    if (Enum.TryParse<Key>(part, ignoreCase: true, out var k))
                        mainKey = k;
                    break;
            }
        }

        if (mainKey == null) return false;
        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(mainKey.Value);
        return virtualKey != 0;
    }

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WndProc);
        _source?.Dispose();
        _source = null;
    }
}
