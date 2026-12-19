using System.Diagnostics;
using System.IO;

namespace GogoGaga.Windows.Services;

public sealed record CodingToolDetectionItem(
    string ToolName,
    bool IsInstalled,
    bool IsCurrentlyRunning,
    string MeasurementKind,
    string Details);

public static class AiCodingMonitorService
{
    public static IReadOnlyList<CodingToolDetectionItem> ProbeLocalTools()
    {
        var list = new List<CodingToolDetectionItem>();
        var procs = Process.GetProcesses();
        var runningNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in procs)
        {
            try { runningNames.Add(p.ProcessName); } catch { }
            finally { p.Dispose(); }
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        // 1. Visual Studio Code
        string vscodeUser = Path.Combine(appData, "Code");
        bool vscodeInstalled = Directory.Exists(vscodeUser);
        bool vscodeRunning = runningNames.Contains("Code");
        list.Add(new CodingToolDetectionItem(
            "Visual Studio Code",
            vscodeInstalled,
            vscodeRunning,
            "Locally Measured",
            vscodeRunning ? "Process active (Code.exe)" : vscodeInstalled ? "Installed locally" : "Not detected"));

        // 2. Visual Studio
        string vsLocal = Path.Combine(localApp, "Microsoft", "VisualStudio");
        bool vsInstalled = Directory.Exists(vsLocal);
        bool vsRunning = runningNames.Contains("devenv");
        list.Add(new CodingToolDetectionItem(
            "Visual Studio",
            vsInstalled,
            vsRunning,
            "Locally Measured",
            vsRunning ? "Process active (devenv.exe)" : vsInstalled ? "Installed locally" : "Not detected"));

        // 3. GitHub Copilot (VS Code local extension presence check — does not read source code or secrets)
        string vscodeExts = Path.Combine(userProf, ".vscode", "extensions");
        bool copilotInstalled = false;
        if (Directory.Exists(vscodeExts))
        {
            try
            {
                copilotInstalled = Directory.EnumerateDirectories(vscodeExts, "github.copilot*").Any();
            }
            catch { }
        }
        list.Add(new CodingToolDetectionItem(
            "GitHub Copilot",
            copilotInstalled,
            copilotInstalled && vscodeRunning,
            "Official API Not Configured",
            copilotInstalled ? "VS Code extension detected; configure billing/metrics API for quota." : "Extension not found in ~/.vscode/extensions"));

        // 4. Claude Code CLI
        string claudeDir = Path.Combine(userProf, ".claude");
        bool claudeInstalled = Directory.Exists(claudeDir);
        bool claudeRunning = runningNames.Contains("claude");
        list.Add(new CodingToolDetectionItem(
            "Claude Code",
            claudeInstalled,
            claudeRunning,
            "Locally Measured",
            claudeRunning ? "CLI active (claude)" : claudeInstalled ? "Local ~/.claude config detected" : "Not detected"));

        // 5. Codex CLI
        string codexDir = Path.Combine(userProf, ".codex");
        bool codexInstalled = Directory.Exists(codexDir);
        bool codexRunning = runningNames.Contains("codex");
        list.Add(new CodingToolDetectionItem(
            "OpenAI Codex CLI",
            codexInstalled,
            codexRunning,
            "Locally Measured",
            codexRunning ? "CLI active (codex)" : codexInstalled ? "Local ~/.codex config detected" : "Not detected"));

        return list;
    }
}
