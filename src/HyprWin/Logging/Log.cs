namespace HyprWin.Logging;

/// <summary>Logs to %LOCALAPPDATA%\HyprWin\hyprwin.log (the previous run is kept as .old), and to the console with --debug.</summary>
internal static class Log
{
    private static readonly Lock Gate = new();
    private static StreamWriter? _file;

    public static bool Verbose { get; set; }

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HyprWin", "hyprwin.log");

    public static void Open()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            if (File.Exists(FilePath)) File.Move(FilePath, FilePath + ".old", overwrite: true);
            _file = new StreamWriter(FilePath) { AutoFlush = true };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Cannot write {FilePath}: {e.Message}");
        }
    }

    public static void Debug(string message) { if (Verbose) Write("DEBUG", message); }
    public static void Info(string message) => Write("INFO ", message);
    public static void Warn(string message) => Write("WARN ", message);
    public static void Error(string message, Exception? e = null) => Write("ERROR", e is null ? message : $"{message}: {e}");

    private static void Write(string level, string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} {level} {message}";
        lock (Gate)
        {
            try
            {
                _file?.WriteLine(line);
                if (Verbose) Console.WriteLine(line);
            }
            catch (IOException) { } // a full disk or closed console must not take the window manager down
        }
    }
}
