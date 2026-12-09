using System.Globalization;
using System.Text;

namespace WallpaperForge;

internal enum OutputFormat { Mp4, Mp3, Gif, Png }

/// <summary>性能档位：只影响编码预设/CRF/线程数，解码一律优先走显卡。</summary>
internal enum PerfProfile { Quality = 0, Balanced = 1, Saver = 2 }

internal sealed class ConvertOptions
{
    public OutputFormat Format = OutputFormat.Mp4;
    public int ShortSide;          // 0 = keep original
    public int Crf = 20;
    public int AudioBitrate = 192;
    public bool Mute;
    public bool AlsoMp3;
    public int GifFps = 15;
    public int GifWidth = 480;
    public bool GifUsePreview = true;
    public string OutputDir = "";
    public PerfProfile Profile = PerfProfile.Balanced;

    /// <summary>画质档用 medium 保画质；其余两档用 veryfast（实测总 CPU 工作量少 36%，速度还快三成）。</summary>
    public string X264Preset => Profile == PerfProfile.Quality ? "medium" : "veryfast";

    /// <summary>平衡 +1、省电 +2（CRF 越大体积越小）。</summary>
    public int EffectiveCrf => Math.Min(30, Crf + Profile switch
    {
        PerfProfile.Balanced => 1,
        PerfProfile.Saver => 2,
        _ => 0
    });

    /// <summary>省电档才限制编码线程，给前台应用留出核。</summary>
    public int EncoderThreads => Profile == PerfProfile.Saver
        ? Math.Clamp(Environment.ProcessorCount / 2, 4, 8)
        : 0;

    public string FilterThreadsArg => Profile == PerfProfile.Saver ? "-filter_threads 1 " : "";

    public string FormatLabel => Format switch
    {
        OutputFormat.Mp4 => "MP4",
        OutputFormat.Mp3 => "MP3",
        OutputFormat.Gif => "GIF",
        _ => "PNG"
    };

    public ConvertOptions Clone() => (ConvertOptions)MemberwiseClone();
}

internal sealed class ConvertResult
{
    public bool Success;
    public string? Error;
    public List<string> Outputs = new();
    public string Note = "";
}

internal static class Converter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string ResolveOutputPath(string dir, string title, string extension)
    {
        Directory.CreateDirectory(dir);
        string safe = WallpaperPackage.SanitizeFileName(title);
        string path = Path.Combine(dir, safe + extension);
        int i = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(dir, $"{safe} ({i}){extension}");
            i++;
        }
        return path;
    }

    /// <summary>Scale filter that only ever downsamples, keeping the short side at <paramref name="shortSide"/>.</summary>
    private static string? BuildScaleFilter(MediaInfo? info, int shortSide)
    {
        if (shortSide <= 0 || info is null || !info.HasVideo || info.Width <= 0) return null;
        bool portrait = info.Height >= info.Width;
        if (portrait)
        {
            if (info.Width <= shortSide) return null;
            return $"scale={shortSide}:-2:flags=lanczos";
        }
        if (info.Height <= shortSide) return null;
        return $"scale=-2:{shortSide}:flags=lanczos";
    }

    public static async Task<ConvertResult> ConvertAsync(
        WallpaperPackage pkg,
        ConvertOptions opt,
        IProgress<(double fraction, string status)>? progress,
        CancellationToken ct)
    {
        var result = new ConvertResult();
        try
        {
            if (Ffmpeg.ExePath is null)
                return Fail("未找到 ffmpeg，请把它放在程序目录下的 ffmpeg 文件夹里。");

            // 输出目录可能被安全软件拦了（桌面/文档/盘根最常见），先确认能写，必要时换一个。
            var ensured = OutputPath.Ensure(opt.OutputDir);
            if (!ensured.Ok) return Fail(ensured.Error!);
            opt.OutputDir = ensured.Dir;
            string? dirNote = ensured.Note;

            switch (opt.Format)
            {
                case OutputFormat.Mp4:
                    await ConvertVideoAsync(pkg, opt, result, progress, ct);
                    break;
                case OutputFormat.Mp3:
                    await ConvertAudioAsync(pkg, opt, result, progress, ct);
                    break;
                case OutputFormat.Gif:
                    await ConvertGifAsync(pkg, opt, result, progress, ct);
                    break;
                default:
                    await ConvertStillAsync(pkg, opt, result, ct);
                    break;
            }

            if (dirNote is not null && result.Success)
                result.Note = result.Note.Length == 0 ? dirNote : dirNote + "；" + result.Note;
        }
        catch (OperationCanceledException)
        {
            result.Success = false;
            result.Error = "已取消";
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Error = ex.Message;
        }
        return result;
    }

    private static ConvertResult Fail(string message) => new() { Success = false, Error = message };

    private static async Task RunFfmpegAsync(string args, double duration, ConvertResult result,
        IProgress<(double, string)>? progress, CancellationToken ct, string statusText)
    {
        int code = await Ffmpeg.RunAsync(
            args,
            p =>
            {
                double frac = duration > 0 ? Math.Clamp(p.Seconds / duration, 0, 0.999) : 0;
                string speed = p.Speed > 0 ? $" · {p.Speed:0.#}x" : "";
                progress?.Report((frac, $"{statusText} {frac * 100:0}%{speed}"));
            },
            null, ct);

        if (code != 0)
            throw new InvalidOperationException($"ffmpeg 退出码 {code}，转换失败。");
    }

    private static async Task ConvertVideoAsync(WallpaperPackage pkg, ConvertOptions opt, ConvertResult result,
        IProgress<(double, string)>? progress, CancellationToken ct)
    {
        string? source = pkg.VideoPath;
        if (source is null)
        {
            if (pkg.CoverImagePath is not null)
            {
                // Static wallpaper: produce a short slow-zoom clip so there is still something to play.
                await ConvertStillToVideoAsync(pkg, opt, result, progress, ct);
                return;
            }
            throw new InvalidOperationException("该壁纸包内没有可转换的视频。");
        }

        var info = pkg.VideoInfo;
        double duration = info?.Duration ?? 0;
        string dest = ResolveOutputPath(opt.OutputDir, pkg.Title, ".mp4");
        string? scale = BuildScaleFilter(info, opt.ShortSide);

        bool sourceIsMp4 = Path.GetExtension(source).Equals(".mp4", StringComparison.OrdinalIgnoreCase);
        bool copyVideo = sourceIsMp4 && scale is null && info?.VideoCodec is "h264" or "hevc" or "mpeg4";
        bool mute = opt.Mute || info?.HasAudio != true;

        // 解码优先交给显卡：4K60 软解要占 9 个核，硬解后只剩编码在吃 CPU。
        // 探测失败（老显卡/远程桌面）会自动返回 null，行为与以前完全一致。
        string hw = copyVideo ? "" : (HwDecode.ArgsFor(source) ?? "");

        var args = new StringBuilder();
        args.Append("-hide_banner -loglevel error -nostats -progress pipe:1 -y ");
        args.Append(opt.FilterThreadsArg);
        args.Append($"{hw}-i {Ffmpeg.Quote(source)} ");
        args.Append("-map 0:v:0 ");
        if (!mute) args.Append("-map 0:a:0? ");

        if (copyVideo)
        {
            args.Append("-c:v copy ");
            if (mute) args.Append("-an ");
            else args.Append($"-c:a aac -b:a {opt.AudioBitrate}k ");
        }
        else
        {
            if (scale is not null) args.Append($"-vf \"{scale}\" ");
            args.Append($"-c:v libx264 -preset {opt.X264Preset} -crf {opt.EffectiveCrf} -pix_fmt yuv420p -profile:v high ");
            if (opt.EncoderThreads > 0) args.Append($"-threads {opt.EncoderThreads} ");
            if (mute) args.Append("-an ");
            else args.Append($"-c:a aac -b:a {opt.AudioBitrate}k ");
        }
        args.Append("-movflags +faststart ");
        args.Append(Ffmpeg.Quote(dest));

        await RunFfmpegAsync(args.ToString(), duration, result, progress, ct, "导出视频");
        result.Outputs.Add(dest);
        result.Success = true;
        if (copyVideo) result.Note = "无损直出（未重新编码）";

        if (opt.AlsoMp3 && !mute)
        {
            var audioOpts = opt.Clone();
            audioOpts.Format = OutputFormat.Mp3;
            audioOpts.AlsoMp3 = false;
            var audioResult = await ConvertAsync(pkg, audioOpts, null, ct);
            if (audioResult.Success) result.Outputs.AddRange(audioResult.Outputs);
        }
    }

    private static async Task ConvertStillToVideoAsync(WallpaperPackage pkg, ConvertOptions opt, ConvertResult result,
        IProgress<(double, string)>? progress, CancellationToken ct)
    {
        string image = pkg.CoverImagePath!;
        string dest = ResolveOutputPath(opt.OutputDir, pkg.Title, ".mp4");
        const double seconds = 12;

        var args = $"-hide_banner -loglevel error -nostats -progress pipe:1 -y -loop 1 -framerate 30 -i {Ffmpeg.Quote(image)} " +
                   $"-t {seconds.ToString("0", Inv)} -vf \"scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080," +
                   $"zoompan=z='min(zoom+0.0006,1.12)':d=1:s=1920x1080:fps=30\" " +
                   $"-c:v libx264 -preset {opt.X264Preset} -crf {opt.EffectiveCrf} -pix_fmt yuv420p -movflags +faststart {Ffmpeg.Quote(dest)}";

        await RunFfmpegAsync(args, seconds, result, progress, ct, "生成视频");
        result.Outputs.Add(dest);
        result.Success = true;
        result.Note = "静图壁纸，已生成轻微推拉镜头";
    }

    private static async Task ConvertAudioAsync(WallpaperPackage pkg, ConvertOptions opt, ConvertResult result,
        IProgress<(double, string)>? progress, CancellationToken ct)
    {
        string? source = pkg.AudioPath;
        bool fromVideo = false;

        if (source is null)
        {
            if (pkg.VideoPath is not null && pkg.VideoInfo?.HasAudio == true)
            {
                source = pkg.VideoPath;
                fromVideo = true;
            }
            else
            {
                throw new InvalidOperationException("该壁纸没有音轨，无法导出 MP3。");
            }
        }

        double duration = fromVideo ? pkg.VideoInfo?.Duration ?? 0 : pkg.AudioInfo?.Duration ?? 0;
        string dest = ResolveOutputPath(opt.OutputDir, pkg.Title, ".mp3");

        string args = $"-hide_banner -loglevel error -nostats -progress pipe:1 -y " +
                      $"-i {Ffmpeg.Quote(source)} -vn -c:a libmp3lame -b:a {opt.AudioBitrate}k " +
                      $"-id3v2_version 3 -metadata title={Ffmpeg.Quote(pkg.Title)} {Ffmpeg.Quote(dest)}";

        await RunFfmpegAsync(args, duration, result, progress, ct, "导出音频");
        result.Outputs.Add(dest);
        result.Success = true;
    }

    private static async Task ConvertGifAsync(WallpaperPackage pkg, ConvertOptions opt, ConvertResult result,
        IProgress<(double, string)>? progress, CancellationToken ct)
    {
        string dest = ResolveOutputPath(opt.OutputDir, pkg.Title, ".gif");

        if (opt.GifUsePreview && pkg.PreviewGifPath is not null)
        {
            progress?.Report((0.5, "导出预览动图"));
            File.Copy(pkg.PreviewGifPath, dest, overwrite: true);
            result.Outputs.Add(dest);
            result.Success = true;
            result.Note = "使用壁纸包内置预览图";
            return;
        }

        string? source = pkg.VideoPath;
        if (source is null) throw new InvalidOperationException("该壁纸包内没有视频，无法生成 GIF。");

        double duration = pkg.VideoInfo?.Duration ?? 0;
        int width = Math.Clamp(opt.GifWidth, 120, 1920);
        int fps = Math.Clamp(opt.GifFps, 5, 30);

        string filter = $"fps={fps},scale={width}:-1:flags=lanczos,split[a][b];" +
                        $"[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=3";

        string hw = HwDecode.ArgsFor(source) ?? "";
        string args = $"-hide_banner -loglevel error -nostats -progress pipe:1 -y " +
                      $"{hw}-i {Ffmpeg.Quote(source)} -vf \"{filter}\" -loop 0 {Ffmpeg.Quote(dest)}";

        await RunFfmpegAsync(args, duration, result, progress, ct, "生成动图");
        result.Outputs.Add(dest);
        result.Success = true;
    }

    private static async Task ConvertStillAsync(WallpaperPackage pkg, ConvertOptions opt, ConvertResult result,
        CancellationToken ct)
    {
        string dest = ResolveOutputPath(opt.OutputDir, pkg.Title, ".png");

        if (pkg.VideoPath is not null)
        {
            var info = pkg.VideoInfo;
            double seek = info is { Duration: > 2 } ? Math.Min(1, info.Duration / 2) : 0;
            string? scale = BuildScaleFilter(info, opt.ShortSide);
            string vf = scale is null ? "" : $" -vf \"{scale}\"";
            string args = $"-hide_banner -loglevel error -nostats -y " +
                          $"-ss {seek.ToString("0.###", Inv)} -i {Ffmpeg.Quote(pkg.VideoPath)} " +
                          $"-frames:v 1{vf} {Ffmpeg.Quote(dest)}";
            await RunFfmpegAsync(args, 0, result, null, ct, "截取封面");
            result.Outputs.Add(dest);
            result.Success = true;
            return;
        }

        string? image = pkg.CoverImagePath ?? pkg.PreviewGifPath;
        if (image is null) throw new InvalidOperationException("该壁纸包内没有可导出的图像。");

        string conv = $"-hide_banner -loglevel error -y -i {Ffmpeg.Quote(image)} -frames:v 1 {Ffmpeg.Quote(dest)}";
        await RunFfmpegAsync(conv, 0, result, null, ct, "导出封面");
        result.Outputs.Add(dest);
        result.Success = true;
    }
}
