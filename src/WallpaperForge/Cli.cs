using System.Globalization;
using System.Text;

namespace WallpaperForge;

/// <summary>
/// 隐藏的命令行模式：带参数启动时不开窗口，直接转换，方便批处理 / 自动化。
/// 壁纸转换器.exe --out D:\out --format mp4 a.mpkg b.mpkg
/// 壁纸转换器.exe --info a.mpkg
/// 每次运行都会在输出目录写 convert.log。
/// </summary>
internal static class Cli
{
    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (args.Length == 0) return false;

        string? outDir = null;
        string format = "mp4";
        int shortSide = 0, crf = 20, audioBitrate = 192, gifFps = 15, gifWidth = 480;
        string perf = "auto";
        bool mute = false, alsoMp3 = false, info = false, gifPreview = true;
        var files = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a.ToLowerInvariant())
            {
                case "--out" or "-o": outDir = Next(); break;
                case "--format" or "-f": format = (Next() ?? "mp4").ToLowerInvariant(); break;
                case "--short-side" or "--height": int.TryParse(Next(), out shortSide); break;
                case "--crf": int.TryParse(Next(), out crf); break;
                case "--perf" or "-p": perf = (Next() ?? "auto").ToLowerInvariant(); break;
                case "--audio-bitrate" or "--ab": int.TryParse(Next(), out audioBitrate); break;
                case "--gif-fps": int.TryParse(Next(), out gifFps); break;
                case "--gif-width": int.TryParse(Next(), out gifWidth); break;
                case "--gif-from-video": gifPreview = false; break;
                case "--mute": mute = true; break;
                case "--also-mp3": alsoMp3 = true; break;
                case "--info": info = true; break;
                case "--help" or "-h" or "/?":
                    WriteUsage();
                    return true;
                default:
                    if (!a.StartsWith('-')) files.Add(a);
                    break;
            }
        }

        if (files.Count == 0)
        {
            WriteUsage();
            exitCode = 2;
            return true;
        }

        outDir ??= Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(files[0])) ?? Environment.CurrentDirectory, "converted");

        var opt = new ConvertOptions
        {
            Format = format switch
            {
                "mp3" or "audio" => OutputFormat.Mp3,
                "gif" => OutputFormat.Gif,
                "png" or "image" => OutputFormat.Png,
                _ => OutputFormat.Mp4
            },
            ShortSide = shortSide,
            Crf = crf is > 0 and <= 51 ? crf : 20,
            AudioBitrate = audioBitrate is > 0 and <= 320 ? audioBitrate : 192,
            Mute = mute,
            AlsoMp3 = alsoMp3,
            GifFps = gifFps,
            GifWidth = gifWidth,
            GifUsePreview = gifPreview,
            OutputDir = outDir,
            Profile = perf switch
            {
                "quality" or "best" => PerfProfile.Quality,
                "saver" or "low" => PerfProfile.Saver,
                "auto" or "balanced" => PerfProfile.Balanced,
                _ => PerfProfile.Balanced
            }
        };

        try
        {
            exitCode = RunAsync(files, opt, info).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Log($"✗ 未处理的异常：{ex.Message}");
            exitCode = 1;
        }
        return true;
    }

    private static string? _logPath;

    private static void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        Console.WriteLine(line);
        if (_logPath is null) return;
        try { File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8); } catch { }
    }

    private static async Task<int> RunAsync(List<string> files, ConvertOptions opt, bool infoOnly)
    {
        if (!infoOnly)
        {
            var ensured = OutputPath.Ensure(opt.OutputDir);
            if (!ensured.Ok)
            {
                Log($"✗ {ensured.Error}");
                return 1;
            }
            if (ensured.Note is not null) Log($"! {ensured.Note}");
            opt.OutputDir = ensured.Dir;

            _logPath = Path.Combine(opt.OutputDir, "convert.log");
            try { File.WriteAllText(_logPath, "", Encoding.UTF8); } catch { }

            Log($"输出目录：{opt.OutputDir}");
        }

        Log($"目标格式：{opt.FormatLabel}" + (infoOnly ? "（仅查看信息，不转换）" : ""));

        if (!Ffmpeg.Locate())
        {
            Log("✗ 未找到 ffmpeg：请把 ffmpeg.exe / ffprobe.exe 放到程序目录，或设置环境变量 WALLPAPERFORGE_FFMPEG。");
            return 2;
        }
        Log($"ffmpeg：{Ffmpeg.ExePath}");

        int ok = 0, failed = 0;
        foreach (string file in files)
        {
            if (!File.Exists(file))
            {
                Log($"✗ 文件不存在：{file}");
                failed++;
                continue;
            }

            Log("");
            Log($"▶ {Path.GetFileName(file)}");
            WallpaperPackage pkg;
            try
            {
                pkg = await WallpaperPackage.LoadAsync(file);
            }
            catch (Exception ex)
            {
                Log($"  ✗ 打开失败：{ex.Message}");
                failed++;
                continue;
            }

            using (pkg)
            {
                if (pkg.LoadError is not null && pkg.VideoPath is null)
                {
                    Log($"  ✗ {pkg.LoadError}");
                    failed++;
                    continue;
                }

                Log($"  标题：{pkg.Title}");
                Log($"  类型：{pkg.KindLabel}");
                Log($"  包内文件：{string.Join(", ", pkg.Files.Select(Path.GetFileName))}");
                if (pkg.VideoInfo is { } vi)
                    Log($"  视频：{vi.ResolutionText} · {vi.FpsText} · {vi.DurationText} · {vi.VideoCodec}");
                if (pkg.AudioInfo is { } ai)
                    Log($"  音频：{ai.AudioCodec} · {ai.SampleRate} Hz · {ai.AudioChannels} ch · {ai.DurationText}");
                if (pkg.VideoInfo?.HasAudio != true && pkg.AudioPath is null)
                    Log("  音频：无（该壁纸本身没有声音）");

                if (infoOnly)
                {
                    ok++;
                    continue;
                }

                var sw = System.Diagnostics.Stopwatch.StartNew();
                var progress = new Progress<(double fraction, string status)>(p =>
                {
                    if (_logPath is null) return;
                    try
                    {
                        File.AppendAllText(_logPath,
                            $"[{DateTime.Now:HH:mm:ss}]   {p.status}{Environment.NewLine}", Encoding.UTF8);
                    }
                    catch { }
                });

                var result = await Converter.ConvertAsync(pkg, opt, progress, CancellationToken.None);
                sw.Stop();

                if (!result.Success)
                {
                    Log($"  ✗ {result.Error}");
                    failed++;
                    continue;
                }

                foreach (string output in result.Outputs)
                {
                    long size = new FileInfo(output).Length;
                    Log($"  ✓ {Path.GetFileName(output)}  ({WallpaperPackage.FormatSize(size)})");
                }
                if (!string.IsNullOrEmpty(result.Note)) Log($"  · {result.Note}");
                Log($"  用时 {sw.Elapsed.TotalSeconds:0.0} 秒");
                ok++;
            }
        }

        Log("");
        Log(infoOnly
            ? $"完成：{ok} 个可识别，{failed} 个失败。"
            : $"完成：成功 {ok} 个，失败 {failed} 个。");
        return failed == 0 ? 0 : 1;
    }

    private static void WriteUsage()
    {
        string version = typeof(Cli).Assembly.GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}"
            : "1.1.0";
        Console.WriteLine($"""
壁纸转换器 {version}  ——  把 Wallpaper Engine 壁纸包转换成 MP4 / MP3 / GIF / PNG

用法：
  壁纸转换器.exe                                 打开图形界面
  壁纸转换器.exe --info <壁纸包...>               只看壁纸信息
  壁纸转换器.exe --out <目录> [选项] <壁纸包...>   直接批量转换

选项：
  -o, --out <目录>          输出目录（默认：壁纸包旁边的 converted 文件夹）
  -f, --format <格式>       mp4 | mp3 | gif | png    （默认 mp4）
      --short-side <像素>   把画面短边缩到指定值，如 1080；0 = 保持原始（默认 0）
      --crf <0-51>          视频质量，越小越清晰（默认 20）
      --perf <档位>         画质 | 平衡 | 省电（默认 平衡）
                            画质=medium 保细节；平衡=veryfast，体积还更小；省电=再限线程
      --ab, --audio-bitrate <kbps>   MP3 码率，默认 192
      --mute                不要声音
      --also-mp3            导出视频的同时再存一份 MP3
      --gif-fps <帧率>      GIF 帧率，默认 15
      --gif-width <像素>    GIF 宽度，默认 480
      --gif-from-video      从视频生成 GIF（默认直接使用包内预览动图）
  -h, --help                显示本帮助
""");
    }
}
