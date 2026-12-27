using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using HyprWin.Core;
using HyprWin.Logging;
using HyprWin.WindowManagement;
using static HyprWin.Win32.Native;

namespace HyprWin.UI;

/// <summary>Starts apps by typing a part of their name. Lives on the UI thread.</summary>
internal sealed class Launcher : System.Windows.Window
{
    private const int Lines = 8, WidthAt100 = 560;

    private sealed record App(string Name, string Path)
    {
        public override string ToString() => Name; // what the list shows
    }

    private static Launcher? _open;
    private static volatile IReadOnlyList<App> _apps = [];

    private readonly TextBox _input;
    private readonly ListBox _results;
    private readonly Action<string> _run;

    /// <param name="run">Starts a program, file or address.</param>
    public static void Toggle(OutputState output, BarConfig look, Action<string> run)
    {
        if (_open is not null)
        {
            _open.Close();
            return;
        }
        _open = new Launcher(look, run);
        _open.Open(output);
        FindApps(); // finds new ones for the next time, and all of them the first time
    }

    private Launcher(BarConfig look, Action<string> run)
    {
        _run = run;
        SolidColorBrush Solid(uint rgb) => new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        var (foreground, accent, background) = (Solid(look.Foreground), Solid(look.Accent), Solid(look.Background));
        Title = "HyprWin launcher";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        AllowsTransparency = Topmost = true;
        Background = Brushes.Transparent;
        Width = WidthAt100;
        FontFamily = new FontFamily(look.Font);
        FontSize = look.FontSize + 3;
        WindowStartupLocation = WindowStartupLocation.Manual;

        _input = new TextBox
        {
            Background = Brushes.Transparent, Foreground = foreground, CaretBrush = accent, BorderThickness = new Thickness(0),
            FontSize = look.FontSize + 7, Margin = new Thickness(8, 4, 8, 8),
        };
        System.Windows.Automation.AutomationProperties.SetName(_input, "Search apps");
        _results = new ListBox { Background = Brushes.Transparent, Foreground = foreground, BorderThickness = new Thickness(0), Focusable = false };
        ScrollViewer.SetVerticalScrollBarVisibility(_results, ScrollBarVisibility.Disabled);

        // The default look of a selected item cannot be coloured, so replace it.
        var row = new FrameworkElementFactory(typeof(Border), "row");
        row.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        row.SetValue(Border.PaddingProperty, new Thickness(8, 4, 8, 4));
        row.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = row };
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, accent, "row"));
        selected.Setters.Add(new Setter(ForegroundProperty, background));
        template.Triggers.Add(selected);
        _results.ItemContainerStyle = new Style(typeof(ListBoxItem)) { Setters = { new Setter(TemplateProperty, template), new Setter(FocusableProperty, false) } };

        var panel = new StackPanel();
        panel.Children.Add(_input);
        panel.Children.Add(_results);
        Content = new Border { Background = background, BorderBrush = accent, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = panel };

        _input.TextChanged += (_, _) => Search();
        _results.PreviewMouseLeftButtonUp += (_, _) => Dispatcher.BeginInvoke(Start); // after the click has selected the item
        Deactivated += (_, _) =>
        {
            if (_open == this) Close(); // else it is closing already, which also takes the focus away
        };
        Search();
    }

    private void Open(OutputState output)
    {
        Show();
        var bounds = output.Place.Bounds;
        nint hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | (int)WS_EX_TOOLWINDOW);
        SetWindowPos(hwnd, 0, bounds.X + (bounds.Width - (int)(WidthAt100 * output.Place.Scale)) / 2, bounds.Y + bounds.Height / 5, 0, 0, SWP_NOSIZE | SWP_NOZORDER);
        SendKeys(0, ((ushort)0xE8, true)); // Windows only lets the process with the last input take the focus
        SetForegroundWindow(hwnd);
        _input.Focus();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _open = null; // see Deactivated
        base.OnClosing(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Enter: Start(); break;
            case Key.Down or Key.Tab: Select(1); break;
            case Key.Up: Select(-1); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Select(int step)
    {
        if (_results.Items.Count > 0) _results.SelectedIndex = (_results.SelectedIndex + step + _results.Items.Count) % _results.Items.Count;
    }

    private void Search()
    {
        string query = _input.Text.Trim();
        _results.ItemsSource = _apps.Select(a => (App: a, Score: Fuzzy.Score(query, a.Name))).Where(a => a.Score is not null)
            .OrderByDescending(a => a.Score).ThenBy(a => a.App.Name, StringComparer.CurrentCultureIgnoreCase).Take(Lines).Select(a => a.App).ToList();
        _results.SelectedIndex = 0;
    }

    private void Start()
    {
        // Without a match it is a command, a file or an address, as in Windows' own Run dialog.
        string command = _results.SelectedItem is App app ? $@"shell:AppsFolder\{app.Path}" : _input.Text.Trim();
        Close();
        if (command.Length > 0) _run(command);
    }

    /// <summary>Everything in the start menu, including apps from the Store.</summary>
    private static void FindApps()
    {
        var thread = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                List<App> apps = [];
                dynamic items = shell.NameSpace("shell:AppsFolder").Items();
                for (int i = 0; i < items.Count; i++)
                {
                    dynamic item = items.Item(i);
                    apps.Add(new App((string)item.Name, (string)item.Path));
                }
                _apps = apps;
                UiThread.PostBack(() => _open?.Search());
            }
            catch (Exception e)
            {
                Log.Warn($"Cannot list the installed apps: {e.Message}");
            }
        })
        { IsBackground = true, Name = "app search" };
        thread.SetApartmentState(ApartmentState.STA); // the shell objects need it
        thread.Start();
    }
}
