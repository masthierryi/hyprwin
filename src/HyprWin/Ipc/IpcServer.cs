using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using HyprWin.Logging;

namespace HyprWin.Ipc;

/// <summary>
/// Control for scripts and other programs, see docs/IPC.md. A client connects to the pipe, sends one line and gets
/// one line of JSON back, or a line per event after "subscribe".
/// </summary>
internal sealed class IpcServer(Func<string, string, object> handle) : IDisposable
{
    public static readonly string PipeName = $"hyprwin-{Environment.UserName}";
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly CancellationTokenSource _stop = new();
    private readonly List<Channel<string>> _subscribers = [];

    public void Start() => _ = Task.Run(AcceptAsync);

    public void Dispose() => _stop.Cancel();

    public static string Serialize(object value) => JsonSerializer.Serialize(value, Json);

    /// <summary>Sends an event to every subscriber.</summary>
    public void Publish(object value)
    {
        lock (_subscribers)
        {
            if (_subscribers.Count == 0) return;
            string line = Serialize(value);
            // A subscriber that does not read is disconnected, it must not fill our memory.
            _subscribers.RemoveAll(s => !s.Writer.TryWrite(line) && s.Writer.TryComplete());
        }
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                // CurrentUserOnly also keeps normal programs out when HyprWin runs as administrator: "exec" would raise their rights.
                pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token);
                _ = ServeAsync(pipe);
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                pipe?.Dispose();
                Log.Warn($"IPC: {e.Message}");
                await Task.Delay(1000);
            }
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        try
        {
            await using var _ = pipe;
            using var reader = new StreamReader(pipe, new UTF8Encoding(false), leaveOpen: true);
            await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            timeout.CancelAfter(5000);
            string request = (await reader.ReadLineAsync(timeout.Token) ?? "").Trim();
            Log.Debug($"IPC: {request}");
            if (request == "subscribe")
            {
                await StreamEventsAsync(reader, writer);
                return;
            }
            int space = request.IndexOf(' ');
            var (verb, rest) = space < 0 ? (request, "") : (request[..space], request[(space + 1)..].Trim());
            await writer.WriteLineAsync(await MainThread.Run(() => Serialize(handle(verb, rest))).WaitAsync(_stop.Token));
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } // the client is gone, or we stop
        catch (Exception e)
        {
            Log.Error("IPC request failed", e);
        }
    }

    private async Task StreamEventsAsync(StreamReader reader, StreamWriter writer)
    {
        var channel = Channel.CreateBounded<string>(1000);
        lock (_subscribers) _subscribers.Add(channel);
        await writer.WriteLineAsync(Serialize(new { @event = "subscribed" }));
        // The client sends nothing more, so the end of its stream means that it is gone.
        _ = reader.ReadLineAsync(_stop.Token).AsTask().ContinueWith(_ => channel.Writer.TryComplete());
        try
        {
            await foreach (string line in channel.Reader.ReadAllAsync(_stop.Token)) await writer.WriteLineAsync(line);
        }
        finally
        {
            lock (_subscribers) _subscribers.Remove(channel);
        }
    }

    /// <summary>"hyprwin msg ...": sends one request and prints the answer.</summary>
    public static int RunClient(string request)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(2000);
            pipe.Write(Encoding.UTF8.GetBytes(request + "\n"));
            using var reader = new StreamReader(pipe, Encoding.UTF8);
            bool failed = false;
            while (reader.ReadLine() is { } line)
            {
                Console.WriteLine(line);
                failed = line.StartsWith("{\"error\"", StringComparison.Ordinal);
            }
            return failed ? 1 : 0;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e is TimeoutException ? "HyprWin is not running." : e.Message);
            return 1;
        }
    }
}
