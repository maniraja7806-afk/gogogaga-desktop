using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using GogoGaga.Domain.Models;
using GogoGaga.Windows.Interop;
using Microsoft.Win32;

namespace GogoGaga.Windows.Services;

public sealed record SystemMetricsSnapshot(
    double CpuPercent,
    double RamUsedGb,
    double RamTotalGb,
    double RamPercent,
    double DiskUsedGb,
    double DiskTotalGb,
    double DiskPercent,
    int BatteryPercent,
    bool IsCharging,
    bool HasBattery,
    double NetworkDownKbps,
    double NetworkUpKbps,
    TimeSpan Uptime);

public sealed class SystemMonitorService
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _cpuInitialized;

    private long _prevBytesRecv;
    private long _prevBytesSent;
    private DateTime _prevNetTime = DateTime.UtcNow;
    private bool _netInitialized;

    public SystemMetricsSnapshot CaptureSnapshot()
    {
        double cpu = SampleCpuPercent();
        var (ramUsed, ramTotal, ramPct) = SampleMemory();
        var (diskUsed, diskTotal, diskPct) = SampleSystemDrive();
        var (batPct, charging, hasBat) = SampleBattery();
        var (downKbps, upKbps) = SampleNetwork();
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);

        return new SystemMetricsSnapshot(
            cpu, ramUsed, ramTotal, ramPct,
            diskUsed, diskTotal, diskPct,
            batPct, charging, hasBat,
            downKbps, upKbps, uptime);
    }

    private double SampleCpuPercent()
    {
        if (!Win32Native.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            return 0;

        ulong idle = idleFt.ToUInt64();
        ulong kernel = kernelFt.ToUInt64();
        ulong user = userFt.ToUInt64();

        if (!_cpuInitialized)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _cpuInitialized = true;
            return 0;
        }

        ulong idleDelta = idle - _prevIdle;
        ulong kernelDelta = kernel - _prevKernel;
        ulong userDelta = user - _prevUser;

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        ulong total = kernelDelta + userDelta;
        if (total == 0) return 0;
        double busy = total - idleDelta;
        return Math.Clamp(busy / total * 100.0, 0, 100);
    }

    private static (double UsedGb, double TotalGb, double Percent) SampleMemory()
    {
        var mem = new Win32Native.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Win32Native.MEMORYSTATUSEX>() };
        if (!Win32Native.GlobalMemoryStatusEx(ref mem))
            return (0, 0, 0);

        double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
        double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
        double usedGb = Math.Max(0, totalGb - availGb);
        return (Math.Round(usedGb, 2), Math.Round(totalGb, 2), mem.dwMemoryLoad);
    }

    private static (double UsedGb, double TotalGb, double Percent) SampleSystemDrive()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (!drive.IsReady || drive.TotalSize <= 0) return (0, 0, 0);

            double totalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
            double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
            double usedGb = Math.Max(0, totalGb - freeGb);
            return (Math.Round(usedGb, 1), Math.Round(totalGb, 1), Math.Round(usedGb / totalGb * 100.0, 1));
        }
        catch
        {
            return (0, 0, 0);
        }
    }

    private static (int Percent, bool IsCharging, bool HasBattery) SampleBattery()
    {
        try
        {
            var status = System.Windows.Forms.SystemInformation.PowerStatus;
            bool hasBat = (status.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0;
            int pct = (int)Math.Clamp(Math.Round(status.BatteryLifePercent * 100), 0, 100);
            bool charging = status.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            return (pct, charging, hasBat);
        }
        catch
        {
            return (100, true, false);
        }
    }

    private (double DownKbps, double UpKbps) SampleNetwork()
    {
        try
        {
            long recv = 0, sent = 0;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                var stats = ni.GetIPv4Statistics();
                recv += stats.BytesReceived;
                sent += stats.BytesSent;
            }

            var now = DateTime.UtcNow;
            if (!_netInitialized)
            {
                _prevBytesRecv = recv;
                _prevBytesSent = sent;
                _prevNetTime = now;
                _netInitialized = true;
                return (0, 0);
            }

            double secs = Math.Max(0.2, (now - _prevNetTime).TotalSeconds);
            double downKbps = Math.Max(0, (recv - _prevBytesRecv) / 1024.0 / secs);
            double upKbps = Math.Max(0, (sent - _prevBytesSent) / 1024.0 / secs);
            _prevBytesRecv = recv;
            _prevBytesSent = sent;
            _prevNetTime = now;
            return (Math.Round(downKbps, 1), Math.Round(upKbps, 1));
        }
        catch
        {
            return (0, 0);
        }
    }
}

public static class WindowsControlService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "GogoGaga";

    public static bool OpenWindowsSettings(string page)
    {
        var uri = page.ToLowerInvariant() switch
        {
            "wifi" => "ms-settings:network-wifi",
            "bluetooth" => "ms-settings:bluetooth",
            "display" => "ms-settings:display",
            "sound" => "ms-settings:sound",
            "battery" => "ms-settings:batterysaver",
            "storage" => "ms-settings:storagesense",
            "personalization" => "ms-settings:personalization",
            "apps" => "ms-settings:appsfeatures",
            _ => "ms-settings:"
        };

        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return false;

            if (enabled)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return false;
                key.SetValue(AppValueName, $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(AppValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static IReadOnlyList<AppShortcutItem> ScanInstalledStartMenuApps()
    {
        var results = new Dictionary<string, AppShortcutItem>(StringComparer.OrdinalIgnoreCase);
        var folders = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs)
        };

        foreach (var root in folders)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (var lnk in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    var name = Path.GetFileNameWithoutExtension(lnk);
                    if (name.Contains("Uninstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Readme", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Help", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!results.ContainsKey(name))
                    {
                        results[name] = new AppShortcutItem
                        {
                            Id = "scan-" + Math.Abs(lnk.GetHashCode()),
                            Name = name,
                            ExecutablePath = lnk,
                            Category = "Installed",
                            IsFavorite = false
                        };
                    }
                }
            }
            catch
            {
                // Ignore restricted subfolders
            }
        }

        return results.Values.OrderBy(a => a.Name).ToList();
    }

    public static bool LaunchItem(string target, string arguments = "", string workingDir = "")
    {
        try
        {
            var psi = new ProcessStartInfo(target)
            {
                Arguments = arguments,
                UseShellExecute = true
            };
            if (!string.IsNullOrWhiteSpace(workingDir) && Directory.Exists(workingDir))
                psi.WorkingDirectory = workingDir;
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
