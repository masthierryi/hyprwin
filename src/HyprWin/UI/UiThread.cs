using System.Collections.Concurrent;
using System.Windows.Threading;
using HyprWin.Logging;

namespace HyprWin.UI;

/// <summary>
/// WPF windows (bar, launcher) live on this thread, so that drawing them never delays window management.
/// It starts when it is first needed.
/// </summary>
internal static class UiThread
{
    private static readonly ConcurrentQueue<Action> Queue = new();
    private static Thread? _thread;
    private static volatile Dispatcher? _dispatcher;

    /// <summary>
    /// Call from the main thread. Never waits: while a thread like the main one waits, Windows delivers window
    /// events to it, right into the middle of whatever it is doing.
    /// </summary>
    public static void Post(Action action)
    {
        Queue.Enqueue(action);
        if (_thread is null)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "UI" };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }
        _dispatcher?.BeginInvoke(Drain); // if it is not there yet, Run drains the queue
    }

    /// <summary>For other threads, once the UI thread runs.</summary>
    public static void PostBack(Action action) => _dispatcher?.BeginInvoke(action);

    /// <summary>Runs what was posted, then ends the thread.</summary>
    public static void Stop()
    {
        if (_thread is null) return;
        Post(() => _dispatcher!.BeginInvokeShutdown(DispatcherPriority.Background));
        _thread.Join(2000);
    }

    private static void Run()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.UnhandledException += (_, e) =>
        {
            Log.Error("The bar or launcher failed", e.Exception);
            e.Handled = true; // window management goes on without them
        };
        _dispatcher = dispatcher;
        dispatcher.BeginInvoke(Drain);
        Dispatcher.Run();
    }

    private static void Drain()
    {
        while (Queue.TryDequeue(out var action)) action();
    }
}
