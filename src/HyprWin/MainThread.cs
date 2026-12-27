using System.Collections.Concurrent;
using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin;

/// <summary>Lets other threads run something on the main thread, which owns all state.</summary>
internal static class MainThread
{
    public const uint Message = WM_APP + 3;
    private static readonly ConcurrentQueue<Action> Queue = new();
    private static nint _window;

    public static void Start(nint window) => _window = window;

    public static void Post(Action action)
    {
        Queue.Enqueue(action);
        PostMessage(_window, Message, 0, 0);
    }

    public static Task<T> Run<T>(Func<T> function)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                result.SetResult(function());
            }
            catch (Exception e)
            {
                result.SetException(e);
            }
        });
        return result.Task;
    }

    public static void HandleMessage()
    {
        while (Queue.TryDequeue(out var action))
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error("An action from another thread failed", e);
            }
        }
    }
}
