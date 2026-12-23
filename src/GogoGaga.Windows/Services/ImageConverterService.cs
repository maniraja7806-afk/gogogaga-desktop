using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace GogoGaga.Windows.Services;

public sealed record ImageConversionResult(bool Success, string SourcePath, string? OutputPath, string Message);

public static class ImageConverterService
{
    public static readonly IReadOnlyList<string> ImageExtensions = ["png", "jpg", "jpeg", "bmp", "tif", "tiff", "gif", "ico"];
    public static readonly IReadOnlyList<string> DocumentExtensions = ["txt", "md", "markdown", "html", "htm", "rtf", "docx"];
    public static readonly IReadOnlyList<string> DataExtensions = ["json", "csv", "tsv", "xml", "xlsx"];

    public static readonly IReadOnlyList<string> ImageTargets = ["png", "jpg", "bmp", "tiff", "gif"];
    public static readonly IReadOnlyList<string> DocumentTargets = ["txt", "md", "html", "rtf"];
    public static readonly IReadOnlyList<string> DataTargets = ["csv", "json", "xml", "html", "txt"];

    public static readonly IReadOnlyList<string> SupportedTargets =
        ["png", "jpg", "bmp", "tiff", "gif", "txt", "md", "html", "rtf", "csv", "json", "xml"];

    public static IReadOnlyList<string> GetSupportedTargetsForSource(string sourcePathOrExt)
    {
        string ext = Path.GetExtension(sourcePathOrExt).TrimStart('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = sourcePathOrExt.Trim().TrimStart('.').ToLowerInvariant();

        if (ImageExtensions.Contains(ext)) return ImageTargets;
        if (ext == "json") return ["csv", "xml", "txt"];
        if (ext is "csv" or "tsv") return DataTargets;
        if (ext == "xml") return ["json", "csv", "txt"];
        if (ext == "xlsx") return ["csv", "json", "html", "txt"];
        if (DocumentExtensions.Contains(ext)) return DocumentTargets;
        return [];
    }

    public static ImageConversionResult ConvertImageFile(string sourcePath, string targetExtension, string? outputDirectory = null, int jpegQuality = 92)
        => ConvertFile(sourcePath, targetExtension, outputDirectory, jpegQuality);

    public static ImageConversionResult ConvertFile(string sourcePath, string targetExtension, string? outputDirectory = null, int jpegQuality = 92)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return new ImageConversionResult(false, sourcePath, null, "Source file does not exist.");

        string srcExt = Path.GetExtension(sourcePath).TrimStart('.').ToLowerInvariant();
        string rawTarget = targetExtension.Trim().TrimStart('.').ToLowerInvariant();
        string targetExt = rawTarget switch
        {
            "jpeg" => "jpg",
            "tif" => "tiff",
            "htm" => "html",
            "markdown" => "md",
            _ => rawTarget
        };

        var allowed = GetSupportedTargetsForSource(srcExt);
        if (allowed.Count == 0)
            return new ImageConversionResult(false, sourcePath, null, $"Unsupported source format '.{srcExt}'.");
        if (!allowed.Contains(targetExt))
            return new ImageConversionResult(false, sourcePath, null,
                $"Cannot convert .{srcExt} to .{targetExt}. Allowed for .{srcExt}: {string.Join(", ", allowed)}.");

        string destDir = !string.IsNullOrWhiteSpace(outputDirectory) && Directory.Exists(outputDirectory)
            ? outputDirectory
            : Path.GetDirectoryName(sourcePath) ?? Path.GetTempPath();

        string baseName = Path.GetFileNameWithoutExtension(sourcePath);
        string destPath = Path.Combine(destDir, $"{baseName}_converted.{targetExt}");
        int counter = 1;
        while (File.Exists(destPath))
        {
            destPath = Path.Combine(destDir, $"{baseName}_converted_{counter++}.{targetExt}");
        }

        string tempPath = destPath + ".tmp";
        try
        {
            if (ImageExtensions.Contains(srcExt))
            {
                ConvertRasterImage(sourcePath, tempPath, targetExt, jpegQuality);
            }
            else if (DocumentExtensions.Contains(srcExt))
            {
                ConvertDocumentFile(sourcePath, srcExt, tempPath, targetExt);
            }
            else if (DataExtensions.Contains(srcExt))
            {
                ConvertStructuredDataFile(sourcePath, srcExt, tempPath, targetExt);
            }

            File.Move(tempPath, destPath, overwrite: false);
            return new ImageConversionResult(true, sourcePath, destPath, $"Converted {Path.GetFileName(sourcePath)} → {Path.GetFileName(destPath)}");
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            return new ImageConversionResult(false, sourcePath, null, $"Conversion failed: {ex.Message}");
        }
    }

    private static void ConvertRasterImage(string sourcePath, string tempPath, string targetExt, int jpegQuality)
    {
        byte[] sourceBytes = File.ReadAllBytes(sourcePath);
        using var srcStream = new MemoryStream(sourceBytes);
        var decoder = BitmapDecoder.Create(srcStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0)
            throw new InvalidDataException("No image frame found in file.");

        BitmapEncoder encoder = targetExt switch
        {
            "jpg" => new JpegBitmapEncoder { QualityLevel = Math.Clamp(jpegQuality, 10, 100) },
            "bmp" => new BmpBitmapEncoder(),
            "tiff" => new TiffBitmapEncoder { Compression = TiffCompressOption.Zip },
            "gif" => new GifBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        encoder.Frames.Add(BitmapFrame.Create(decoder.Frames[0]));
        using var outFs = File.Create(tempPath);
        encoder.Save(outFs);
    }

    private static void ConvertDocumentFile(string sourcePath, string srcExt, string tempPath, string targetExt)
    {
        string raw = srcExt == "docx" ? string.Empty : File.ReadAllText(sourcePath, Encoding.UTF8);
        string plainText;
        string markdown;
        string title = Path.GetFileNameWithoutExtension(sourcePath);

        switch (srcExt)
        {
            case "docx":
                plainText = ExtractDocxText(sourcePath);
                markdown = plainText;
                break;
            case "html":
            case "htm":
                markdown = HtmlToMarkdown(raw);
                plainText = HtmlToPlainText(raw);
                break;
            case "rtf":
                plainText = RtfToPlainText(raw);
                markdown = plainText;
                break;
            case "md":
            case "markdown":
                markdown = raw;
                plainText = MarkdownToPlainText(raw);
                break;
            default:
                plainText = raw;
                markdown = raw;
                break;
        }

        string output = targetExt switch
        {
            "txt" => plainText,
            "md" => markdown,
            "html" => srcExt is "md" or "markdown"
                ? MarkdownToHtmlDocument(title, markdown)
                : PlainTextToHtmlDocument(title, plainText),
            "rtf" => PlainTextToRtf(plainText),
            _ => throw new NotSupportedException($"Unsupported target .{targetExt}")
        };

        File.WriteAllText(tempPath, output, targetExt == "rtf" ? Encoding.ASCII : new UTF8Encoding(false));
    }

    private static void ConvertStructuredDataFile(string sourcePath, string srcExt, string tempPath, string targetExt)
    {
        List<Dictionary<string, string>> rows = srcExt switch
        {
            "csv" => ParseDelimitedTable(File.ReadAllText(sourcePath, Encoding.UTF8), ','),
            "tsv" => ParseDelimitedTable(File.ReadAllText(sourcePath, Encoding.UTF8), '\t'),
            "json" => ParseJsonTable(File.ReadAllText(sourcePath, Encoding.UTF8)),
            "xml" => ParseXmlTable(File.ReadAllText(sourcePath, Encoding.UTF8)),
            "xlsx" => ParseXlsxTable(sourcePath),
            _ => throw new NotSupportedException($"Unsupported data format .{srcExt}")
        };

        string output = targetExt switch
        {
            "csv" => SerializeToCsv(rows),
            "json" => JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }),
            "xml" => SerializeToXml(rows),
            "html" => SerializeTableToHtml(Path.GetFileNameWithoutExtension(sourcePath), rows),
            "txt" => SerializeTableToText(rows),
            _ => throw new NotSupportedException($"Unsupported target .{targetExt}")
        };

        File.WriteAllText(tempPath, output, new UTF8Encoding(false));
    }

    private static string ExtractDocxText(string docxPath)
    {
        using var zip = ZipFile.OpenRead(docxPath);
        var entry = zip.GetEntry("word/document.xml") ?? throw new InvalidDataException("Invalid DOCX: missing word/document.xml.");
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var sb = new StringBuilder();
        foreach (var p in doc.Descendants(w + "p"))
        {
            var line = string.Concat(p.Descendants(w + "t").Select(t => t.Value));
            sb.AppendLine(line);
        }
        return sb.ToString().TrimEnd();
    }

    private static List<Dictionary<string, string>> ParseXlsxTable(string xlsxPath)
    {
        using var zip = ZipFile.OpenRead(xlsxPath);
        var sharedStrings = new List<string>();
        var ssEntry = zip.GetEntry("xl/sharedStrings.xml");
        if (ssEntry != null)
        {
            using var ssStream = ssEntry.Open();
            var ssDoc = XDocument.Load(ssStream);
            XNamespace ns = ssDoc.Root?.Name.Namespace ?? XNamespace.None;
            foreach (var si in ssDoc.Descendants(ns + "si"))
                sharedStrings.Add(string.Concat(si.Descendants(ns + "t").Select(t => t.Value)));
        }

        var sheetEntry = zip.Entries
            .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault() ?? throw new InvalidDataException("Invalid XLSX: no worksheet XML found.");

        using var sStream = sheetEntry.Open();
        var sDoc = XDocument.Load(sStream);
        XNamespace sNs = sDoc.Root?.Name.Namespace ?? XNamespace.None;

        var rawRows = new List<List<string>>();
        foreach (var rowEl in sDoc.Descendants(sNs + "row"))
        {
            var cells = new List<string>();
            foreach (var cell in rowEl.Elements(sNs + "c"))
            {
                string type = (string?)cell.Attribute("t") ?? string.Empty;
                string val = cell.Element(sNs + "v")?.Value
                    ?? cell.Element(sNs + "is")?.Value
                    ?? string.Empty;
                if (type == "s" && int.TryParse(val, out int idx) && idx >= 0 && idx < sharedStrings.Count)
                    val = sharedStrings[idx];
                cells.Add(val);
            }
            if (cells.Any(c => !string.IsNullOrEmpty(c)))
                rawRows.Add(cells);
        }

        return RowsFromMatrix(rawRows);
    }

    private static List<Dictionary<string, string>> ParseDelimitedTable(string text, char delim)
    {
        var matrix = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else field.Append(c);
            }
            else
            {
                if (c == '"') inQuotes = true;
                else if (c == delim) { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n') { row.Add(field.ToString()); field.Clear(); matrix.Add(row); row = []; }
                else field.Append(c);
            }
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); matrix.Add(row); }
        return RowsFromMatrix(matrix);
    }

    private static List<Dictionary<string, string>> RowsFromMatrix(List<List<string>> matrix)
    {
        var result = new List<Dictionary<string, string>>();
        if (matrix.Count == 0) return result;
        var headers = matrix[0].Select((h, i) => string.IsNullOrWhiteSpace(h) ? $"Column{i + 1}" : h.Trim()).ToList();
        int start = matrix.Count > 1 ? 1 : 0;
        if (start == 0) headers = Enumerable.Range(1, matrix[0].Count).Select(i => $"Column{i}").ToList();
        for (int r = start; r < matrix.Count; r++)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < Math.Max(headers.Count, matrix[r].Count); c++)
            {
                string key = c < headers.Count ? headers[c] : $"Column{c + 1}";
                dict[key] = c < matrix[r].Count ? matrix[r][c] : string.Empty;
            }
            result.Add(dict);
        }
        return result;
    }

    private static List<Dictionary<string, string>> ParseJsonTable(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<Dictionary<string, string>>();
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in doc.RootElement.EnumerateArray())
                list.Add(FlattenJsonElement(item));
        }
        else if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            list.Add(FlattenJsonElement(doc.RootElement));
        }
        return list;
    }

    private static Dictionary<string, string> FlattenJsonElement(JsonElement el)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (el.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in el.EnumerateObject())
                d[prop.Name] = prop.Value.ValueKind == JsonValueKind.String ? (prop.Value.GetString() ?? string.Empty) : prop.Value.ToString();
        }
        else
        {
            d["Value"] = el.ToString();
        }
        return d;
    }

    private static List<Dictionary<string, string>> ParseXmlTable(string xmlText)
    {
        var doc = XDocument.Parse(xmlText);
        var list = new List<Dictionary<string, string>>();
        var root = doc.Root;
        if (root == null) return list;
        var itemElements = root.Elements().ToList();
        if (itemElements.Count == 0)
        {
            list.Add(new Dictionary<string, string> { [root.Name.LocalName] = root.Value });
            return list;
        }
        foreach (var rowEl in itemElements)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var attr in rowEl.Attributes()) d[attr.Name.LocalName] = attr.Value;
            if (rowEl.HasElements)
                foreach (var child in rowEl.Elements()) d[child.Name.LocalName] = child.Value;
            else
                d[rowEl.Name.LocalName] = rowEl.Value;
            list.Add(d);
        }
        return list;
    }

    private static string SerializeToCsv(List<Dictionary<string, string>> rows)
    {
        if (rows.Count == 0) return string.Empty;
        var cols = rows.SelectMany(r => r.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        static string Esc(string v) => (v.Contains(',') || v.Contains('"') || v.Contains('\n')) ? $"\"{v.Replace("\"", "\"\"")}\"" : v;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", cols.Select(Esc)));
        foreach (var r in rows)
            sb.AppendLine(string.Join(",", cols.Select(c => Esc(r.TryGetValue(c, out var v) ? v : string.Empty))));
        return sb.ToString();
    }

    private static string SerializeToXml(List<Dictionary<string, string>> rows)
    {
        var root = new XElement("Records");
        foreach (var r in rows)
        {
            var rowEl = new XElement("Record");
            foreach (var kv in r)
            {
                string safeName = Regex.Replace(kv.Key, @"[^A-Za-z0-9_]", "_");
                if (string.IsNullOrEmpty(safeName) || char.IsDigit(safeName[0])) safeName = "Field_" + safeName;
                rowEl.Add(new XElement(safeName, kv.Value));
            }
            root.Add(rowEl);
        }
        return new XDocument(new XDeclaration("1.0", "utf-8", null), root).ToString();
    }

    private static string SerializeTableToHtml(string title, List<Dictionary<string, string>> rows)
    {
        var cols = rows.SelectMany(r => r.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(title)}</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,sans-serif;background:#0f172a;color:#e2e8f0;padding:24px;}table{border-collapse:collapse;width:100%;}th,td{border:1px solid #334155;padding:8px 12px;text-align:left;}th{background:#1e293b;}</style></head><body>");
        sb.AppendLine($"<h2>{WebUtility.HtmlEncode(title)}</h2><table><thead><tr>");
        foreach (var c in cols) sb.Append($"<th>{WebUtility.HtmlEncode(c)}</th>");
        sb.AppendLine("</tr></thead><tbody>");
        foreach (var r in rows)
        {
            sb.Append("<tr>");
            foreach (var c in cols) sb.Append($"<td>{WebUtility.HtmlEncode(r.TryGetValue(c, out var v) ? v : string.Empty)}</td>");
            sb.AppendLine("</tr>");
        }
        sb.AppendLine("</tbody></table></body></html>");
        return sb.ToString();
    }

    private static string SerializeTableToText(List<Dictionary<string, string>> rows)
    {
        if (rows.Count == 0) return string.Empty;
        var cols = rows.SelectMany(r => r.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(" | ", cols));
        sb.AppendLine(new string('-', Math.Max(12, cols.Count * 14)));
        foreach (var r in rows)
            sb.AppendLine(string.Join(" | ", cols.Select(c => r.TryGetValue(c, out var v) ? v : string.Empty)));
        return sb.ToString();
    }

    private static string HtmlToMarkdown(string html)
    {
        string s = Regex.Replace(html, @"<(script|style)[^>]*>[\s\S]*?</\1>", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<h1[^>]*>(.*?)</h1>", "# $1\n\n", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<h2[^>]*>(.*?)</h2>", "## $1\n\n", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<h3[^>]*>(.*?)</h3>", "### $1\n\n", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<li[^>]*>(.*?)</li>", "- $1\n", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<(strong|b)[^>]*>(.*?)</\1>", "**$2**", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, @"<br\s*/?>|</p>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<[^>]+>", string.Empty);
        return WebUtility.HtmlDecode(s).Trim();
    }

    private static string HtmlToPlainText(string html)
    {
        string s = Regex.Replace(html, @"<(script|style)[^>]*>[\s\S]*?</\1>", string.Empty, RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<br\s*/?>|</p>|</div>|</h[1-6]>|</li>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<[^>]+>", string.Empty);
        return Regex.Replace(WebUtility.HtmlDecode(s), @"\n{3,}", "\n\n").Trim();
    }

    private static string MarkdownToPlainText(string md)
    {
        string s = Regex.Replace(md, @"^#{1,6}\s+", string.Empty, RegexOptions.Multiline);
        s = Regex.Replace(s, @"\*\*(.*?)\*\*|__(.*?)__|\*(.*?)\*|_(.*?)_|`(.*?)`", "$1$2$3$4$5");
        s = Regex.Replace(s, @"\[(.*?)\]\(.*?\)", "$1");
        return s.Trim();
    }

    private static string MarkdownToHtmlDocument(string title, string md)
    {
        var lines = md.Replace("\r\n", "\n").Split('\n');
        var body = new StringBuilder();
        foreach (var raw in lines)
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("### ")) body.AppendLine($"<h3>{WebUtility.HtmlEncode(line[4..])}</h3>");
            else if (line.StartsWith("## ")) body.AppendLine($"<h2>{WebUtility.HtmlEncode(line[3..])}</h2>");
            else if (line.StartsWith("# ")) body.AppendLine($"<h1>{WebUtility.HtmlEncode(line[2..])}</h1>");
            else if (line.StartsWith("- ") || line.StartsWith("* ")) body.AppendLine($"<p>• {WebUtility.HtmlEncode(line[2..])}</p>");
            else if (string.IsNullOrWhiteSpace(line)) body.AppendLine("<br/>");
            else body.AppendLine($"<p>{WebUtility.HtmlEncode(line)}</p>");
        }
        return $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(title)}</title></head><body style=\"font-family:Segoe UI,sans-serif;max-width:760px;margin:32px auto;line-height:1.6;\">{body}</body></html>";
    }

    private static string PlainTextToHtmlDocument(string title, string text)
    {
        var paragraphs = text.Replace("\r\n", "\n").Split('\n')
            .Select(l => $"<p>{WebUtility.HtmlEncode(l)}</p>");
        return $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(title)}</title></head><body style=\"font-family:Segoe UI,sans-serif;max-width:760px;margin:32px auto;\">{string.Concat(paragraphs)}</body></html>";
    }

    private static string PlainTextToRtf(string text)
    {
        var sb = new StringBuilder(@"{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\fs22 ");
        foreach (char ch in text.Replace("\r\n", "\n"))
        {
            if (ch == '\n') sb.Append(@"\par ");
            else if (ch == '\t') sb.Append(@"\tab ");
            else if (ch is '\\' or '{' or '}') sb.Append('\\').Append(ch);
            else if (ch <= 127) sb.Append(ch);
            else sb.Append(@"\u").Append((int)ch).Append('?');
        }
        sb.Append('}');
        return sb.ToString();
    }

    private static string RtfToPlainText(string rtf)
    {
        var sb = new StringBuilder();
        var skipGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "fonttbl", "colortbl", "stylesheet", "info", "pict", "object", "header", "footer" };
        var stack = new Stack<bool>();
        bool skipping = false;
        for (int i = 0; i < rtf.Length; i++)
        {
            char c = rtf[i];
            if (c == '{') { stack.Push(skipping); continue; }
            if (c == '}') { skipping = stack.Count > 0 && stack.Pop(); continue; }
            if (skipping) continue;

            if (c == '\\' && i + 1 < rtf.Length)
            {
                char next = rtf[i + 1];
                if (next is '\\' or '{' or '}') { sb.Append(next); i++; continue; }
                if (next == '\'' && i + 3 < rtf.Length &&
                    int.TryParse(rtf.AsSpan(i + 2, 2), System.Globalization.NumberStyles.HexNumber, null, out int hexCode))
                {
                    sb.Append((char)hexCode);
                    i += 3;
                    continue;
                }
                int j = i + 1;
                while (j < rtf.Length && char.IsLetter(rtf[j])) j++;
                string word = rtf.Substring(i + 1, j - (i + 1));
                int k = j;
                if (k < rtf.Length && rtf[k] == '-') k++;
                while (k < rtf.Length && char.IsDigit(rtf[k])) k++;
                if (word == "u" && k > j && int.TryParse(rtf.AsSpan(j, k - j), out int uc))
                {
                    sb.Append((char)(uc < 0 ? uc + 65536 : uc));
                    if (k < rtf.Length && rtf[k] == '?') k++;
                    i = k - 1;
                    continue;
                }
                if (k < rtf.Length && rtf[k] == ' ') k++;
                i = k - 1;
                if (skipGroups.Contains(word)) skipping = true;
                else if (word is "par" or "line") sb.AppendLine();
                else if (word == "tab") sb.Append('\t');
            }
            else if (c is not '\r' and not '\n')
            {
                sb.Append(c);
            }
        }
        return sb.ToString().Trim();
    }
}
