using System.Diagnostics;

namespace WallpaperForge;

/// <summary>
/// 硬件解码（DXVA2 / D3D11VA）探测与参数生成。
///
/// 背景：4K60 的 H.264 纯软件解码要吃掉 9 个 CPU 核，占满整机；交给显卡解码后
/// CPU 只剩编码那部分（实测 79% → 62%，而且更快）。但硬解依赖驱动/显卡/远程桌面，
/// 不能想当然：这里先用真实素材试解几帧，成功才用，失败就安静地回退到软解。
///
/// 关键坑：必须带 <c>-hwaccel_output_format nv12</c>。不带的话帧留在显卡显存里，
/// 后面的软件缩放和编码器接不住，ffmpeg 只会报一句很误导的
/// “Error opening output files: Invalid argument”。
/// </summary>
internal static class HwDecode
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, bool> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] Candidates = { "d3d11va", "dxva2" };

    /// <summary>用户可以在设置里关掉（老显卡/远程桌面下偶尔会花屏）；命令行可用 WF_NO_HW=1 强制软解。</summary>
    public static bool Enabled { get; set; } =
        Environment.GetEnvironmentVariable("WF_NO_HW") is null;

    /// <summary>
    /// 返回可以直接拼在 <c>-i</c> 前面的参数字符串；不可用时返回 null（保持现状的软解）。
    /// 结果按「硬件加速方式 + 文件扩展名」缓存，一次运行里只探测一次。
    /// </summary>
    public static string? ArgsFor(string sourcePath)
    {
        if (!Enabled || Ffmpeg.ExePath is null || string.IsNullOrEmpty(sourcePath)) return null;

        foreach (string hw in Candidates)
        {
            if (!Works(hw, sourcePath)) continue;
            Diagnostics.Info($"硬件解码：{hw}");
            return $"-hwaccel {hw} -hwaccel_output_format nv12 ";
        }
        Diagnostics.Info("硬件解码不可用，回退软件解码");
        return null;
    }

    private static bool Works(string hw, string sourcePath)
    {
        string key = hw + "|" + Path.GetExtension(sourcePath);
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out bool known)) return known;
        }

        bool ok = Probe(hw, sourcePath);
        lock (Gate) Cache[key] = ok;
        return ok;
    }

    /// <summary>用真实素材试解 6 帧：能出帧才算可用。</summary>
    private static bool Probe(string hw, string sourcePath)
    {
        try
        {
            var psi = new ProcessStartInfo(Ffmpeg.ExePath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            foreach (string arg in new[]
                     {
                         "-hide_banner", "-loglevel", "error",
                         "-hwaccel", hw, "-hwaccel_output_format", "nv12",
                         "-i", sourcePath,
                         "-map", "0:v:0", "-frames:v", "6", "-f", "null", "-"
                     })
                psi.ArgumentList.Add(arg);

            using var process = Process.Start(psi);
            if (process is null) return false;

            process.BeginErrorReadLine();
            process.BeginOutputReadLine();

            if (!process.WaitForExit(10_000))
            {
                try { process.Kill(true); } catch { }
                return false;
            }
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>轻量诊断输出：只有设置环境变量 WF_DEBUG 时才打印，避免污染正常日志。</summary>
internal static class Diagnostics
{
    public static readonly bool Enabled =
        Environment.GetEnvironmentVariable("WF_DEBUG") is not null;

    public static void Info(string message)
    {
        if (Enabled) Console.WriteLine("[diag] " + message);
    }
}
