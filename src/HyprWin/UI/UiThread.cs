using System.Windows.Threading;
using HyprWin.Logging;

namespace HyprWin.UI;

/// <summary>
/// WPF windows (bar, launcher) live on this thread, so that drawing them never delays window management.
/// It starts when it is first needed.
/// </summary>
internal static class UiThread
{
    private static readonly Lazy<Dispatcher> Dispatcher = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            dispatcher.UnhandledException += (_, e) =>
            {
                Log.Error("The bar or launcher failed", e.Exception);
                e.Handled = true; // window management goes on without them
            };
            ready.SetResult(dispatcher);
            System.Windows.Threading.Dispatcher.Run();
        })
        { IsBackground = true, Name = "UI" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.Result;
    });

    public static void Post(Action action) => Dispatcher.Value.BeginInvoke(action);

    /// <summary>Runs what was posted, then ends the thread.</summary>
    public static void Stop()
    {
        if (!Dispatcher.IsValueCreated) return;
        Dispatcher.Value.BeginInvokeShutdown(DispatcherPriority.Background);
        Dispatcher.Value.Thread.Join(2000);
    }
}
