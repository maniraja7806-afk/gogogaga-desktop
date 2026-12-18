using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using GogoGaga.Core.Configuration;
using GogoGaga.Windows.Interop;

namespace GogoGaga.Windows.Services;

public sealed class ScreenCaptureAndRecordingService : IDisposable
{
    private Process? _ffmpegProcess;
    private readonly List<string> _segmentFiles = new();
    private string _currentOutputPath = string.Empty;
    private string _currentFormat = "mp4";
    private int _currentFps = 30;
    private bool _isRecording;
    private bool _isPaused;
    private CancellationTokenSource? _fallbackCts;
    private Task? _fallbackTask;

    public bool IsRecording => _isRecording;
    public bool IsPaused => _isPaused;
    public string? FfmpegPath { get; }

    public ScreenCaptureAndRecordingService()
    {
        FfmpegPath = LocateFfmpeg();
    }

    public string CaptureFullScreen(string? targetDirectory = null)
    {
        var bounds = System.Windows.Forms.SystemInformation.VirtualScreen;
        return CaptureRegion(new System.Windows.Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height), targetDirectory, "fullscreen");
    }

    public string? CaptureActiveWindow(string? targetDirectory = null)
    {
        var rect = DesktopWindowHelper.GetForegroundWindowBoundsPixels();
        if (rect == null) return null;
        return CaptureRegion(rect.Value, targetDirectory, "window");
    }

    public string CaptureRegion(System.Windows.Rect pixelRect, string? targetDirectory = null, string prefix = "region")
    {
        int w = Math.Max(1, (int)Math.Round(pixelRect.Width));
        int h = Math.Max(1, (int)Math.Round(pixelRect.Height));
        int x = (int)Math.Round(pixelRect.Left);
        int y = (int)Math.Round(pixelRect.Top);

        var dir = string.IsNullOrWhiteSpace(targetDirectory) ? AppPaths.ScreenshotsDirectory : targetDirectory;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"GogoGaga_{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.png");

        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(x, y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    public bool StartRecording(string? targetDirectory = null, string format = "mp4", int fps = 30)
    {
        if (_isRecording) return false;

        var dir = string.IsNullOrWhiteSpace(targetDirectory) ? AppPaths.RecordingsDirectory : targetDirectory;
        Directory.CreateDirectory(dir);
        _currentFormat = string.IsNullOrWhiteSpace(format) ? "mp4" : format.ToLowerInvariant();
        _currentFps = Math.Clamp(fps, 10, 60);
        _segmentFiles.Clear();

        if (!string.IsNullOrEmpty(FfmpegPath))
        {
            _currentOutputPath = Path.Combine(dir, $"GogoGaga_Recording_{DateTime.Now:yyyyMMdd_HHmmss}.{_currentFormat}");
            _isRecording = true;
            _isPaused = false;
            return StartFfmpegSegment();
        }
        else
        {
            // Pure managed MJPEG AVI fallback if ffmpeg is unavailable
            _currentOutputPath = Path.Combine(dir, $"GogoGaga_Recording_{DateTime.Now:yyyyMMdd_HHmmss}.avi");
            _isRecording = true;
            _isPaused = false;
            _fallbackCts = new CancellationTokenSource();
            _fallbackTask = Task.Run(() => RecordFallbackAviAsync(_currentOutputPath, Math.Min(_currentFps, 15), _fallbackCts.Token));
            return true;
        }
    }

    public bool PauseRecording()
    {
        if (!_isRecording || _isPaused) return false;
        _isPaused = true;

        if (!string.IsNullOrEmpty(FfmpegPath))
        {
            StopCurrentFfmpegProcess();
        }
        return true;
    }

    public bool ResumeRecording()
    {
        if (!_isRecording || !_isPaused) return false;
        _isPaused = false;

        if (!string.IsNullOrEmpty(FfmpegPath))
        {
            return StartFfmpegSegment();
        }
        return true;
    }

    public async Task<string?> StopRecordingAsync()
    {
        if (!_isRecording) return null;
        _isRecording = false;
        _isPaused = false;

        if (!string.IsNullOrEmpty(FfmpegPath))
        {
            StopCurrentFfmpegProcess();
            await Task.Delay(350);

            if (_segmentFiles.Count == 1 && File.Exists(_segmentFiles[0]))
            {
                File.Move(_segmentFiles[0], _currentOutputPath, overwrite: true);
            }
            else if (_segmentFiles.Count > 1)
            {
                await ConcatenateSegmentsAsync();
            }

            return File.Exists(_currentOutputPath) ? _currentOutputPath : null;
        }
        else
        {
            if (_fallbackCts != null)
            {
                _fallbackCts.Cancel();
                if (_fallbackTask != null)
                {
                    try { await _fallbackTask; } catch { }
                }
                _fallbackCts.Dispose();
                _fallbackCts = null;
            }
            return File.Exists(_currentOutputPath) ? _currentOutputPath : null;
        }
    }

    private bool StartFfmpegSegment()
    {
        var segPath = Path.Combine(
            Path.GetDirectoryName(_currentOutputPath)!,
            $".seg_{Guid.NewGuid():N}.{_currentFormat}");
        _segmentFiles.Add(segPath);

        var codec = _currentFormat == "webm"
            ? "-c:v libvpx -b:v 2M"
            : "-c:v libx264 -preset ultrafast -pix_fmt yuv420p";

        var psi = new ProcessStartInfo
        {
            FileName = FfmpegPath!,
            Arguments = $"-y -f gdigrab -framerate {_currentFps} -i desktop {codec} \"{segPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true
        };

        _ffmpegProcess = Process.Start(psi);
        return _ffmpegProcess != null;
    }

    private void StopCurrentFfmpegProcess()
    {
        try
        {
            if (_ffmpegProcess is { HasExited: false })
            {
                _ffmpegProcess.StandardInput.WriteLine("q");
                _ffmpegProcess.StandardInput.Flush();
                if (!_ffmpegProcess.WaitForExit(3000))
                    _ffmpegProcess.Kill(entireProcessTree: true);
            }
        }
        catch { }
        finally
        {
            _ffmpegProcess?.Dispose();
            _ffmpegProcess = null;
        }
    }

    private async Task ConcatenateSegmentsAsync()
    {
        var listFile = Path.Combine(Path.GetDirectoryName(_currentOutputPath)!, $".concat_{Guid.NewGuid():N}.txt");
        try
        {
            var sb = new StringBuilder();
            foreach (var seg in _segmentFiles.Where(File.Exists))
            {
                sb.AppendLine($"file '{seg.Replace("'", "'\\''")}'");
            }
            await File.WriteAllTextAsync(listFile, sb.ToString());

            var psi = new ProcessStartInfo
            {
                FileName = FfmpegPath!,
                Arguments = $"-y -f concat -safe 0 -i \"{listFile}\" -c copy \"{_currentOutputPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc != null) await proc.WaitForExitAsync();
        }
        finally
        {
            try { File.Delete(listFile); } catch { }
            foreach (var seg in _segmentFiles)
            {
                try { File.Delete(seg); } catch { }
            }
        }
    }

    private async Task RecordFallbackAviAsync(string outputPath, int fps, CancellationToken ct)
    {
        var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1280, 720);
        var frames = new List<byte[]>();
        int intervalMs = Math.Max(40, 1000 / fps);

        while (!ct.IsCancellationRequested)
        {
            if (!_isPaused)
            {
                using var bmp = new Bitmap(screen.Width, screen.Height, PixelFormat.Format24bppRgb);
                using var g = Graphics.FromImage(bmp);
                g.CopyFromScreen(screen.Left, screen.Top, 0, 0, screen.Size);
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Jpeg);
                frames.Add(ms.ToArray());
            }
            try { await Task.Delay(intervalMs, ct); } catch (OperationCanceledException) { break; }
        }

        if (frames.Count > 0)
        {
            WriteMinimalMjpegAvi(outputPath, screen.Width, screen.Height, fps, frames);
        }
    }

    private static void WriteMinimalMjpegAvi(string path, int width, int height, int fps, List<byte[]> jpegFrames)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        long moviDataSize = jpegFrames.Sum(f => (long)f.Length + 8 + (f.Length % 2));
        long riffSize = 4 + 204 + 12 + moviDataSize;

        void WriteFourCc(string s) => bw.Write(Encoding.ASCII.GetBytes(s));

        WriteFourCc("RIFF");
        bw.Write((uint)riffSize);
        WriteFourCc("AVI ");

        WriteFourCc("LIST");
        bw.Write((uint)192);
        WriteFourCc("hdrl");

        WriteFourCc("avih");
        bw.Write((uint)56);
        bw.Write((uint)(1_000_000 / Math.Max(1, fps)));
        bw.Write((uint)0);
        bw.Write((uint)0);
        bw.Write((uint)0x10);
        bw.Write((uint)jpegFrames.Count);
        bw.Write((uint)0);
        bw.Write((uint)1);
        bw.Write((uint)(width * height * 3));
        bw.Write((uint)width);
        bw.Write((uint)height);
        bw.Write((uint)0); bw.Write((uint)0); bw.Write((uint)0); bw.Write((uint)0);

        WriteFourCc("LIST");
        bw.Write((uint)116);
        WriteFourCc("strl");

        WriteFourCc("strh");
        bw.Write((uint)56);
        WriteFourCc("vids");
        WriteFourCc("MJPG");
        bw.Write((uint)0);
        bw.Write((ushort)0); bw.Write((ushort)0);
        bw.Write((uint)0);
        bw.Write((uint)1);
        bw.Write((uint)fps);
        bw.Write((uint)0);
        bw.Write((uint)jpegFrames.Count);
        bw.Write((uint)(width * height * 3));
        bw.Write((uint)0xFFFFFFFF);
        bw.Write((uint)0);
        bw.Write((short)0); bw.Write((short)0); bw.Write((short)width); bw.Write((short)height);

        WriteFourCc("strf");
        bw.Write((uint)40);
        bw.Write((uint)40);
        bw.Write(width);
        bw.Write(height);
        bw.Write((ushort)1);
        bw.Write((ushort)24);
        WriteFourCc("MJPG");
        bw.Write((uint)(width * height * 3));
        bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);

        WriteFourCc("LIST");
        bw.Write((uint)(4 + moviDataSize));
        WriteFourCc("movi");

        foreach (var frame in jpegFrames)
        {
            WriteFourCc("00dc");
            bw.Write((uint)frame.Length);
            bw.Write(frame);
            if (frame.Length % 2 != 0) bw.Write((byte)0);
        }
    }

    private static string? LocateFfmpeg()
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public void Dispose()
    {
        StopCurrentFfmpegProcess();
        _fallbackCts?.Cancel();
        _fallbackCts?.Dispose();
    }
}
