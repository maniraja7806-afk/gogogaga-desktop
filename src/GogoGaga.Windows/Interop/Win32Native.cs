using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GogoGaga.Windows.Interop;

public sealed record MonitorDescriptor(int Index, string DeviceName, Rect BoundsDip, Rect WorkAreaDip, double DpiScale, bool IsPrimary)
{
    public string DisplayLabel =>
        $"{Index}: {DeviceName.Replace(@"\\.\DISPLAY", "Display ")} ({(int)Math.Round(BoundsDip.Width * DpiScale)}x{(int)Math.Round(BoundsDip.Height * DpiScale)} @ {DpiScale:0.##}x){(IsPrimary ? " [Primary]" : "")}";
}
public sealed record OpenWindowDescriptor(IntPtr Handle, string Title, string ProcessName);

public static class Win32Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    public const int WM_GETMINMAXINFO = 0x0024;
    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern uint GetPixel(IntPtr hdc, int nXPos, int nYPos);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;        // 0 = Offline, 1 = Online, 255 = Unknown
        public byte BatteryFlag;         // 1=High, 2=Low, 4=Critical, 8=Charging, 128=NoSystemBattery, 255=Unknown
        public byte BatteryLifePercent;  // 0..100, 255 = Unknown
        public byte SystemStatusFlag;    // 0 = Off, 1 = Battery Saver On
        public int BatteryLifeTime;      // seconds or -1
        public int BatteryFullLifeTime;  // seconds or -1
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    public const uint SHGFI_ICON = 0x000000100;
    public const uint SHGFI_LARGEICON = 0x000000000;
    public const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    public const int WM_CLIPBOARDUPDATE = 0x031D;
    public const int WM_HOTKEY = 0x0312;
}

public static class DesktopWindowHelper
{
    public static int GetUserIdleSeconds()
    {
        try
        {
            var lii = new Win32Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Win32Native.LASTINPUTINFO>() };
            if (!Win32Native.GetLastInputInfo(ref lii)) return 0;
            uint elapsedMs = unchecked((uint)Environment.TickCount - lii.dwTime);
            return (int)(elapsedMs / 1000u);
        }
        catch
        {
            return 0;
        }
    }

    public static System.Windows.Point GetCursorScreenPosition()
    {
        Win32Native.GetCursorPos(out var pt);
        return new System.Windows.Point(pt.X, pt.Y);
    }

    public static System.Windows.Media.Color GetPixelColorAt(int screenX, int screenY)
    {
        IntPtr hdc = Win32Native.GetDC(IntPtr.Zero);
        try
        {
            uint pixel = Win32Native.GetPixel(hdc, screenX, screenY);
            byte r = (byte)(pixel & 0x000000FF);
            byte g = (byte)((pixel & 0x0000FF00) >> 8);
            byte b = (byte)((pixel & 0x00FF0000) >> 16);
            return System.Windows.Media.Color.FromRgb(r, g, b);
        }
        finally
        {
            Win32Native.ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    public static IReadOnlyList<MonitorDescriptor> GetMonitors()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var list = new List<MonitorDescriptor>(screens.Length);
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            double scale = 1.0;
            try
            {
                var pt = new Win32Native.POINT
                {
                    X = s.Bounds.Left + s.Bounds.Width / 2,
                    Y = s.Bounds.Top + s.Bounds.Height / 2
                };
                var hMon = Win32Native.MonitorFromPoint(pt, 2);
                if (hMon != IntPtr.Zero && Win32Native.GetDpiForMonitor(hMon, 0, out var dpiX, out _) == 0 && dpiX > 0)
                {
                    scale = dpiX / 96.0;
                }
            }
            catch
            {
                scale = 1.0;
            }

            var boundsDip = new Rect(s.Bounds.Left / scale, s.Bounds.Top / scale, s.Bounds.Width / scale, s.Bounds.Height / scale);
            var workDip = new Rect(s.WorkingArea.Left / scale, s.WorkingArea.Top / scale, s.WorkingArea.Width / scale, s.WorkingArea.Height / scale);
            list.Add(new MonitorDescriptor(i, s.DeviceName, boundsDip, workDip, scale, s.Primary));
        }
        return list;
    }

    public static Rect? GetForegroundWindowBoundsPixels()
    {
        var hwnd = Win32Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        if (!Win32Native.GetWindowRect(hwnd, out var rect)) return null;
        int w = rect.Right - rect.Left;
        int h = rect.Bottom - rect.Top;
        if (w <= 0 || h <= 0) return null;
        return new Rect(rect.Left, rect.Top, w, h);
    }

    public static string? GetForegroundProcessName()
    {
        var hwnd = Win32Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        Win32Native.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return null;
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsForegroundWindowMaximizedOrFullscreen(int monitorIndex = 0, IntPtr? ignoreHandle = null)
    {
        var hwnd = Win32Native.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;
        if (ignoreHandle.HasValue && hwnd == ignoreHandle.Value) return false;
        if (hwnd == Win32Native.GetShellWindow() || hwnd == Win32Native.GetDesktopWindow()) return false;

        if (!Win32Native.GetWindowRect(hwnd, out var r)) return false;
        var screens = System.Windows.Forms.Screen.AllScreens;
        var screen = (monitorIndex >= 0 && monitorIndex < screens.Length)
            ? screens[monitorIndex]
            : System.Windows.Forms.Screen.PrimaryScreen;
        if (screen == null) return false;

        int winW = r.Right - r.Left;
        int winH = r.Bottom - r.Top;
        bool overlapsMonitor = r.Left <= screen.Bounds.Right && r.Right >= screen.Bounds.Left;
        if (!overlapsMonitor) return false;

        if (Win32Native.IsZoomed(hwnd)) return true;
        return winW >= screen.Bounds.Width - 8 && winH >= screen.Bounds.Height - 8;
    }

    public static IReadOnlyList<OpenWindowDescriptor> GetOpenWindows(IntPtr? excludeHandle = null)
    {
        var result = new List<OpenWindowDescriptor>();
        Win32Native.EnumWindows((hWnd, _) =>
        {
            if (excludeHandle.HasValue && hWnd == excludeHandle.Value) return true;
            if (!Win32Native.IsWindowVisible(hWnd)) return true;

            int len = Win32Native.GetWindowTextLength(hWnd);
            if (len <= 0) return true;

            var sb = new StringBuilder(len + 1);
            Win32Native.GetWindowText(hWnd, sb, sb.Capacity);
            var title = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(title) || title == "Program Manager") return true;

            Win32Native.GetWindowThreadProcessId(hWnd, out var pid);
            string procName = "App";
            try
            {
                using var p = System.Diagnostics.Process.GetProcessById((int)pid);
                procName = p.ProcessName;
            }
            catch { }

            result.Add(new OpenWindowDescriptor(hWnd, title, procName));
            return true;
        }, IntPtr.Zero);

        return result;
    }

    public static void ActivateWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        if (Win32Native.IsIconic(hwnd))
            Win32Native.ShowWindow(hwnd, 9); // SW_RESTORE
        Win32Native.SetForegroundWindow(hwnd);
    }

    public static ImageSource? ExtractFileIcon(string filePath)
    {
        try
        {
            var shinfo = new Win32Native.SHFILEINFO();
            uint flags = Win32Native.SHGFI_ICON | Win32Native.SHGFI_LARGEICON;
            if (!File.Exists(filePath) && !Directory.Exists(filePath))
                flags |= Win32Native.SHGFI_USEFILEATTRIBUTES;

            var res = Win32Native.SHGetFileInfo(filePath, 0x80, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
            if (res == IntPtr.Zero || shinfo.hIcon == IntPtr.Zero) return null;

            try
            {
                var img = Imaging.CreateBitmapSourceFromHIcon(
                    shinfo.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                img.Freeze();
                return img;
            }
            finally
            {
                Win32Native.DestroyIcon(shinfo.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Clamps a maximized borderless WPF window strictly to its monitor's working area (excluding taskbar).
    /// </summary>
    public static bool HandleMaximizeMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
        try
        {
            var monitor = Win32Native.MonitorFromWindow(hwnd, Win32Native.MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero) return false;

            var mi = new Win32Native.MONITORINFO { cbSize = Marshal.SizeOf<Win32Native.MONITORINFO>() };
            if (!Win32Native.GetMonitorInfo(monitor, ref mi)) return false;

            var mmi = Marshal.PtrToStructure<Win32Native.MINMAXINFO>(lParam);
            var work = mi.rcWork;
            var mon = mi.rcMonitor;
            mmi.ptMaxPosition.X = Math.Abs(work.Left - mon.Left);
            mmi.ptMaxPosition.Y = Math.Abs(work.Top - mon.Top);
            mmi.ptMaxSize.X = Math.Abs(work.Right - work.Left);
            mmi.ptMaxSize.Y = Math.Abs(work.Bottom - work.Top);
            Marshal.StructureToPtr(mmi, lParam, true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Ensures a window rectangle stays inside a connected monitor's visible working area in DIPs.
    /// </summary>
    public static Rect ClampWindowRectToVisibleWorkArea(Rect desiredDip, IReadOnlyList<MonitorDescriptor>? monitors = null)
    {
        var mons = monitors ?? GetMonitors();
        if (mons.Count == 0) return desiredDip;

        double cx = desiredDip.Left + desiredDip.Width * 0.5;
        double cy = desiredDip.Top + desiredDip.Height * 0.5;
        var target = mons.FirstOrDefault(m => m.WorkAreaDip.Contains(cx, cy))
            ?? mons.FirstOrDefault(m => m.IsPrimary)
            ?? mons[0];

        var work = target.WorkAreaDip;
        double w = Math.Min(desiredDip.Width, work.Width);
        double h = Math.Min(desiredDip.Height, work.Height);
        double left = Math.Clamp(desiredDip.Left, work.Left, Math.Max(work.Left, work.Right - w));
        double top = Math.Clamp(desiredDip.Top, work.Top, Math.Max(work.Top, work.Bottom - h));
        return new Rect(left, top, w, h);
    }
}
