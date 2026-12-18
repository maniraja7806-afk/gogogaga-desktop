using System.Text.RegularExpressions;

namespace GogoGaga.Core.Security;

public static partial class SensitiveContentFilter
{
    private static readonly string[] SensitiveMarkers =
    [
        "-----BEGIN PRIVATE KEY-----",
        "-----BEGIN RSA PRIVATE KEY-----",
        "-----BEGIN OPENSSH PRIVATE KEY-----",
        "ghp_",
        "github_pat_",
        "sk-live-",
        "sk_live_",
        "AIzaSy",
        "AKIA"
    ];

    public static bool IsLikelySensitive(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        foreach (var marker in SensitiveMarkers)
        {
            if (text.Contains(marker, StringComparison.Ordinal))
                return true;
        }

        if (PasswordKeyValueRegex().IsMatch(text))
            return true;

        return false;
    }

    public static string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "file_" + Guid.NewGuid().ToString("N")[..8];

        var nameOnly = Path.GetFileName(fileName.Replace('\\', '/'));
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            nameOnly = nameOnly.Replace(invalid, '_');
        }

        nameOnly = nameOnly.Trim('.', ' ');
        return string.IsNullOrEmpty(nameOnly) ? "file_" + Guid.NewGuid().ToString("N")[..8] : nameOnly;
    }

    public static bool IsPathInsideDirectory(string candidatePath, string rootDirectory)
    {
        var fullRoot = Path.GetFullPath(rootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var fullCandidate = Path.GetFullPath(candidatePath);
        return fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"(?i)(password|passwd|secret|api[_-]?key|token)\s*[:=]\s*\S{6,}", RegexOptions.Compiled)]
    private static partial Regex PasswordKeyValueRegex();
}
