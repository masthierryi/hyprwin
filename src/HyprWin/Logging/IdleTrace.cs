using System.Diagnostics;
using HyprWin.Rendering;
using HyprWin.Win32;

namespace HyprWin.Logging;

// Opt-in review only. Keep I/O and formatting off the window and visual threads.
internal static class IdleTrace
{
    private readonly record struct Entry(long Time, int Thread, string Name, nint Window, uint Detail);
    private static Action<string, nint, uint>? _event;

    public static void Event(string name, nint hwnd = 0, uint detail = 0) => _event?.Invoke(name, hwnd, detail);

    public static async Task Capture(string path, int milliseconds = 35000)
    {
        var entries = new Entry[65536];
        int count = 0;
        long start = Stopwatch.GetTimestamp();
        void Record(string name, nint hwnd, uint detail)
        {
            int index = Interlocked.Increment(ref count) - 1;
            if (index < entries.Length)
                entries[index] = new(Stopwatch.GetTimestamp(), Environment.CurrentManagedThreadId, name, hwnd, detail);
        }
        _event = Record;
        Native.TraceWrite = (name, hwnd) => Record(name, hwnd, 0);
        await Task.Delay(milliseconds).ConfigureAwait(false);
        Native.TraceWrite = null;
        _event = null;
        try
        {
            using var writer = new StreamWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write));
            writer.WriteLine("elapsed_ms thread operation hwnd_hex detail");
            foreach (var entry in entries)
                if (entry.Name != null)
                    writer.WriteLine(FormattableString.Invariant($"{Stopwatch.GetElapsedTime(start, entry.Time).TotalMilliseconds:F2} {entry.Thread} {entry.Name} {entry.Window:X} {entry.Detail}"));
            writer.WriteLine($"# thumbnails={Ghost.Count} dropped={Math.Max(0, count - entries.Length)}");
        }
        catch (Exception e) { Log.Warn($"Could not save review trace: {e.Message}"); }
    }
}
