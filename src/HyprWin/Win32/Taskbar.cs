using System.Runtime.InteropServices;

namespace HyprWin.Win32;

/// <summary>Tells the taskbar to get out of the way of a window. It only does so by itself for windows without a title bar.</summary>
internal static class Taskbar
{
    [ComImport, Guid("602D4995-B13A-429b-A66E-1935E44F4317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList2
    {
        void HrInit();
        void AddTab(nint hwnd);
        void DeleteTab(nint hwnd);
        void ActivateTab(nint hwnd);
        void SetActiveAlt(nint hwnd);
        void MarkFullscreenWindow(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
    }

    private static readonly Lazy<ITaskbarList2> List = new(() =>
    {
        var list = (ITaskbarList2)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090"))!)!;
        list.HrInit();
        return list;
    });

    public static void MarkFullscreen(nint hwnd, bool fullscreen)
    {
        try
        {
            List.Value.MarkFullscreenWindow(hwnd, fullscreen);
        }
        catch (COMException e) // e.g. Explorer is not running; the taskbar is then no problem either
        {
            Logging.Log.Debug($"MarkFullscreenWindow failed: {e.Message}");
        }
    }
}
