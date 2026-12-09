using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WallpaperForge;

internal sealed class MediaInfo
{
    public bool HasVideo;
    public bool HasAudio;
    public int Width;
    public int Height;
    public double Duration;
    public double Fps;
    public string VideoCodec = "";
    public string AudioCodec = "";
    public long FileSize;
    public int AudioChannels;
    public int SampleRate;
    public int FrameCount;

    public string ResolutionText => HasVideo && Width > 0 ? $"{Width} × {Height}" : "—";
    public string DurationText => Duration > 0 ? TimeSpan.FromSeconds(Duration).ToString(Duration >= 3600 ? @"h\:mm\:ss" : @"m\:ss") : "—";
    public string FpsText => Fps > 0 ? $"{Fps:0.##} fps" : "—";

    public string ShortSummary
    {
        get
        {
            if (!HasVideo) return HasAudio ? "音频" : "未知媒体";
            var parts = new List<string> { ResolutionText, FpsText, DurationText };
            if (HasAudio) parts.Add("有音轨");
            else parts.Add("无音轨");
            return string.Join(" · ", parts);
        }
    }
}

/// <summary>Locates and drives the bundled ffmpeg / ffprobe binaries.</summary>
internal static class Ffmpeg
{
    public static string? ExePath { get; private set; }
    public static string? ProbePath { get; private set; }
    public static string Version { get; private set; } = "";
    public static string SearchReport { get; private set; } = "";

    private static readonly string[] RelativeCandidates =
    {
        "ffmpeg.exe",
        @"ffmpeg\ffmpeg.exe",
        @"tools\ffmpeg.exe",
        @"bin\ffmpeg.exe",
        @"runtime\ffmpeg.exe",
        @"..\ffmpeg.exe",
    };

    public static bool Locate(bool force = false)
    {
        if (!force && ExePath is not null && File.Exists(ExePath)) return true;

        var reports = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string baseDir = AppContext.BaseDirectory;

        void Consider(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate)) return;
            string full;
            try { full = Path.GetFullPath(candidate); } catch { return; }
            if (!seen.Add(full)) return;
            if (File.Exists(full))
            {
                ExePath = full;
                ProbePath = ResolveProbe(full);
            }
        }

        var envPath = Environment.GetEnvironmentVariable("WALLPAPERFORGE_FFMPEG");
        if (!string.IsNullOrWhiteSpace(envPath))
        {
            if (Directory.Exists(envPath)) Consider(Path.Combine(envPath, "ffmpeg.exe"));
            Consider(envPath);
            reports.Add($"环境变量: {(ExePath is null ? "未命中" : ExePath)}");
        }

        foreach (var rel in RelativeCandidates)
        {
            if (ExePath is not null) break;
            Consider(Path.Combine(baseDir, rel));
        }

        if (ExePath is null)
        {
            var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (ExePath is not null) break;
                try { Consider(Path.Combine(dir.Trim(), "ffmpeg.exe")); } catch { }
            }
            reports.Add($"PATH: {(ExePath is null ? "未命中" : ExePath)}");
        }

        if (ExePath is null)
        {
            foreach (var guess in CommonLocations())
            {
                Consider(guess);
                if (ExePath is not null) break;
            }
        }

        SearchReport = string.Join(Environment.NewLine, reports);

        if (ExePath is null)
        {
            Version = "";
            return false;
        }

        Version = ReadVersion(ExePath);
        return true;
    }

    private static IEnumerable<string> CommonLocations()
    {
        yield return @"C:\ffmpeg\bin\ffmpeg.exe";
        yield return @"C:\Program Files\ffmpeg\bin\ffmpeg.exe";
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WinGet\Links\ffmpeg.exe");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @"scoop\shims\ffmpeg.exe");
        yield return @"C:\ProgramData\chocolatey\bin\ffmpeg.exe";
    }

    private static string? ResolveProbe(string ffmpegPath)
    {
        string dir = Path.GetDirectoryName(ffmpegPath)!;
        string probe = Path.Combine(dir, "ffprobe.exe");
        if (File.Exists(probe)) return probe;

        foreach (var dir2 in (Environment.GetEnvironmentVariable("PATH") ?? "")
                 .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir2.Trim(), "ffprobe.exe");
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }

    private static string ReadVersion(string exe)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                Arguments = "-hide_banner -version"
            };
            using var p = Process.Start(psi);
            if (p is null) return "";
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(4000);
            var line = text.Split('\n').FirstOrDefault(l => l.StartsWith("ffmpeg version", StringComparison.OrdinalIgnoreCase));
            return line?.Trim() ?? "";
        }
        catch { return ""; }
    }

    public static async Task<MediaInfo?> ProbeAsync(string file, CancellationToken ct = default)
    {
        if (ProbePath is null || !File.Exists(ProbePath)) Locate();
        if (ProbePath is null || !File.Exists(ProbePath)) return null;
        try
        {
            var psi = new ProcessStartInfo(ProbePath)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                Arguments = $"-v error -print_format json -show_format -show_streams \"{file}\""
            };
            using var p = Process.Start(psi);
            if (p is null) return null;
            string json = await p.StandardOutput.ReadToEndAsync(ct);
            _ = p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var info = new MediaInfo { FileSize = new FileInfo(file).Length };

            if (root.TryGetProperty("format", out var fmt))
            {
                if (fmt.TryGetProperty("duration", out var d) && double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var dur))
                    info.Duration = dur;
            }

            if (root.TryGetProperty("streams", out var streams))
            {
                foreach (var s in streams.EnumerateArray())
                {
                    string type = s.TryGetProperty("codec_type", out var t) ? t.GetString() ?? "" : "";
                    if (type == "video" && !info.HasVideo)
                    {
                        // Ignore embedded cover art streams.
                        bool attached = s.TryGetProperty("disposition", out var disp) &&
                                        disp.TryGetProperty("attached_pic", out var ap) && ap.GetInt32() == 1;
                        if (attached) continue;
                        info.HasVideo = true;
                        info.VideoCodec = s.TryGetProperty("codec_name", out var cn) ? cn.GetString() ?? "" : "";
                        info.Width = s.TryGetProperty("width", out var w) ? w.GetInt32() : 0;
                        info.Height = s.TryGetProperty("height", out var h) ? h.GetInt32() : 0;
                        info.FrameCount = s.TryGetProperty("nb_frames", out var nf) && int.TryParse(nf.GetString(), out var fc) ? fc : 0;
                        info.Fps = ParseRate(s);
                    }
                    else if (type == "audio")
                    {
                        info.HasAudio = true;
                        info.AudioCodec = s.TryGetProperty("codec_name", out var cn2) ? cn2.GetString() ?? "" : "";
                        info.AudioChannels = s.TryGetProperty("channels", out var ch) ? ch.GetInt32() : 0;
                        info.SampleRate = s.TryGetProperty("sample_rate", out var sr) && int.TryParse(sr.GetString(), out var srv) ? srv : 0;
                    }
                }
            }
            return info;
        }
        catch
        {
            return null;
        }
    }

    private static double ParseRate(JsonElement stream)
    {
        foreach (var key in new[] { "avg_frame_rate", "r_frame_rate" })
        {
            if (!stream.TryGetProperty(key, out var el)) continue;
            var raw = el.GetString();
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var bits = raw.Split('/');
            if (bits.Length == 2 &&
                double.TryParse(bits[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var num) &&
                double.TryParse(bits[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var den) &&
                den > 0 && num > 0)
                return num / den;
        }
        return 0;
    }

    public sealed class ProgressInfo
    {
        public double Seconds;
        public double Speed;
        public string Raw = "";
    }

    /// <summary>Runs ffmpeg, streaming -progress output into <paramref name="onProgress"/>.</summary>
    public static async Task<int> RunAsync(
        string arguments,
        Action<ProgressInfo>? onProgress,
        Action<string>? onLog,
        CancellationToken ct)
    {
        if (ExePath is null) throw new InvalidOperationException("未找到 ffmpeg。");

        var psi = new ProcessStartInfo(ExePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            Arguments = arguments
        };

        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        if (!process.Start()) throw new InvalidOperationException("无法启动 ffmpeg。");

        // 降到 BelowNormal：CPU 总量不变，但界面和其它程序不会被它抢到卡顿。
        try { process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

        var progress = new ProgressInfo();
        var stderr = new StringBuilder();

        var outTask = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync(ct) is { } line)
            {
                if (line.StartsWith("out_time_us=", StringComparison.Ordinal) &&
                    double.TryParse(line[12..], NumberStyles.Float, CultureInfo.InvariantCulture, out var us))
                {
                    progress.Seconds = us / 1_000_000.0;
                    onProgress?.Invoke(progress);
                }
                else if (line.StartsWith("out_time_ms=", StringComparison.Ordinal) &&
                         double.TryParse(line[12..], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
                {
                    progress.Seconds = ms / 1_000_000.0;
                    onProgress?.Invoke(progress);
                }
                else if (line.StartsWith("speed=", StringComparison.Ordinal))
                {
                    var v = line[6..].Trim();
                    if (v.EndsWith('x') && double.TryParse(v[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var sp))
                        progress.Speed = sp;
                }
            }
        }, ct);

        var errTask = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync(ct) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                lock (stderr)
                {
                    if (stderr.Length < 24_000) stderr.AppendLine(line);
                }
                onLog?.Invoke(line);
            }
        }, ct);

        try
        {
            await Task.WhenAll(outTask, errTask, process.WaitForExitAsync(ct));
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        if (process.ExitCode != 0 && onLog is not null)
        {
            string tail;
            lock (stderr) tail = stderr.ToString();
            if (tail.Length > 0) onLog("ffmpeg: " + tail.Trim());
        }
        return process.ExitCode;
    }

    public static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
    }

    public static string Quote(string path) => "\"" + path.Replace("\"", "\\\"") + "\"";
}
