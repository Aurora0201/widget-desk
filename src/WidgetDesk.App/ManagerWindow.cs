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
        commands.Children.Add(Button("Toggle edit mode", (_, _) => _host.ToggleEditMode()));
        commands.Children.Add(Button("Reload layout", async (_, _) => await _host.ReloadLayoutAsync()));
        commands.Children.Add(Button("Glass theme", async (_, _) => await _host.SwitchThemeAsync("macos-glass")));
        commands.Children.Add(Button("Solid theme", async (_, _) => await _host.SwitchThemeAsync("minimal-solid")));
        commands.Children.Add(Button("Open config", (_, _) => _host.OpenConfigFolder()));
        commands.Children.Add(Button("Refresh status", async (_, _) => await RefreshAsync()));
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

    private static Button Button(string text, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, 8, 8),
            Padding = new Thickness(12, 7, 12, 7),
            MinWidth = 108
        };
        button.Click += handler;
        return button;
    }

    private async Task RefreshAsync()
    {
        var reportPath = await _host.WriteValidationReportAsync();
        var report = File.Exists(reportPath) ? await File.ReadAllTextAsync(reportPath) : "Validation report not found.";
        _status.Text = $"""
Runtime
-------
Edit mode: {_host.IsEditMode}
Theme: {_host.CurrentThemeId}
Config: {_host.ConfigDirectory}

Validation
----------
{report}
""";
    }
}
