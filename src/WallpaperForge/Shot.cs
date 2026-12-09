using System.Drawing.Imaging;
using System.Diagnostics;

namespace WallpaperForge;

/// <summary>
/// 隐藏的自检模式：把主窗口离屏渲染成 PNG，方便在无人值守环境里检查界面。
/// 壁纸转换器.exe --shot 预览.png [壁纸包]
/// </summary>
internal static class Shot
{
    public static bool TryRun(string[] args, out int exitCode)
    {
        exitCode = 0;
        int idx = Array.FindIndex(args, a => a.Equals("--shot", StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return false;

        string path = idx + 1 < args.Length && !args[idx + 1].StartsWith('-')
            ? Path.GetFullPath(args[idx + 1])
            : Path.Combine(Environment.CurrentDirectory, "preview.png");

        var files = args.Where((a, i) => i != idx && i != idx + 1 && !a.StartsWith('-') && File.Exists(a)).ToArray();

        int fmtIdx = Array.FindIndex(args, a => a.Equals("--format", StringComparison.OrdinalIgnoreCase) || a.Equals("-f", StringComparison.OrdinalIgnoreCase));
        string? fmt = fmtIdx >= 0 && fmtIdx + 1 < args.Length ? args[fmtIdx + 1].Trim().ToLowerInvariant() : null;

        Ffmpeg.Locate();
        using var form = new MainForm(files.Length > 0 ? files : null);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(0, 0);
        form.Show();

        if (fmt is not null)
        {
            int formatIndex = fmt switch { "mp3" => 1, "gif" => 2, "png" => 3, _ => 0 };
            var field = typeof(MainForm).GetField("_segFormat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field?.GetValue(form) is Segmented seg) seg.SelectedIndex = formatIndex;
            Application.DoEvents();
        }

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 4000)
        {
            Application.DoEvents();
            Thread.Sleep(25);
        }
        Application.DoEvents();

        // --progress 0.42：把进度条摆到转换中的样子，便于检查排版
        int progIdx = Array.FindIndex(args, a => a.Equals("--progress", StringComparison.OrdinalIgnoreCase));
        if (progIdx >= 0 && progIdx + 1 < args.Length &&
            double.TryParse(args[progIdx + 1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double demoProgress))
        {
            demoProgress = Math.Clamp(demoProgress, 0, 1);
            if (Field(form, "_progress") is SlimProgress bar) bar.Value = demoProgress;
            if (Field(form, "_lblPercent") is Label percent)
            {
                percent.Text = $"{(int)Math.Round(demoProgress * 100)}%";
                percent.ForeColor = Theme.AccentHi;
            }
            if (Field(form, "_lblStatus") is Label status)
            {
                status.Text = "(1/3) 3518966788.mpkg · 导出视频 42% · 剩余约 8 秒";
                status.ForeColor = Theme.Muted;
            }
            var pump = Stopwatch.StartNew();
            while (pump.ElapsedMilliseconds < 700)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
        }

        int resIdx = Array.FindIndex(args, a => a.Equals("--res", StringComparison.OrdinalIgnoreCase));
        if (resIdx >= 0 && resIdx + 1 < args.Length && int.TryParse(args[resIdx + 1], out int resValue) &&
            Field(form, "_cmbRes") is DarkSelect resCombo)
        {
            if (resValue >= 0 && resValue < resCombo.ItemCount) resCombo.SelectedIndex = resValue;
            Application.DoEvents();
        }

        // --convert：真正跑一次转换，先把进度截到 *_mid.png，结束后再截最终图
        if (args.Any(a => a.Equals("--convert", StringComparison.OrdinalIgnoreCase)))
        {
            int outIdx = Array.FindIndex(args, a => a.Equals("--out", StringComparison.OrdinalIgnoreCase));
            if (outIdx >= 0 && outIdx + 1 < args.Length && Field(form, "_txtOut") is TextBox box)
            {
                box.Text = args[outIdx + 1];
                Application.DoEvents();
            }

            var method = typeof(MainForm).GetMethod("StartConversionAsync",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var task = (Task?)method?.Invoke(form, null);
            var run = Stopwatch.StartNew();
            bool midSaved = false;
            while (run.ElapsedMilliseconds < 60000)
            {
                Application.DoEvents();
                Thread.Sleep(20);
                if (!midSaved && run.ElapsedMilliseconds > 2200)
                {
                    midSaved = true;
                    Save(form, Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "_mid.png"));
                }
                if (task is null || task.IsCompleted) break;
            }
            var tail = Stopwatch.StartNew();
            while (tail.ElapsedMilliseconds < 800)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
            Console.WriteLine("conversion done");
        }

        try
        {
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bmp.Save(path, ImageFormat.Png);
            Console.WriteLine($"saved {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"shot failed: {ex.Message}");
            exitCode = 1;
        }

        form.Close();
        return true;
    }
    private static void Save(Form form, string path)
    {
        try
        {
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(path, ImageFormat.Png);
            Console.WriteLine($"saved {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"shot failed: {ex.Message}");
        }
    }    private static object? Field(object target, string name)
    {
        var info = target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return info?.GetValue(target);
    }
}