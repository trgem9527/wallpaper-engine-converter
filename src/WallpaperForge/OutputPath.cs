namespace WallpaperForge;

/// <summary>
/// 输出目录的落地策略。
///
/// 背景：国内的 360 主动防御 / 火绒 / 电脑管家 这类安全软件会给「桌面、文档、盘根」
/// 加上写入保护，只放行有签名、有信誉的程序。我们这种刚编译出来的未签名 exe 一写就
/// 拿到 ACCESS_DENIED，Windows 只会给出 “Access to the path ... is denied.”，
/// 看起来像程序自己的 bug，其实是安全软件在拦。
///
/// 所以这里做两件事：
///   1. 默认输出目录放在程序目录下的 outputs（便携、也不在保护名单里）；
///   2. 用户指定的目录建不出来时，自动退到几个一定可写的位置，并把原因说清楚。
/// </summary>
internal static class OutputPath
{
    /// <summary>程序目录下的 outputs；程序放在 Program Files 等只读位置时退回「视频」库。</summary>
    public static string Default()
    {
        try
        {
            string exeDir = AppContext.BaseDirectory;
            if (!string.IsNullOrEmpty(exeDir))
            {
                var probe = Path.Combine(exeDir, "outputs");
                if (Directory.Exists(probe) || CanCreate(probe)) return probe;
            }
        }
        catch { }

        string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrEmpty(videos)) videos = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(videos, "壁纸导出");
    }

    /// <summary>
    /// 确保目录可用。成功时 Dir 是真正可写的目录；如果和请求的不一样，Note 会说明为什么换了。
    /// 全部失败时 Ok=false，Error 给用户看的话。
    /// </summary>
    public static (bool Ok, string Dir, string? Note, string? Error) Ensure(string desired)
    {
        desired = (desired ?? "").Trim().Trim('"');
        if (desired.Length == 0) desired = Default();

        string? firstError = null;
        if (TryCreate(desired, out string? error)) return (true, desired, null, null);
        firstError = error;

        foreach (string candidate in Fallbacks(desired))
        {
            if (TryCreate(candidate, out _))
            {
                return (true, candidate,
                    $"输出目录 {desired} 不可写，已自动改用 {candidate}（多半是 360/安全软件拦了对桌面、文档的写入）",
                    null);
            }
        }

        return (false, desired, null,
            $"无法写入输出目录：{desired}（{firstError}）可能是 360 主动防御、火绒这类安全软件拦住了未签名程序写桌面/文档。" +
            "请换到 D:\\ 或 F:\\ 之类的普通文件夹，或把本程序加入安全软件的信任列表。");
    }

    private static IEnumerable<string> Fallbacks(string desired)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { desired };
        var list = new List<string>();

        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (seen.Add(path)) list.Add(path);
        }

        string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        Add(Path.Combine(videos, "壁纸导出"));
        Add(Path.Combine(AppContext.BaseDirectory, "outputs"));

        string temp = Path.GetTempPath();
        Add(Path.Combine(temp, "壁纸导出"));

        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Add(Path.Combine(profile, "壁纸导出"));

        foreach (string drive in new[] { "D:\\", "E:\\", "F:\\" })
        {
            try
            {
                if (Directory.Exists(drive)) Add(Path.Combine(drive, "壁纸导出"));
            }
            catch { }
        }

        return list;
    }

    private static bool TryCreate(string dir, out string? error)
    {
        try
        {
            Directory.CreateDirectory(dir);
            // 建出来不代表能写：用探针文件确认真能落盘。
            string probe = Path.Combine(dir, $".wf_write_test_{Environment.ProcessId}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool CanCreate(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, $".wf_probe_{Environment.ProcessId}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}
