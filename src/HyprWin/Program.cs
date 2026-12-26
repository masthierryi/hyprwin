using System.Runtime.InteropServices;
using HyprWin.Core;
using HyprWin.Logging;
using HyprWin.Win32;
using HyprWin.WindowManagement;
using static HyprWin.Win32.Native;

namespace HyprWin;

/// <summary>Application lifecycle: one hidden window that receives everything addressed to HyprWin as a whole.</summary>
internal static class Program
{
    private const uint WM_KEYBIND = WM_APP + 1;
    private const int HotkeyPause = 1, HotkeyQuit = 2;

    private static readonly Config Config = new();
    private static readonly WndProc Proc = OnMessage;
    private static WindowManager? _manager;

    private static int Main(string[] args)
    {
        bool list = args.Contains("--list"), debug = args.Contains("--debug");
        if (args.Any(a => a is not ("--list" or "--debug")))
        {
            Console.WriteLine("Usage: hyprwin [--debug | --list]\n"
                + "  --debug  verbose log, also printed to this console\n"
                + "  --list   print how each open window would be treated, then exit without touching anything");
            return 2;
        }
        if (list) return ListWindows();

        using var mutex = new Mutex(true, @"Local\HyprWin", out bool first);
        if (!first)
        {
            Console.Error.WriteLine("HyprWin is already running.");
            return 1;
        }

        if (!debug) CloseOwnConsole();
        Log.Verbose = debug;
        Log.Open();
        Log.Info($"HyprWin {typeof(Program).Assembly.GetName().Version} on {Environment.OSVersion.VersionString}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error("Crashed, restoring windows", e.ExceptionObject as Exception);
            _manager?.RestoreWindows();
        };

        // A normal (never shown) top-level window: message-only windows do not get WM_DISPLAYCHANGE.
        RegisterClass("HyprWin", Proc);
        nint window = CreateWindowEx(WS_EX_TOOLWINDOW, "HyprWin", "HyprWin", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0);
        var main = Thread.CurrentThread;
        void Quit(PosixSignalContext signal)
        {
            signal.Cancel = true;
            PostMessage(window, WM_CLOSE, 0, 0);
            main.Join(4000); // closing the console kills the process as soon as this returns
        }
        using var ctrlC = PosixSignalRegistration.Create(PosixSignal.SIGINT, Quit);
        using var consoleClosed = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Quit);

        // The emergency keys use RegisterHotKey, so they work even if the keyboard hook does not.
        const uint mods = MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT;
        if (!RegisterHotKey(window, HotkeyPause, mods, 'P') | !RegisterHotKey(window, HotkeyQuit, mods, 'Q'))
            Log.Warn("Ctrl+Alt+Shift+P / Ctrl+Alt+Shift+Q are taken by another program; use Task Manager to stop HyprWin");

        _manager = new WindowManager(Config, window, WM_KEYBIND);
        try
        {
            _manager.Start();
            RunMessageLoop();
        }
        finally
        {
            _manager.Stop();
        }
        return 0;
    }

    private static nint OnMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        try
        {
            switch (msg)
            {
                case WM_KEYBIND:
                    var bind = Config.Keybinds[(int)wParam];
                    _manager?.Execute(bind.Command, bind.Arg);
                    return 0;
                case WM_HOTKEY when wParam == HotkeyPause:
                    if (_manager is { Running: true }) _manager.Stop();
                    else _manager?.Start();
                    return 0;
                case WM_HOTKEY when wParam == HotkeyQuit:
                case WM_CLOSE: // also what "taskkill /im hyprwin.exe" sends
                    PostQuitMessage(0);
                    return 0;
                case WM_DISPLAYCHANGE:
                case WM_SETTINGCHANGE when wParam == SPI_SETWORKAREA:
                    _manager?.OnDisplayChange();
                    return 0;
            }
        }
        catch (Exception e) // an exception must not escape into the native caller
        {
            Log.Error($"Message 0x{msg:X} failed", e);
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>Closes the console window Windows opened just for us. One shared with a terminal stays, so Ctrl+C works.</summary>
    private static unsafe void CloseOwnConsole()
    {
        uint pid;
        if (GetConsoleProcessList(&pid, 1) == 1) FreeConsole();
    }

    private static int ListWindows()
    {
        foreach (nint hwnd in WindowManager.EnumerateWindows().Where(Window.IsShown))
        {
            var info = Window.Info(hwnd);
            Console.WriteLine($"{WindowClassifier.Classify(info, Config),-6} {info.Process,-30} class={info.Class}  \"{info.Title}\"");
        }
        return 0;
    }
}
