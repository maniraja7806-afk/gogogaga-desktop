using System.Diagnostics;
using System.IO;
using GogoGaga.Domain.Models;
using Microsoft.Win32;

namespace GogoGaga.Windows.Services;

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
