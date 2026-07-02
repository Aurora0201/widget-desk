using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WidgetDesk.App;

public sealed class ManagerWindow : Window
{
    private readonly AppHost _host;
    private readonly TextBlock _status = new();

    public ManagerWindow(AppHost host)
    {
        _host = host;
        Title = "WidgetDesk Manager";
        Width = 520;
        Height = 440;
        MinWidth = 440;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(246, 247, 249));

        var root = new DockPanel { Margin = new Thickness(20) };
        var title = new TextBlock
        {
            Text = "WidgetDesk",
            FontSize = 28,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);

        var commands = new WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
        commands.Children.Add(Button("Toggle edit mode", () =>
        {
            _host.ToggleEditMode();
            return Task.CompletedTask;
        }));
        commands.Children.Add(Button("Reload layout", _host.ReloadLayoutAsync));
        commands.Children.Add(Button("Glass theme", () => _host.SwitchThemeAsync("macos-glass")));
        commands.Children.Add(Button("Solid theme", () => _host.SwitchThemeAsync("minimal-solid")));
        commands.Children.Add(Button("Open config", () =>
        {
            _host.OpenConfigFolder();
            return Task.CompletedTask;
        }));
        commands.Children.Add(Button("Refresh status", RefreshAsync));
        DockPanel.SetDock(commands, Dock.Top);
        root.Children.Add(commands);

        _status.FontFamily = new FontFamily("Consolas");
        _status.FontSize = 13;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Background = Brushes.White;
        _status.Padding = new Thickness(14);
        root.Children.Add(new ScrollViewer { Content = _status });

        Content = root;
        Loaded += async (_, _) => await RefreshAsync();
    }

    private Button Button(string text, Func<Task> action)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, 8, 8),
            Padding = new Thickness(12, 7, 12, 7),
            MinWidth = 108
        };
        button.Click += async (_, _) =>
        {
            try
            {
                button.IsEnabled = false;
                await action();
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                await AppCrashLog.WriteAsync(ex);
                _status.Text = $"Command failed:\n{ex.Message}\n\nDetails were written to {AppCrashLog.Path}";
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }

    private async Task RefreshAsync()
    {
        var reportPath = await _host.WriteValidationReportAsync();
        var report = File.Exists(reportPath) ? await File.ReadAllTextAsync(reportPath) : "Validation report not found.";
        var widgets = string.Join(Environment.NewLine, _host.CurrentWidgets.Select(widget =>
            $"- {widget.InstanceId} | {widget.WidgetType} | {widget.Renderer} | {widget.Bounds.X:0},{widget.Bounds.Y:0} {widget.Bounds.Width:0}x{widget.Bounds.Height:0} | {widget.InteractionMode}"));
        _status.Text = $"""
Runtime
-------
Edit mode: {_host.IsEditMode}
Theme: {_host.CurrentThemeId}
Config: {_host.ConfigDirectory}

Widgets
-------
{widgets}

Validation
----------
{report}
""";
    }
}
