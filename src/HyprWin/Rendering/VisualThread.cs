using System.Collections.Concurrent;
using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin.Rendering;

/// <summary>One STA owns compositor resources. Only registration crosses a queue.
/// Frame updates overwrite a single slot, so slow rendering cannot backlog movement.</summary>
internal static class VisualThread
{
    private const uint Wake = WM_APP + 83;
    private static readonly ConcurrentQueue<IVisual> New = new();
    private static readonly List<IVisual> Active = [];
    private static uint _thread;
    private static int _pending;

    static VisualThread()
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "HyprWin visuals" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public interface IVisual { bool Draw(long now); }
    internal static Action<long>? FrameBytes { get; set; }
    public static void Add(IVisual item) { New.Enqueue(item); Signal(); }

    public static void Signal()
    {
        uint id = Volatile.Read(ref _thread);
        if (id != 0 && Interlocked.Exchange(ref _pending, 1) == 0 && !PostThreadMessage(id, Wake, 0, 0))
            Interlocked.Exchange(ref _pending, 0);
    }

    private static void Run()
    {
        SetTimer(0, 0, 80, 0); // independent expiry even if the manager stops ticking
        Volatile.Write(ref _thread, GetCurrentThreadId());
        Signal();
        while (GetMessage(out var msg, 0, 0, 0) > 0)
        {
            if (msg.Hwnd != 0 || msg.Message is not (WM_TIMER or Wake)) { DispatchMessage(msg); continue; }
            var measure = FrameBytes;
            long before = measure == null ? 0 : GC.GetAllocatedBytesForCurrentThread();
            Interlocked.Exchange(ref _pending, 0);
            while (New.TryDequeue(out var item)) Active.Add(item);
            long now = Environment.TickCount64;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                try { if (Active[i].Draw(now)) continue; }
                catch (Exception e) { Log.Warn($"Visual stopped: {e.Message}"); }
                Active.RemoveAt(i);
            }
            measure?.Invoke(GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}

/// <summary>Single writer, single reader. Skip a torn sample and take the next one.</summary>
internal sealed class FrameSlot<T> where T : struct
{
    private T _value;
    private int _version, _read;

    public void Publish(T value)
    {
        Interlocked.Increment(ref _version);
        _value = value;
        Interlocked.Increment(ref _version);
        VisualThread.Signal();
    }

    public bool Read(out T value)
    {
        int version = Volatile.Read(ref _version);
        value = _value;
        Thread.MemoryBarrier();
        if (version == _read || (version & 1) != 0 || version != Volatile.Read(ref _version)) return false;
        _read = version;
        return true;
    }
}
