using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using HyprWin.Core;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.Input;

/// <summary>
/// Global shortcuts through low-level keyboard and mouse hooks. RegisterHotKey cannot be used for these because
/// Explorer already owns most SUPER combinations (Win+V, Win+Q, Win+arrows...).
/// Both callbacks share a dedicated thread. Never wait for the manager or post movement events:
/// the manager samples the cursor at frame rate during a drag.
/// </summary>
internal sealed unsafe class InputHook : IDisposable
{
    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private const ushort VK_UNASSIGNED = 0xE8;
    private const nint OwnInput = 0x48595052; // marks keys we inject ourselves

    private sealed class Bindings(Config config)
    {
        public readonly Config Config = config;
        public readonly Dictionary<(Modifiers, int), Keybind> Keys = config.Keybinds.ToDictionary(b => (b.Mods, b.Key));
        public readonly WheelSteps Wheel = new();
    }

    private volatile Bindings _bindings;
    private readonly ConcurrentDictionary<nint, bool> _targets = new();
    private readonly HookProc _mouseProc;
    private readonly Action<Keybind> _execute;
    private readonly Action<PointerEvent> _pointer;
    private uint _release;
    private volatile bool _disposed, _passthrough;
    public bool Passthrough { get => _passthrough; set => _passthrough = value; }
    private readonly HashSet<uint> _swallowed = [];
    private readonly HookProc _proc;
    private readonly Thread _thread;
    private uint _threadId;

    public InputHook(Config config, Action<Keybind> execute, Action<PointerEvent> pointer)
    {
        _bindings = new(config);
        (_execute, _pointer, _proc, _mouseProc) = (execute, pointer, OnKey, OnMouse);

        using var ready = new ManualResetEventSlim();
        int error = 0;
        _thread = new Thread(() =>
        {
            nint hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(0), 0);
            nint mouse = hook == 0 ? 0 : SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, GetModuleHandle(0), 0);
            error = mouse == 0 ? Marshal.GetLastPInvokeError() : 0;
            _threadId = GetCurrentThreadId();
            ready.Set();
            if (mouse != 0)
            {
                RunMessageLoop();
                UnhookWindowsHookEx(mouse);
            }
            if (hook != 0) UnhookWindowsHookEx(hook);
        })
        { IsBackground = true, Name = "input hooks", Priority = ThreadPriority.Highest };
        _thread.Start();
        ready.Wait();
        if (error != 0) throw new Win32Exception(error, "Cannot install the input hooks");
    }

    public void Configure(Config config) => _bindings = new(config);

    public void SetTarget(nint hwnd, bool enabled, bool tiled = false)
    {
        if (enabled) _targets[hwnd] = tiled;
        else _targets.TryRemove(hwnd, out _);
    }

    public void Dispose()
    {
        _disposed = true;
        PostThreadMessage(_threadId, WM_QUIT, 0, 0);
        _thread.Join(1000);
    }

    private nint OnKey(int code, nint wParam, nint lParam)
    {
        var key = (KBDLLHOOKSTRUCT*)lParam;
        if (code < 0 || _disposed || key->ExtraInfo == OwnInput) return CallNextHookEx(0, code, wParam, lParam);

        if ((uint)wParam is WM_KEYUP or WM_SYSKEYUP)
            return _swallowed.Remove(key->VkCode) ? 1 : CallNextHookEx(0, code, wParam, lParam);

        var bindings = _bindings;
        var mods = PressedModifiers();
        if (mods == Modifiers.Super && key->VkCode == 'L') return CallNextHookEx(0, code, wParam, lParam);
        if (_passthrough || !bindings.Keys.TryGetValue((mods, (int)key->VkCode), out var bind))
            return _swallowed.Contains(key->VkCode) ? 1 : CallNextHookEx(0, code, wParam, lParam);

        if (_swallowed.Add(key->VkCode) || bind.Command == "resize") // Add is false while the key auto-repeats
        {
            // Windows must see some key between Win down and Win up, or it opens the Start menu.
            SendKeys(OwnInput, (VK_UNASSIGNED, false), (VK_UNASSIGNED, true));
            MainThread.Post(() =>
            {
                // A reload may have freed the Lua function while the keystroke was queued.
                if (!_disposed && bindings == _bindings) _execute(bind);
            });
        }
        return 1;
    }

    public readonly record struct PointerEvent(nint Hwnd, POINT At, uint Message, int Steps = 0);

    private nint OnMouse(int code, nint wParam, nint lParam)
    {
        uint message = (uint)wParam;
        if (code >= 0 && !_disposed && message is (WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_LBUTTONUP or WM_RBUTTONUP or WM_MBUTTONDOWN or WM_MBUTTONUP or WM_MOUSEWHEEL))
        {
            if (HandleMouse(message, *(MSLLHOOKSTRUCT*)lParam)) return 1;
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private bool HandleMouse(uint message, MSLLHOOKSTRUCT mouse)
    {
        var bindings = _bindings;
        void Post(PointerEvent e) => MainThread.Post(() =>
        {
            if (!_disposed && bindings == _bindings) _pointer(e);
        });

        // Pair a consumed down with its up, even if the modifier was released or the target vanished.
        if (message == _release)
        {
            _release = 0;
            if (message != WM_MBUTTONUP) Post(new(0, mouse.Pt, message));
            return true;
        }
        if (message is WM_LBUTTONUP or WM_RBUTTONUP or WM_MBUTTONUP) return false;
        if (_release != 0)
        {
            // A secure desktop transition can eat the up event. A new down on that button ends the old drag.
            if (message + 1 != _release) return false;
            _release = 0;
            Post(new(0, mouse.Pt, WM_CANCELMODE));
        }
        var config = bindings.Config;
        bool wheel = message == WM_MOUSEWHEEL;
        if (_passthrough || !(wheel ? config.MouseWheelWorkspaces : config.MouseBinds) || PressedModifiers() != config.ModKey) return false;
        nint hwnd = GetAncestor(WindowFromPoint(mouse.Pt), GA_ROOT);
        if (!_targets.TryGetValue(hwnd, out bool tiled))
        {
            // An empty workspace still needs a way back. The desktop is never a drag target.
            if (!wheel || Window.ClassName(hwnd) is not ("Progman" or "WorkerW")) return false;
            hwnd = 0;
        }
        else if (!IsWindowEnabled(hwnd) || IsZoomed(hwnd) || IsHungAppWindow(hwnd)) return false;
        if (message == WM_MBUTTONDOWN && !tiled) return false;
        if (message == WM_RBUTTONDOWN && (GetWindowLong(hwnd, GWL_STYLE) & 0x40000) == 0) return false;

        SendKeys(OwnInput, (VK_UNASSIGNED, false), (VK_UNASSIGNED, true));
        if (wheel)
        {
            int steps = bindings.Wheel.Add((short)(mouse.MouseData >> 16), mouse.Time);
            if (steps != 0) Post(new(hwnd, mouse.Pt, message, steps));
        }
        else
        {
            _release = message + 1; // each button has adjacent down/up message numbers
            Post(new(hwnd, mouse.Pt, message));
        }
        return true;
    }

    private static Modifiers PressedModifiers()
    {
        static bool Down(int vk) => GetAsyncKeyState(vk) < 0;
        return (Down(VK_LWIN) || Down(VK_RWIN) ? Modifiers.Super : 0) | (Down(VK_MENU) ? Modifiers.Alt : 0)
            | (Down(VK_CONTROL) ? Modifiers.Ctrl : 0) | (Down(VK_SHIFT) ? Modifiers.Shift : 0);
    }
}
