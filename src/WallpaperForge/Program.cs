namespace WallpaperForge;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 只给了文件路径（例如把壁纸包拖到 exe 上）→ 打开界面并自动载入；给了选项 → 命令行模式。
        bool plainFiles = args.Length > 0 && args.All(a => !a.StartsWith('-') && File.Exists(a));
        WallpaperPackage.PurgeStaleWorkRoots();
        if (Shot.TryRun(args, out int shotExit)) return shotExit;
        if (!plainFiles && Cli.TryRun(args, out int exitCode)) return exitCode;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm(plainFiles ? args : null));
        return 0;
    }
}
