using System.ComponentModel;
using System.Runtime.InteropServices;
using HyprWin.Core;
using static HyprWin.Win32.Native;

namespace HyprWin.Input;

/// <summary>
/// Global shortcuts through a low-level keyboard hook. RegisterHotKey cannot be used for these because
/// Explorer already owns most SUPER combinations (Win+V, Win+Q, Win+arrows...).
/// The hook has its own thread and only looks up a dictionary: every keystroke in the system waits for
/// it, and Windows silently drops a hook that is too slow.
/// </summary>
internal sealed unsafe class KeyboardHook : IDisposable
{
    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private const ushort VK_UNASSIGNED = 0xE8;
    private const nint OwnInput = 0x48595052; // marks keys we inject ourselves

    private readonly Dictionary<(Modifiers, int), (int Index, bool Repeats)> _binds = [];
    private readonly HashSet<uint> _swallowed = [];
    private readonly HookProc _proc;
    private readonly nint _target;
    private readonly uint _message;
    private readonly Thread _thread;
    private uint _threadId;

    /// <summary>Posts <paramref name="message"/> to <paramref name="target"/> with the index of the pressed bind as wParam.</summary>
    public KeyboardHook(IReadOnlyList<Keybind> binds, nint target, uint message)
    {
        for (int i = 0; i < binds.Count; i++) _binds[(binds[i].Mods, binds[i].Key)] = (i, binds[i].Command == "resize");
        (_target, _message, _proc) = (target, message, OnKey);

        using var ready = new ManualResetEventSlim();
        int error = 0;
        _thread = new Thread(() =>
        {
            nint hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(0), 0);
            error = hook == 0 ? Marshal.GetLastPInvokeError() : 0;
            _threadId = GetCurrentThreadId();
            ready.Set();
            if (hook == 0) return;
            RunMessageLoop();
            UnhookWindowsHookEx(hook);
        })
        { IsBackground = true, Name = "keyboard hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        ready.Wait();
        if (error != 0) throw new Win32Exception(error, "Cannot install the keyboard hook");
    }

    public void Dispose()
    {
        PostThreadMessage(_threadId, WM_QUIT, 0, 0);
        _thread.Join(1000);
    }

    private nint OnKey(int code, nint wParam, nint lParam)
    {
        var key = (KBDLLHOOKSTRUCT*)lParam;
        if (code < 0 || key->ExtraInfo == OwnInput) return CallNextHookEx(0, code, wParam, lParam);

        if ((uint)wParam is WM_KEYUP or WM_SYSKEYUP)
            return _swallowed.Remove(key->VkCode) ? 1 : CallNextHookEx(0, code, wParam, lParam);

        if (!_binds.TryGetValue((PressedModifiers(), (int)key->VkCode), out var bind))
            return CallNextHookEx(0, code, wParam, lParam);

        if (_swallowed.Add(key->VkCode) || bind.Repeats) // Add is false while the key auto-repeats
        {
            // Windows must see some key between Win down and Win up, or it opens the Start menu.
            SendKeys(OwnInput, (VK_UNASSIGNED, false), (VK_UNASSIGNED, true));
            PostMessage(_target, _message, bind.Index, 0);
        }
        return 1;
    }

    private static Modifiers PressedModifiers()
    {
        static bool Down(int vk) => GetAsyncKeyState(vk) < 0;
        return (Down(VK_LWIN) || Down(VK_RWIN) ? Modifiers.Super : 0) | (Down(VK_MENU) ? Modifiers.Alt : 0)
            | (Down(VK_CONTROL) ? Modifiers.Ctrl : 0) | (Down(VK_SHIFT) ? Modifiers.Shift : 0);
    }
}
