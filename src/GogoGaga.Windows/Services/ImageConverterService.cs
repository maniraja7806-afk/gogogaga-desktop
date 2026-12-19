using System.IO;
using System.Windows.Media.Imaging;

namespace GogoGaga.Windows.Services;

public sealed record ImageConversionResult(bool Success, string SourcePath, string? OutputPath, string Message);

public static class ImageConverterService
{
    public static readonly IReadOnlyList<string> SupportedTargets = ["png", "jpg"];

    public static ImageConversionResult ConvertImageFile(string sourcePath, string targetExtension, string? outputDirectory = null, int jpegQuality = 92)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return new ImageConversionResult(false, sourcePath, null, "Source file does not exist.");

        string ext = targetExtension.Trim().TrimStart('.').ToLowerInvariant();
        if (ext is not ("png" or "jpg" or "jpeg"))
            return new ImageConversionResult(false, sourcePath, null, $"Unsupported output format: {targetExtension}");

        string targetExt = ext == "jpeg" ? "jpg" : ext;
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
            byte[] sourceBytes = File.ReadAllBytes(sourcePath);
            using var srcStream = new MemoryStream(sourceBytes);
            var decoder = BitmapDecoder.Create(srcStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
                return new ImageConversionResult(false, sourcePath, null, "No image frame found in file.");

            BitmapEncoder encoder = targetExt == "jpg"
                ? new JpegBitmapEncoder { QualityLevel = Math.Clamp(jpegQuality, 10, 100) }
                : new PngBitmapEncoder();

            encoder.Frames.Add(BitmapFrame.Create(decoder.Frames[0]));
            using (var outFs = File.Create(tempPath))
            {
                encoder.Save(outFs);
            }

            File.Move(tempPath, destPath, overwrite: false);
            return new ImageConversionResult(true, sourcePath, destPath, $"Converted to {Path.GetFileName(destPath)}");
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            return new ImageConversionResult(false, sourcePath, null, $"Conversion failed: {ex.Message}");
        }
    }
}
