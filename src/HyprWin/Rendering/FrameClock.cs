using static HyprWin.Win32.Native;

namespace HyprWin.Rendering;

/// <summary>While running, posts a message for every frame that Windows puts on the screen, at the monitor's own rate.</summary>
internal sealed class FrameClock
{
    private readonly ManualResetEventSlim _running = new();
    private int _pending;

    public FrameClock(nint target, uint message)
    {
        new Thread(() =>
        {
            while (true)
            {
                _running.Wait();
                if (DwmFlush() != 0) Thread.Sleep(15); // no desktop composition right now, e.g. on the lock screen
                // Never more than one in the queue, so a busy main thread skips frames instead of falling behind.
                if (Interlocked.Exchange(ref _pending, 1) == 0 && !PostMessage(target, message, 0, 0))
                    FrameHandled();
            }
        })
        { IsBackground = true, Name = "frame clock" }.Start();
    }

    public void Start() => _running.Set();

    public void Stop() => _running.Reset();

    /// <summary>Call when handling the message.</summary>
    public void FrameHandled() => Interlocked.Exchange(ref _pending, 0);
}
