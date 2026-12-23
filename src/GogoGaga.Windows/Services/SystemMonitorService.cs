using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using GogoGaga.Windows.Interop;
using Microsoft.Win32;

namespace GogoGaga.Windows.Services;

public sealed record DiskDriveInfoItem(
    string Name,
    string VolumeLabel,
    double TotalGb,
    double UsedGb,
    double FreeGb,
    double UsedPercent)
{
    public string DisplayTitle => string.IsNullOrWhiteSpace(VolumeLabel) ? Name : $"{Name} ({VolumeLabel})";
}

public sealed record WifiStatusSnapshot(
    string Ssid,
    string ConnectionStatus,
    int SignalPercent,
    string AdapterName,
    double DownloadKbps,
    double UploadKbps);

public sealed record ProcessResourceItem(
    int Pid,
    string Name,
    double CpuPercent,
    double MemoryMb,
    double DiskKbps,
    string Status,
    bool IsBrowser,
    string? ExecutablePath);

public sealed record SystemMetricsSnapshot(
    double CpuPercent,
    string CpuModelName,
    int LogicalProcessors,
    double RamUsedGb,
    double RamAvailableGb,
    double RamTotalGb,
    double RamPercent,
    double DiskUsedGb,
    double DiskTotalGb,
    double DiskPercent,
    double DiskReadKbps,
    double DiskWriteKbps,
    IReadOnlyList<DiskDriveInfoItem> Drives,
    int BatteryPercent,
    bool IsCharging,
    bool HasBattery,
    int BatteryRemainingSeconds,
    string BatteryStatusText,
    double NetworkDownKbps,
    double NetworkUpKbps,
    WifiStatusSnapshot Wifi,
    TimeSpan Uptime,
    bool IsBatteryUnavailable = false,
    bool IsBatterySaverOn = false,
    bool IsFullyCharged = false,
    string BatteryStateLabel = "Normal");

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

    private ulong _prevDiskReadBytes;
    private ulong _prevDiskWriteBytes;
    private DateTime _prevDiskTime = DateTime.UtcNow;
    private bool _diskIoInitialized;

    private readonly Dictionary<int, (TimeSpan CpuTime, ulong IoBytes, DateTime SampledAt)> _prevProcTimes = new();
    private readonly string _cpuModelName;

    private static readonly HashSet<string> KnownBrowsers = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc"
    };

    public SystemMonitorService()
    {
        _cpuModelName = ReadCpuModelName();
    }

    public SystemMetricsSnapshot CaptureSnapshot()
    {
        double cpu = SampleCpuPercent();
        var (ramUsed, ramAvail, ramTotal, ramPct) = SampleMemory();
        var drives = SampleAllDrives();
        var sysDrive = drives.FirstOrDefault();
        var (diskReadKbps, diskWriteKbps) = SampleDiskIoKbps();
        var (batPct, charging, hasBat, batRemSecs, batText, batUnavail, batSaver, batFull, batLabel) = SampleBattery();
        var (downKbps, upKbps, adapterName, netConnected) = SampleNetwork();
        var wifi = SampleWifiStatus(adapterName, netConnected, downKbps, upKbps);
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);

        return new SystemMetricsSnapshot(
            cpu,
            _cpuModelName,
            Environment.ProcessorCount,
            ramUsed,
            ramAvail,
            ramTotal,
            ramPct,
            sysDrive?.UsedGb ?? 0,
            sysDrive?.TotalGb ?? 0,
            sysDrive?.UsedPercent ?? 0,
            diskReadKbps,
            diskWriteKbps,
            drives,
            batPct,
            charging,
            hasBat,
            batRemSecs,
            batText,
            downKbps,
            upKbps,
            wifi,
            uptime,
            batUnavail,
            batSaver,
            batFull,
            batLabel);
    }

    public IReadOnlyList<ProcessResourceItem> SampleTopProcesses(string sortBy = "CPU", int maxCount = 60)
    {
        var now = DateTime.UtcNow;
        var results = new List<ProcessResourceItem>();
        var currentPids = new HashSet<int>();
        int cores = Math.Max(1, Environment.ProcessorCount);

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                int pid = proc.Id;
                if (pid <= 4) continue;
                currentPids.Add(pid);

                double memMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1);
                TimeSpan totalCpu = proc.TotalProcessorTime;
                ulong totalIo = 0;
                if (GetProcessIoCounters(proc.Handle, out var io))
                    totalIo = io.ReadTransferCount + io.WriteTransferCount;

                double cpuPct = 0;
                double diskKbps = 0;

                if (_prevProcTimes.TryGetValue(pid, out var prev))
                {
                    double elapsedMs = (now - prev.SampledAt).TotalMilliseconds;
                    if (elapsedMs > 100)
                    {
                        double cpuMs = (totalCpu - prev.CpuTime).TotalMilliseconds;
                        cpuPct = Math.Clamp(cpuMs / (elapsedMs * cores) * 100.0, 0, 100);
                        if (totalIo >= prev.IoBytes)
                            diskKbps = (totalIo - prev.IoBytes) / 1024.0 / (elapsedMs / 1000.0);
                    }
                }
                _prevProcTimes[pid] = (totalCpu, totalIo, now);

                string? exePath = null;
                try { exePath = proc.MainModule?.FileName; } catch { }

                string status = proc.Responding ? "Running" : "Not Responding";
                bool isBrowser = KnownBrowsers.Contains(proc.ProcessName);

                results.Add(new ProcessResourceItem(
                    pid, proc.ProcessName, Math.Round(cpuPct, 1), memMb,
                    Math.Round(diskKbps, 1), status, isBrowser, exePath));
            }
            catch
            {
                // Protected / exited process
            }
            finally
            {
                proc.Dispose();
            }
        }

        // Prune exited PIDs
        foreach (var stalePid in _prevProcTimes.Keys.Where(k => !currentPids.Contains(k)).ToList())
            _prevProcTimes.Remove(stalePid);

        var ordered = sortBy.ToUpperInvariant() switch
        {
            "MEMORY" => results.OrderByDescending(p => p.MemoryMb).ThenByDescending(p => p.CpuPercent),
            "DISK" => results.OrderByDescending(p => p.DiskKbps).ThenByDescending(p => p.CpuPercent),
            _ => results.OrderByDescending(p => p.CpuPercent).ThenByDescending(p => p.MemoryMb)
        };

        return ordered.Take(maxCount).ToList();
    }

    public static bool IsProtectedSystemProcess(string name, int pid)
    {
        if (pid <= 4 || pid == Environment.ProcessId) return true;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "services",
            "lsass", "svchost", "winlogon", "fontdrvhost", "dwm", "explorer"
        };
        return set.Contains(name);
    }

    public static (bool Success, string Message) TryTerminateProcess(int pid, string name)
    {
        if (IsProtectedSystemProcess(name, pid))
            return (false, $"'{name}' is a protected Windows or host process and cannot be ended here.");

        try
        {
            using var proc = Process.GetProcessById(pid);
            proc.Kill(entireProcessTree: false);
            return (true, $"Ended process {name} (PID {pid}).");
        }
        catch (Exception ex)
        {
            return (false, $"Unable to end {name}: {ex.Message}");
        }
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

    private static string ReadCpuModelName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var val = key?.GetValue("ProcessorNameString")?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(val)) return val;
        }
        catch { }
        return $"x64 Processor ({Environment.ProcessorCount} threads)";
    }

    private static (double UsedGb, double AvailGb, double TotalGb, double Percent) SampleMemory()
    {
        var mem = new Win32Native.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Win32Native.MEMORYSTATUSEX>() };
        if (!Win32Native.GlobalMemoryStatusEx(ref mem))
            return (0, 0, 0, 0);

        double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
        double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
        double usedGb = Math.Max(0, totalGb - availGb);
        return (Math.Round(usedGb, 2), Math.Round(availGb, 2), Math.Round(totalGb, 2), mem.dwMemoryLoad);
    }

    private static IReadOnlyList<DiskDriveInfoItem> SampleAllDrives()
    {
        var list = new List<DiskDriveInfoItem>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.TotalSize <= 0) continue;
                double totalGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0);
                double freeGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                double usedGb = Math.Max(0, totalGb - freeGb);
                double pct = Math.Round(usedGb / totalGb * 100.0, 1);
                list.Add(new DiskDriveInfoItem(d.Name, d.VolumeLabel, Math.Round(totalGb, 1), Math.Round(usedGb, 1), Math.Round(freeGb, 1), pct));
            }
            catch { }
        }
        return list;
    }

    private (double ReadKbps, double WriteKbps) SampleDiskIoKbps()
    {
        ulong totalRead = 0;
        ulong totalWrite = 0;

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (GetProcessIoCounters(proc.Handle, out var io))
                {
                    totalRead += io.ReadTransferCount;
                    totalWrite += io.WriteTransferCount;
                }
            }
            catch { }
            finally { proc.Dispose(); }
        }

        var now = DateTime.UtcNow;
        if (!_diskIoInitialized)
        {
            _prevDiskReadBytes = totalRead;
            _prevDiskWriteBytes = totalWrite;
            _prevDiskTime = now;
            _diskIoInitialized = true;
            return (0, 0);
        }

        double secs = Math.Max(0.2, (now - _prevDiskTime).TotalSeconds);
        double readDelta = totalRead >= _prevDiskReadBytes ? (totalRead - _prevDiskReadBytes) : 0;
        double writeDelta = totalWrite >= _prevDiskWriteBytes ? (totalWrite - _prevDiskWriteBytes) : 0;

        _prevDiskReadBytes = totalRead;
        _prevDiskWriteBytes = totalWrite;
        _prevDiskTime = now;

        return (Math.Round(readDelta / 1024.0 / secs, 1), Math.Round(writeDelta / 1024.0 / secs, 1));
    }

    public static (int Percent, bool IsCharging, bool HasBattery, int RemainingSecs, string StatusText, bool IsUnavailable, bool IsBatterySaverOn, bool IsFullyCharged, string StateLabel) SampleBattery()
    {
        try
        {
            if (!Win32Native.GetSystemPowerStatus(out var status))
            {
                return (0, false, false, -1, "Battery telemetry unavailable", true, false, false, "Unavailable");
            }

            return ParseSystemPowerStatus(status);
        }
        catch
        {
            return (0, false, false, -1, "Battery telemetry unavailable", true, false, false, "Unavailable");
        }
    }

    public static (int Percent, bool IsCharging, bool HasBattery, int RemainingSecs, string StatusText, bool IsUnavailable, bool IsBatterySaverOn, bool IsFullyCharged, string StateLabel) ParseSystemPowerStatus(Win32Native.SYSTEM_POWER_STATUS status)
    {
        bool noBattery = status.BatteryFlag != 255 && (status.BatteryFlag & 128) != 0;
        if (noBattery)
        {
            return (0, false, false, -1, "No battery detected (AC Desktop)", false, status.SystemStatusFlag == 1, false, "No Battery");
        }

        bool isUnavailable = status.BatteryLifePercent == 255 || status.BatteryFlag == 255;
        if (isUnavailable)
        {
            return (0, status.ACLineStatus == 1, false, -1, "Battery telemetry unavailable", true, status.SystemStatusFlag == 1, false, "Unavailable");
        }

        int pct = Math.Clamp((int)status.BatteryLifePercent, 0, 100);
        bool acOnline = status.ACLineStatus == 1;
        bool flagCharging = (status.BatteryFlag & 8) != 0;
        bool isCharging = flagCharging || (acOnline && pct < 100);
        bool isFullyCharged = acOnline && pct >= 99 && !flagCharging;
        bool isSaver = status.SystemStatusFlag == 1;
        int rem = status.BatteryLifeTime > 0 ? status.BatteryLifeTime : -1;

        string stateLabel = isFullyCharged ? "Fully Charged"
            : flagCharging ? "Charging"
            : acOnline ? "Plugged In"
            : isSaver ? "Battery Saver"
            : pct <= 10 ? "Critical Battery"
            : pct <= 25 ? "Low Battery"
            : "Normal Battery";

        string remText = rem > 0
            ? $" • {TimeSpan.FromSeconds(rem):h\\h\\ mm\\m} left"
            : string.Empty;

        string summary = isFullyCharged
            ? $"{pct}% • Fully Charged (AC)"
            : isCharging
                ? $"{pct}% • Charging (AC Connected)"
                : $"{pct}% • {stateLabel}{remText}";

        return (pct, isCharging, true, rem, summary, false, isSaver, isFullyCharged, stateLabel);
    }

    private (double DownKbps, double UpKbps, string AdapterName, bool Connected) SampleNetwork()
    {
        try
        {
            long recv = 0, sent = 0;
            string activeAdapter = "None";
            bool connected = false;

            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    continue;

                connected = true;
                if (activeAdapter == "None" || ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    activeAdapter = ni.Description;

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
                return (0, 0, activeAdapter, connected);
            }

            double secs = Math.Max(0.2, (now - _prevNetTime).TotalSeconds);
            double downKbps = Math.Max(0, (recv - _prevBytesRecv) / 1024.0 / secs);
            double upKbps = Math.Max(0, (sent - _prevBytesSent) / 1024.0 / secs);
            _prevBytesRecv = recv;
            _prevBytesSent = sent;
            _prevNetTime = now;
            return (Math.Round(downKbps, 1), Math.Round(upKbps, 1), activeAdapter, connected);
        }
        catch
        {
            return (0, 0, "Unavailable", false);
        }
    }

    private static WifiStatusSnapshot SampleWifiStatus(string activeAdapter, bool anyNetUp, double downKbps, double upKbps)
    {
        IntPtr clientHandle = IntPtr.Zero;
        IntPtr listPtr = IntPtr.Zero;
        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out clientHandle) == 0 &&
                WlanEnumInterfaces(clientHandle, IntPtr.Zero, out listPtr) == 0 &&
                listPtr != IntPtr.Zero)
            {
                int count = Marshal.ReadInt32(listPtr);
                IntPtr itemPtr = IntPtr.Add(listPtr, 8);
                int structSize = Marshal.SizeOf<WLAN_INTERFACE_INFO>();

                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(IntPtr.Add(itemPtr, i * structSize));
                    if (info.isState == 1) // wlan_interface_state_connected
                    {
                        if (WlanQueryInterface(clientHandle, ref info.InterfaceGuid, 7, IntPtr.Zero, out _, out var connPtr, IntPtr.Zero) == 0 &&
                            connPtr != IntPtr.Zero)
                        {
                            try
                            {
                                var conn = Marshal.PtrToStructure<WLAN_CONNECTION_ATTRIBUTES>(connPtr);
                                var ssidLen = (int)Math.Min(32, conn.wlanAssociationAttributes.dot11Ssid.uSSIDLength);
                                var ssid = Encoding.UTF8.GetString(conn.wlanAssociationAttributes.dot11Ssid.ucSSID, 0, ssidLen);
                                int signal = (int)Math.Clamp(conn.wlanAssociationAttributes.wlanSignalQuality, 0, 100);
                                return new WifiStatusSnapshot(
                                    string.IsNullOrWhiteSpace(ssid) ? "Connected Wi-Fi" : ssid,
                                    "Connected",
                                    signal,
                                    info.strInterfaceDescription,
                                    downKbps,
                                    upKbps);
                            }
                            finally
                            {
                                WlanFreeMemory(connPtr);
                            }
                        }
                    }
                }
            }
        }
        catch { }
        finally
        {
            if (listPtr != IntPtr.Zero) WlanFreeMemory(listPtr);
            if (clientHandle != IntPtr.Zero) WlanCloseHandle(clientHandle, IntPtr.Zero);
        }

        string status = anyNetUp ? "Connected (Ethernet/Other)" : "Disconnected";
        return new WifiStatusSnapshot(anyNetUp ? "Wired / Virtual" : "Not Connected", status, anyNetUp ? 100 : 0, activeAdapter, downKbps, upKbps);
    }

    public static (bool HasGpu, double GpuPercent, bool HasCpuTemp, double CpuTempCelsius, bool HasGpuTemp, double GpuTempCelsius) SampleOptionalGpuAndThermal()
    {
        bool hasGpu = false;
        double gpuPct = 0;
        try
        {
            if (PerformanceCounterCategory.Exists("GPU Engine"))
            {
                var cat = new PerformanceCounterCategory("GPU Engine");
                string[] instances = cat.GetInstanceNames();
                double total = 0;
                int matched = 0;
                foreach (var inst in instances)
                {
                    if (!inst.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase) &&
                        !inst.Contains("engtype_Compute", StringComparison.OrdinalIgnoreCase))
                        continue;
                    try
                    {
                        using var pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true);
                        total += pc.NextValue();
                        matched++;
                        hasGpu = true;
                        if (matched >= 16) break;
                    }
                    catch { }
                }
                gpuPct = Math.Clamp(Math.Round(total, 1), 0, 100);
            }
        }
        catch { }

        bool hasCpuTemp = false;
        double cpuTempC = 0;
        bool hasGpuTemp = false;
        double gpuTempC = 0;
        try
        {
            if (PerformanceCounterCategory.Exists("Thermal Zone Information"))
            {
                var cat = new PerformanceCounterCategory("Thermal Zone Information");
                foreach (var inst in cat.GetInstanceNames())
                {
                    try
                    {
                        using var pc = new PerformanceCounter("Thermal Zone Information", "Temperature", inst, true);
                        float raw = pc.NextValue();
                        if (raw > 200.0f && raw < 450.0f)
                        {
                            double c = Math.Round(raw - 273.15, 1);
                            if (inst.Contains("GPU", StringComparison.OrdinalIgnoreCase) || inst.Contains("VGA", StringComparison.OrdinalIgnoreCase))
                            {
                                if (!hasGpuTemp)
                                {
                                    gpuTempC = c;
                                    hasGpuTemp = true;
                                }
                            }
                            else if (!hasCpuTemp)
                            {
                                cpuTempC = c;
                                hasCpuTemp = true;
                            }
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }

        return (hasGpu, gpuPct, hasCpuTemp, cpuTempC, hasGpuTemp, gpuTempC);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, int opCode, IntPtr pReserved, out uint pdwDataSize, out IntPtr ppData, IntPtr pWlanOpcodeValueType);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strInterfaceDescription;
        public int isState;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DOT11_SSID
    {
        public uint uSSIDLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] ucSSID;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_ASSOCIATION_ATTRIBUTES
    {
        public DOT11_SSID dot11Ssid;
        public int dot11BssType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        public byte[] dot11Bssid;
        public int dot11PhyType;
        public uint uDot11PhyIndex;
        public uint wlanSignalQuality;
        public uint ulRxRate;
        public uint ulTxRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WLAN_CONNECTION_ATTRIBUTES
    {
        public int isState;
        public int wlanConnectionMode;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string strProfileName;
        public WLAN_ASSOCIATION_ATTRIBUTES wlanAssociationAttributes;
    }
}
