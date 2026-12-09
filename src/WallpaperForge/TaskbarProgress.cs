using System.Runtime.InteropServices;

namespace WallpaperForge;

/// <summary>
/// 在任务栏按钮上显示转换进度（窗口被挡住或最小化时也能看到）。
/// 任何一步失败都静默降级，不影响主流程。
/// </summary>
internal static class TaskbarProgress
{
    private enum State
    {
        NoProgress = 0,
        Indeterminate = 1,
        Normal = 2,
        Error = 4,
        Paused = 8
    }

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    private class TaskbarList
    {
    }

    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-5b0c0a4d2ff8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, State state);
    }

    private static ITaskbarList3? _list;
    private static IntPtr _hwnd;
    private static bool _broken;

    public static void Bind(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _broken = false;
        try
        {
            _list ??= (ITaskbarList3)new TaskbarList();
            _list.HrInit();
        }
        catch
        {
            _broken = true;
            _list = null;
        }
    }

    public static void Set(double value, bool error = false)
    {
        if (_broken || _list is null || _hwnd == IntPtr.Zero) return;
        try
        {
            var state = error ? State.Error : State.Normal;
            _list.SetProgressState(_hwnd, state);
            _list.SetProgressValue(_hwnd, (ulong)(Math.Clamp(value, 0, 1) * 1000), 1000);
        }
        catch
        {
            _broken = true;
        }
    }

    public static void Clear()
    {
        if (_broken || _list is null || _hwnd == IntPtr.Zero) return;
        try
        {
            _list.SetProgressState(_hwnd, State.NoProgress);
        }
        catch
        {
            _broken = true;
        }
    }
}
