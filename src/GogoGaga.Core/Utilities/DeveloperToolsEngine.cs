using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;

namespace GogoGaga.Core.Utilities;

public static partial class DeveloperToolsEngine
{
    public static (bool IsValid, string Output, string? Error) FormatJson(string input, bool indented = true)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (false, string.Empty, "Input JSON is empty.");
        try
        {
            using var doc = JsonDocument.Parse(input);
            var formatted = JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions
            {
                WriteIndented = indented
            });
            return (true, formatted, null);
        }
        catch (JsonException ex)
        {
            return (false, input, $"Line {ex.LineNumber}, Pos {ex.BytePositionInLine}: {ex.Message}");
        }
    }

    public static string EncodeBase64(string text)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? string.Empty));

    public static (bool Success, string Output, string? Error) DecodeBase64(string base64)
    {
        try
        {
            var bytes = Convert.FromBase64String((base64 ?? string.Empty).Trim());
            return (true, Encoding.UTF8.GetString(bytes), null);
        }
        catch (FormatException ex)
        {
            return (false, string.Empty, ex.Message);
        }
    }

    public static string UrlEncode(string text) => Uri.EscapeDataString(text ?? string.Empty);

    public static string UrlDecode(string text) => Uri.UnescapeDataString(text ?? string.Empty);

    public static string GenerateUuid(bool uppercase = false, bool hyphens = true)
    {
        var format = hyphens ? "D" : "N";
        var id = Guid.NewGuid().ToString(format);
        return uppercase ? id.ToUpperInvariant() : id;
    }

    public static string GeneratePassword(int length = 20, bool upper = true, bool lower = true, bool digits = true, bool symbols = true)
    {
        length = Math.Clamp(length, 6, 128);
        var pool = new StringBuilder();
        if (lower) pool.Append("abcdefghijklmnopqrstuvwxyz");
        if (upper) pool.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        if (digits) pool.Append("0123456789");
        if (symbols) pool.Append("!@#$%^&*()-_=+[]{};:,.?");
        if (pool.Length == 0) pool.Append("abcdefghijklmnopqrstuvwxyz0123456789");

        var chars = pool.ToString();
        var result = new char[length];
        for (int i = 0; i < length; i++)
        {
            result[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(result);
    }

    public static string ComputeTextHash(string input, string algorithm)
    {
        var bytes = Encoding.UTF8.GetBytes(input ?? string.Empty);
        byte[] hash = algorithm.ToUpperInvariant() switch
        {
            "MD5" => MD5.HashData(bytes),
            "SHA1" => SHA1.HashData(bytes),
            "SHA512" => SHA512.HashData(bytes),
            _ => SHA256.HashData(bytes)
        };
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static async Task<string> ComputeFileHashAsync(string filePath, string algorithm, CancellationToken ct = default)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        byte[] hash = algorithm.ToUpperInvariant() switch
        {
            "MD5" => await MD5.HashDataAsync(stream, ct),
            "SHA1" => await SHA1.HashDataAsync(stream, ct),
            "SHA512" => await SHA512.HashDataAsync(stream, ct),
            _ => await SHA256.HashDataAsync(stream, ct)
        };
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ConvertCase(string input, string targetCase)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return targetCase switch
        {
            "UPPER" => input.ToUpperInvariant(),
            "lower" => input.ToLowerInvariant(),
            "Title Case" => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(input.ToLowerInvariant()),
            "camelCase" => ToCamelOrPascal(input, pascal: false),
            "PascalCase" => ToCamelOrPascal(input, pascal: true),
            "snake_case" => string.Join('_', SplitWords(input)).ToLowerInvariant(),
            "kebab-case" => string.Join('-', SplitWords(input)).ToLowerInvariant(),
            _ => input
        };
    }

    public static (int Characters, int CharactersNoSpaces, int Words, int Lines) CountTextStats(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return (0, 0, 0, 0);

        int chars = text.Length;
        int noSpaces = text.Count(c => !char.IsWhiteSpace(c));
        int words = WordRegex().Matches(text).Count;
        int lines = text.Split('\n').Length;
        return (chars, noSpaces, words, lines);
    }

    public static string CleanText(string text, bool normalizeWhitespace = true, bool stripHtml = false, bool straightenQuotes = true, bool removeEmptyLines = false)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var result = text;

        if (stripHtml)
        {
            result = HtmlTagRegex().Replace(result, " ");
            result = HttpUtility.HtmlDecode(result);
        }

        if (straightenQuotes)
        {
            result = result
                .Replace('\u2018', '\'')
                .Replace('\u2019', '\'')
                .Replace('\u201C', '"')
                .Replace('\u201D', '"')
                .Replace('\u2013', '-')
                .Replace('\u2014', '-');
        }

        if (normalizeWhitespace)
        {
            result = result.Replace("\r\n", "\n");
            result = MultiSpaceRegex().Replace(result, " ");
            result = string.Join("\n", result.Split('\n').Select(l => l.Trim()));
        }

        if (removeEmptyLines)
        {
            result = string.Join(Environment.NewLine,
                result.Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)));
        }

        return result.Trim();
    }

    public static string FormatBytes(long bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    private static string ToCamelOrPascal(string input, bool pascal)
    {
        var words = SplitWords(input);
        if (words.Count == 0) return string.Empty;
        var sb = new StringBuilder();
        for (int i = 0; i < words.Count; i++)
        {
            var w = words[i].ToLowerInvariant();
            if (i == 0 && !pascal)
                sb.Append(w);
            else
                sb.Append(char.ToUpperInvariant(w[0])).Append(w[1..]);
        }
        return sb.ToString();
    }

    private static List<string> SplitWords(string input)
    {
        var spaced = CamelBoundaryRegex().Replace(input, "$1 $2");
        return WordRegex().Matches(spaced).Select(m => m.Value).ToList();
    }

    [GeneratedRegex(@"[A-Za-z0-9]+", RegexOptions.Compiled)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"([a-z0-9])([A-Z])", RegexOptions.Compiled)]
    private static partial Regex CamelBoundaryRegex();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"[ \t]{2,}", RegexOptions.Compiled)]
    private static partial Regex MultiSpaceRegex();
}
