using System.Text.Json;
using System.Text.RegularExpressions;

namespace WallpaperForge;

internal enum WpKind { Video, Scene, Web, Unknown }

/// <summary>A wallpaper package that has been unpacked into a temporary working folder.</summary>
internal sealed class WallpaperPackage : IDisposable
{
    public string SourcePath { get; }
    public string WorkDir { get; }
    public long PackageSize { get; }
    public string Title { get; private set; } = "";
    public WpKind Kind { get; private set; } = WpKind.Unknown;
    public string KindLabel => Kind switch
    {
        WpKind.Video => "视频壁纸",
        WpKind.Scene => "场景壁纸",
        WpKind.Web => "网页壁纸",
        _ => "未知类型"
    };

    public List<string> Files { get; } = new();
    public string? VideoPath { get; private set; }
    public string? AudioPath { get; private set; }
    public string? PreviewGifPath { get; private set; }
    public string? CoverImagePath { get; private set; }
    public MediaInfo? VideoInfo { get; private set; }
    public MediaInfo? AudioInfo { get; private set; }
    public string? ThumbnailPath { get; private set; }
    public string? LoadError { get; private set; }
    public string Status { get; set; } = "就绪";
    public double Progress { get; set; }

    public bool HasAudio => VideoInfo?.HasAudio == true || AudioPath is not null;

    public string FileName => Path.GetFileName(SourcePath);

    private static readonly HashSet<string> VideoExt = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".webm", ".mkv", ".mov", ".avi", ".m4v" };
    private static readonly HashSet<string> AudioExt = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".ogg", ".wav", ".flac", ".m4a", ".aac", ".opus" };
    private static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".tga", ".dds", ".webp" };

    private WallpaperPackage(string sourcePath, string workDir)
    {
        SourcePath = sourcePath;
        WorkDir = workDir;
        PackageSize = new FileInfo(sourcePath).Length;
        Title = Path.GetFileNameWithoutExtension(sourcePath);
    }

    /// <summary>Pick the first writable place to unpack packages into.</summary>
    private static string ResolveWorkRoot()
    {
        var candidates = new List<string>();
        try
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(local))
                candidates.Add(Path.Combine(local, "WallpaperForge", "work"));
        }
        catch { }
        candidates.Add(Path.Combine(Path.GetTempPath(), "WallpaperForge"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "work"));

        foreach (string candidate in candidates)
        {
            try
            {
                Directory.CreateDirectory(candidate);
                return candidate;
            }
            catch { }
        }
        return Path.Combine(AppContext.BaseDirectory, "work");
    }

    public static async Task<WallpaperPackage> LoadAsync(string path, CancellationToken ct = default)
    {
        string workDir = Path.Combine(ResolveWorkRoot(),
            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N")[..6]);
        var package = new WallpaperPackage(path, workDir);

        try
        {
            var extracted = await Task.Run(() =>
            {
                Directory.CreateDirectory(workDir);
                return PkgArchive.ExtractRecursive(path, workDir);
            }, ct);

            package.Files.AddRange(extracted);
            package.Discover();
            await package.ProbeAsync(ct);
        }
        catch (Exception ex)
        {
            package.LoadError = ex.Message;
            package.Status = "错误";
        }

        return package;
    }

    private void Discover()
    {
        JsonElement? project = null;
        string? projectPath = Files.FirstOrDefault(f =>
            Path.GetFileName(f).Equals("project.json", StringComparison.OrdinalIgnoreCase));
        if (projectPath is not null)
        {
            try
            {
                using var stream = File.OpenRead(projectPath);
                using var doc = JsonDocument.Parse(stream);
                project = doc.RootElement.Clone();
            }
            catch { }
        }

        if (project is { } proj)
        {
            if (proj.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
            {
                var title = t.GetString();
                if (!string.IsNullOrWhiteSpace(title)) Title = title!.Trim();
            }
            if (proj.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String)
            {
                Kind = (ty.GetString() ?? "").ToLowerInvariant() switch
                {
                    "video" => WpKind.Video,
                    "scene" => WpKind.Scene,
                    "web" => WpKind.Web,
                    _ => WpKind.Unknown
                };
            }
        }

        // Primary video -------------------------------------------------------
        var videos = Files.Where(f => VideoExt.Contains(Path.GetExtension(f))).ToList();
        if (project is { } p2 && p2.TryGetProperty("file", out var fileEl) && fileEl.ValueKind == JsonValueKind.String)
        {
            string declared = (fileEl.GetString() ?? "").Replace('\\', '/');
            var match = videos.FirstOrDefault(v =>
                v.Replace('\\', '/').EndsWith("/" + declared, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(v).Equals(Path.GetFileName(declared), StringComparison.OrdinalIgnoreCase));
            if (match is not null) VideoPath = match;
        }
        VideoPath ??= videos.OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();

        // Audio ---------------------------------------------------------------
        AudioPath = Files.Where(f => AudioExt.Contains(Path.GetExtension(f)))
                         .OrderByDescending(f => new FileInfo(f).Length)
                         .FirstOrDefault();

        // Preview / cover -----------------------------------------------------
        if (project is { } p3 && p3.TryGetProperty("preview", out var pv) && pv.ValueKind == JsonValueKind.String)
        {
            string previewName = (pv.GetString() ?? "").Replace('\\', '/');
            PreviewGifPath = Files.FirstOrDefault(f =>
                f.Replace('\\', '/').EndsWith("/" + previewName, StringComparison.OrdinalIgnoreCase));
        }
        PreviewGifPath ??= Files.FirstOrDefault(f =>
            Path.GetExtension(f).Equals(".gif", StringComparison.OrdinalIgnoreCase));

        CoverImagePath = Files.Where(f => ImageExt.Contains(Path.GetExtension(f)))
                              .OrderByDescending(f => new FileInfo(f).Length)
                              .FirstOrDefault();

        if (Kind == WpKind.Unknown)
        {
            if (VideoPath is not null) Kind = WpKind.Video;
            else if (Files.Any(f => Path.GetFileName(f).Equals("scene.json", StringComparison.OrdinalIgnoreCase))) Kind = WpKind.Scene;
            else if (Files.Any(f => Path.GetFileName(f).Equals("index.html", StringComparison.OrdinalIgnoreCase))) Kind = WpKind.Web;
        }

        if (Kind == WpKind.Web && VideoPath is null && AudioPath is null)
            Status = "网页壁纸（不含视频）";

        Status = VideoPath is not null ? "就绪" : (CoverImagePath is not null ? "仅静图" : Status);
    }

    private async Task ProbeAsync(CancellationToken ct)
    {
        if (VideoPath is not null) VideoInfo = await Ffmpeg.ProbeAsync(VideoPath, ct);
        if (AudioPath is not null) AudioInfo = await Ffmpeg.ProbeAsync(AudioPath, ct);
    }

    /// <summary>Renders a small PNG preview (video frame / cover image / gif frame).</summary>
    public async Task<string?> EnsureThumbnailAsync(CancellationToken ct = default)
    {
        if (ThumbnailPath is not null && File.Exists(ThumbnailPath)) return ThumbnailPath;
        if (Ffmpeg.ExePath is null) return null;

        string dest = Path.Combine(WorkDir, ".preview.png");
        string? source = VideoPath ?? CoverImagePath ?? PreviewGifPath;
        if (source is null) return null;

        string args;
        if (VideoPath is not null)
        {
            double seek = VideoInfo is { Duration: > 2 } ? Math.Min(1.5, VideoInfo.Duration / 2) : 0;
            args = $"-hide_banner -loglevel error -y -ss {seek.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} " +
                   $"-i {Ffmpeg.Quote(source)} -frames:v 1 -vf \"scale=720:-1:flags=lanczos\" {Ffmpeg.Quote(dest)}";
        }
        else
        {
            args = $"-hide_banner -loglevel error -y -i {Ffmpeg.Quote(source)} -frames:v 1 " +
                   $"-vf \"scale=720:-1:flags=lanczos\" {Ffmpeg.Quote(dest)}";
        }

        try
        {
            await Ffmpeg.RunAsync(args, null, null, ct);
            if (File.Exists(dest) && new FileInfo(dest).Length > 0)
            {
                ThumbnailPath = dest;
                return dest;
            }
        }
        catch { }
        return null;
    }

    /// <summary>Human readable list of notable members for the details panel.</summary>
    public IEnumerable<(string Label, string Detail)> Highlights()
    {
        if (VideoPath is not null)
            yield return ("视频", $"{Path.GetFileName(VideoPath)} · {VideoInfo?.ResolutionText ?? "?"} · {VideoInfo?.DurationText ?? "?"}");
        if (AudioPath is not null)
            yield return ("音频", $"{Path.GetFileName(AudioPath)} · {AudioInfo?.DurationText ?? "?"}");
        else if (VideoInfo?.HasAudio == true)
            yield return ("音频", $"视频内嵌 {VideoInfo.AudioCodec.ToUpperInvariant()} 音轨");
        if (PreviewGifPath is not null)
            yield return ("预览", Path.GetFileName(PreviewGifPath));
        yield return ("文件", $"{Files.Count} 个成员 · {FormatSize(PackageSize)}");
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / 1024.0 / 1024.0:0.##} MB";
        return $"{bytes / 1024.0 / 1024.0 / 1024.0:0.##} GB";
    }

    public static string SanitizeFileName(string name)
    {
        name = Regex.Replace(name, @"[\\/:*?""<>|]+", " - ").Trim().TrimEnd('.', ' ');
        name = Regex.Replace(name, @"\s+", " ");
        name = Regex.Replace(name, @"(\s*-\s*){2,}", " - ");
        if (name.Length == 0) name = "wallpaper";
        return name.Length > 90 ? name[..90].Trim() : name;
    }

    /// <summary>Deletes leftover working folders from earlier runs (older than 6 hours).</summary>
    public static void PurgeStaleWorkRoots()
    {
        try
        {
            string root = ResolveWorkRoot();
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root))
            {
                try
                {
                    if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(dir) < TimeSpan.FromHours(6)) continue;
                    Directory.Delete(dir, recursive: true);
                }
                catch { }
            }
        }
        catch { }
    }
    public void Dispose()
    {
        try { if (Directory.Exists(WorkDir)) Directory.Delete(WorkDir, recursive: true); } catch { }
        try
        {
            string? root = Path.GetDirectoryName(WorkDir);
            if (root is not null && Directory.Exists(root) &&
                Directory.GetDirectories(root).Length == 0 && Directory.GetFiles(root).Length == 0)
                Directory.Delete(root);
        }
        catch { }
    }
}
