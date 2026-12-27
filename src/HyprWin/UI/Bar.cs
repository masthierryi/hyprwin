using HyprWin.Core;
using HyprWin.WindowManagement;
using static HyprWin.Win32.Native;

namespace HyprWin.UI;

/// <summary>The status bars, seen from the main thread: collects what they show and passes on what changed.</summary>
internal sealed unsafe class Bar(WindowManager manager, nint messageWindow, Action<string, string> dispatch)
{
    public const nint Timer = 100;

    private readonly Dictionary<string, BarWindow> _windows = []; // by monitor device; only touched on the UI thread
    private readonly Dictionary<Widget, (string Text, long Due)> _custom = [];
    private BarConfig? _config;
    private List<OutputState> _outputs = [];
    private List<string> _texts = [];
    private long _idle, _busy;
    private int _cpu;

    /// <summary>Gives the bars new settings, opens them, or closes them for null.</summary>
    public void Apply(BarConfig? config)
    {
        if (config is null && _config is null) return;
        _config = config;
        _custom.Clear();
        _outputs = [];
        if (config is null)
        {
            KillTimer(messageWindow, Timer);
            UiThread.Post(CloseAll);
            return;
        }
        SetTimer(messageWindow, Timer, 1000, 0);
        // Reuses open windows: closing them would move every tiled window twice.
        UiThread.Post(() => { foreach (var window in _windows.Values) window.Configure(config); });
        _texts = Texts(config);
        Update();
    }

    /// <summary>Explorer was restarted and does not know the bars any more.</summary>
    public void Reopen()
    {
        var config = _config;
        Apply(null);
        Apply(config);
    }

    /// <summary>Every second.</summary>
    public void Tick()
    {
        if (_config is not { } config) return;
        MeasureCpu();
        var texts = Texts(config);
        if (texts.SequenceEqual(_texts)) return;
        _texts = texts;
        Push(_outputs);
    }

    /// <summary>The window manager did something; most of the time it does not change the bar.</summary>
    public void Update()
    {
        if (_config is null) return;
        var outputs = manager.OutputStates();
        if (outputs.SequenceEqual(_outputs)) return;
        _outputs = outputs;
        Push(outputs);
    }

    private void Push(List<OutputState> outputs)
    {
        var (config, texts) = (_config!, _texts);
        UiThread.Post(() =>
        {
            foreach (string device in _windows.Keys.ToList())
            {
                if (outputs.Exists(o => o.Device == device && o.Place == _windows[device].Place)) continue;
                _windows[device].Close();
                _windows.Remove(device);
            }
            foreach (var output in outputs)
            {
                if (!_windows.TryGetValue(output.Device, out var window))
                {
                    window = _windows[output.Device] = new BarWindow(config, output, (command, arg) => MainThread.Post(() => dispatch(command, arg)));
                    window.Show();
                }
                window.Update(output, texts);
            }
        });
    }

    private void CloseAll()
    {
        foreach (var window in _windows.Values) window.Close();
        _windows.Clear();
    }

    private List<string> Texts(BarConfig config) => config.Left.Concat(config.Center).Concat(config.Right).Select(TextOf).ToList();

    // ---- Widgets ------------------------------------------------------------------------------

    /// <summary>Empty for widgets that show something of the window manager, or nothing at all.</summary>
    private string TextOf(Widget widget)
    {
        switch (widget.Kind)
        {
            case "clock": return DateTime.Now.ToString(widget.Format);
            case "cpu": return Format(widget, _cpu);
            case "memory":
                var memory = new MEMORYSTATUSEX { Length = (uint)sizeof(MEMORYSTATUSEX) };
                return GlobalMemoryStatusEx(ref memory) ? Format(widget, memory.MemoryLoad) : "";
            case "battery":
                return GetSystemPowerStatus(out var power) && power.BatteryLifePercent <= 100 ? Format(widget, power.BatteryLifePercent) : ""; // 255: no battery
            case "custom":
                if (_custom.TryGetValue(widget, out var last) && Environment.TickCount64 < last.Due) return last.Text;
                string text = Format(widget, widget.Text!());
                _custom[widget] = (text, Environment.TickCount64 + widget.Interval * 1000 - 100); // the timer is not exact
                return text;
            default: return "";
        }
    }

    public static string Format(Widget widget, object value) => widget.Format.Replace("{}", value.ToString());

    private void MeasureCpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return;
        long total = kernel + user, idleDelta = idle - _idle, totalDelta = total - _busy; // kernel time includes idle time
        if (_busy != 0 && totalDelta > 0) _cpu = (int)Math.Round(100.0 * (totalDelta - idleDelta) / totalDelta);
        (_idle, _busy) = (idle, total);
    }
}
