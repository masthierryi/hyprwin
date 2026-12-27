using System.Runtime.InteropServices;
using HyprWin.Core;
using static HyprWin.Win32.Native;

namespace HyprWin.Win32;

internal static class Wallpaper
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] out string file);
        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
        uint GetMonitorDevicePathCount();
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out RECT rect);
    }

    /// <summary>Sets an image on the monitor at these bounds, or on all of them. Slow, and Windows remembers it. Throws if it cannot be done.</summary>
    public static void Set(string file, Rect? bounds = null)
    {
        file = Path.GetFullPath(file);
        if (!File.Exists(file)) throw new FileNotFoundException($"There is no file {file}");
        var desktop = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))!)!;
        if (bounds is null)
        {
            desktop.SetWallpaper(null, file);
            return;
        }
        for (uint i = 0; i < desktop.GetMonitorDevicePathCount(); i++)
        {
            desktop.GetMonitorDevicePathAt(i, out string monitor); // also lists monitors that are not plugged in; those have no rectangle
            if (desktop.GetMonitorRECT(monitor, out var rect) == 0 && Window.ToRect(rect) == bounds) desktop.SetWallpaper(monitor, file);
        }
    }
}
