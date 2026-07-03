using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace WidgetDesk.App;

public sealed class ManagerWindow : Window
{
    private readonly AppHost _host;
    private readonly TextBlock _status = new();
    private readonly TextBlock _overview = new();
    private readonly ListBox _desktopWidgets = new();
    private readonly ListBox _widgetLibrary = new();
    private readonly DataGrid _developerGrid = new();
    private readonly TextBlock _developerStatus = new();

    private readonly CheckBox _editEnabled = new() { Content = "Visible", Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBox _editX = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editY = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editW = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editH = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly ComboBox _editMode = new() { Width = 140, Margin = new Thickness(0, 0, 0, 6) };
    private readonly CheckBox _editLocked = new() { Content = "Locked", Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBox _editSettings = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Height = 100, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
    private readonly Button _applyLayoutBtn = new() { Content = "Apply layout", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 7, 12, 7), MinWidth = 108 };
    private readonly Button _applySettingsBtn = new() { Content = "Apply advanced settings", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 7, 12, 7), MinWidth = 150 };
    private readonly Button _deleteBtn = new() { Content = "Remove", Padding = new Thickness(12, 7, 12, 7), MinWidth = 90, Background = new SolidColorBrush(Color.FromRgb(220, 80, 80)), Foreground = Brushes.White };

    private string? _selectedInstanceId;

    public ManagerWindow(AppHost host)
    {
        _host = host;
        Title = "WidgetDesk Manager";
        Width = 980;
        Height = 720;
        MinWidth = 760;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(246, 247, 249));

        _editMode.Items.Add("Passive");
        _editMode.Items.Add("Interactive");

        var root = new DockPanel { Margin = new Thickness(18) };
        DockPanel.SetDock(_status, Dock.Bottom);
        var header = BuildHeader();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        _status.Visibility = Visibility.Collapsed;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Background = Brushes.White;
        _status.Padding = new Thickness(12);
        _status.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(_status);

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Overview", Content = BuildOverviewPage() });
        tabs.Items.Add(new TabItem { Header = "Desktop Widgets", Content = BuildDesktopWidgetsPage() });
        tabs.Items.Add(new TabItem { Header = "Widget Library", Content = BuildWidgetLibraryPage() });
        tabs.Items.Add(new TabItem { Header = "Themes", Content = BuildThemesPage() });
        tabs.Items.Add(new TabItem { Header = "Developer", Content = BuildDeveloperPage() });
        root.Children.Add(tabs);

        Content = root;
        WireCommands();
        Loaded += async (_, _) => await RefreshManagerAsync();
    }

    private UIElement BuildHeader()
    {
        var panel = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = "WidgetDesk Manager", FontSize = 28, FontWeight = FontWeights.Bold });
        title.Children.Add(new TextBlock { Text = "Manage desktop widgets, themes, settings, and diagnostics.", Foreground = Brushes.DimGray, Margin = new Thickness(0, 3, 0, 0) });
        panel.Children.Add(title);

        var commands = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        commands.Children.Add(MakeButton("Toggle edit mode", () => { _host.ToggleEditMode(); return Task.CompletedTask; }));
        commands.Children.Add(MakeButton("Reload layout", () => _host.ReloadLayoutAsync()));
        commands.Children.Add(MakeButton("Open config", () => { _host.OpenConfigFolder(); return Task.CompletedTask; }));
        commands.Children.Add(MakeButton("Refresh", () => RefreshManagerAsync()));
        DockPanel.SetDock(commands, Dock.Right);
        panel.Children.Add(commands);
        return panel;
    }

    private UIElement BuildOverviewPage()
    {
        var stack = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(SectionTitle("Current State"));
        _overview.TextWrapping = TextWrapping.Wrap;
        _overview.FontSize = 15;
        _overview.Margin = new Thickness(0, 0, 0, 16);
        stack.Children.Add(_overview);

        stack.Children.Add(SectionTitle("Quick Actions"));
        var commands = new WrapPanel();
        commands.Children.Add(MakeButton("Enter or exit edit mode", () => { _host.ToggleEditMode(); return Task.CompletedTask; }));
        commands.Children.Add(MakeButton("Use Glass theme", () => _host.SwitchThemeAsync("macos-glass")));
        commands.Children.Add(MakeButton("Use Solid theme", () => _host.SwitchThemeAsync("minimal-solid")));
        commands.Children.Add(MakeButton("Reload desktop widgets", () => _host.ReloadLayoutAsync()));
        stack.Children.Add(commands);
        return new ScrollViewer { Content = stack };
    }

    private UIElement BuildDesktopWidgetsPage()
    {
        var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });

        _desktopWidgets.BorderThickness = new Thickness(0);
        _desktopWidgets.SelectionChanged += OnDesktopWidgetSelectionChanged;
        Grid.SetColumn(_desktopWidgets, 0);
        grid.Children.Add(_desktopWidgets);

        var editor = BuildWidgetEditor();
        Grid.SetColumn(editor, 2);
        grid.Children.Add(editor);
        return grid;
    }

    private UIElement BuildWidgetLibraryPage()
    {
        var stack = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(new TextBlock
        {
            Text = "Add widgets from the library. Renderer and runtime fields stay in Developer details.",
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 12)
        });
        _widgetLibrary.BorderThickness = new Thickness(0);
        stack.Children.Add(_widgetLibrary);
        return new ScrollViewer { Content = stack };
    }

    private UIElement BuildThemesPage()
    {
        var stack = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(SectionTitle("Theme"));
        stack.Children.Add(new TextBlock { Text = "Theme changes use ThemeEngine and apply to WPF and Web widgets.", Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 10) });
        var buttons = new WrapPanel();
        buttons.Children.Add(MakeButton("macOS Glass", () => _host.SwitchThemeAsync("macos-glass")));
        buttons.Children.Add(MakeButton("Minimal Solid", () => _host.SwitchThemeAsync("minimal-solid")));
        stack.Children.Add(buttons);
        return stack;
    }

    private UIElement BuildDeveloperPage()
    {
        var stack = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        stack.Children.Add(new TextBlock { Text = "Developer diagnostics", FontWeight = FontWeights.SemiBold, FontSize = 17, Margin = new Thickness(0, 0, 0, 8) });
        stack.Children.Add(new TextBlock { Text = "Raw runtime fields are preserved here for debugging.", Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 8) });

        _developerGrid.AutoGenerateColumns = false;
        _developerGrid.IsReadOnly = true;
        _developerGrid.SelectionMode = DataGridSelectionMode.Single;
        _developerGrid.HeadersVisibility = DataGridHeadersVisibility.Column;
        _developerGrid.Height = 230;
        _developerGrid.Columns.Add(new DataGridTextColumn { Header = "InstanceId", Binding = new Binding("InstanceId"), Width = 130 });
        _developerGrid.Columns.Add(new DataGridTextColumn { Header = "Type", Binding = new Binding("WidgetType"), Width = 120 });
        _developerGrid.Columns.Add(new DataGridTextColumn { Header = "Renderer", Binding = new Binding("Renderer"), Width = 90 });
        _developerGrid.Columns.Add(new DataGridCheckBoxColumn { Header = "Enabled", Binding = new Binding("Enabled"), Width = 80 });
        _developerGrid.Columns.Add(new DataGridTextColumn { Header = "Interaction", Binding = new Binding("InteractionMode"), Width = 100 });
        _developerGrid.Columns.Add(new DataGridTextColumn { Header = "Bounds", Binding = new Binding("Bounds") { Converter = new BoundsConverter() }, Width = 140 });
        _developerGrid.SelectionChanged += (_, _) =>
        {
            if (_developerGrid.SelectedItem is LayoutWidgetItem item)
            {
                _selectedInstanceId = item.InstanceId;
                SelectDesktopWidget(item.InstanceId);
                PopulateEditForm(item);
            }
        };
        stack.Children.Add(_developerGrid);

        _developerStatus.FontFamily = new FontFamily("Consolas");
        _developerStatus.FontSize = 12;
        _developerStatus.TextWrapping = TextWrapping.Wrap;
        _developerStatus.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(_developerStatus);
        return new ScrollViewer { Content = stack };
    }

    private UIElement BuildWidgetEditor()
    {
        var border = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(210, 214, 220)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14),
            Background = Brushes.White
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "Configure Desktop Widget", FontWeight = FontWeights.SemiBold, FontSize = 17, Margin = new Thickness(0, 0, 0, 10) });
        stack.Children.Add(_editEnabled);

        stack.Children.Add(new TextBlock { Text = "Layout", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6) });
        var posPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        posPanel.Children.Add(Label("X"));
        posPanel.Children.Add(_editX);
        posPanel.Children.Add(Label("Y"));
        posPanel.Children.Add(_editY);
        posPanel.Children.Add(Label("Width"));
        posPanel.Children.Add(_editW);
        posPanel.Children.Add(Label("Height"));
        posPanel.Children.Add(_editH);
        stack.Children.Add(posPanel);

        stack.Children.Add(new TextBlock { Text = "Behavior", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6) });
        var modePanel = new WrapPanel();
        modePanel.Children.Add(new TextBlock { Text = "Interaction", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        modePanel.Children.Add(_editMode);
        stack.Children.Add(modePanel);
        stack.Children.Add(_editLocked);

        stack.Children.Add(new TextBlock { Text = "Advanced settings JSON", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6) });
        stack.Children.Add(_editSettings);

        var editBtns = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        editBtns.Children.Add(_applyLayoutBtn);
        editBtns.Children.Add(_applySettingsBtn);
        editBtns.Children.Add(_deleteBtn);
        stack.Children.Add(editBtns);

        border.Child = stack;
        return border;
    }

    private void WireCommands()
    {
        _applyLayoutBtn.Click += async (_, _) =>
        {
            try
            {
                _applyLayoutBtn.IsEnabled = false;
                if (_selectedInstanceId is null) return;
                var x = double.TryParse(_editX.Text, out var xv) ? xv : 0;
                var y = double.TryParse(_editY.Text, out var yv) ? yv : 0;
                var w = double.TryParse(_editW.Text, out var wv) ? wv : 320;
                var h = double.TryParse(_editH.Text, out var hv) ? hv : 180;
                var mode = (string)_editMode.SelectedItem;
                await _host.UpdateWidgetLayoutAsync(_selectedInstanceId, new WidgetBounds { X = x, Y = y, Width = w, Height = h }, mode, _editLocked.IsChecked == true);
                if (_editEnabled.IsChecked is bool enabled)
                {
                    await _host.SetWidgetEnabledAsync(_selectedInstanceId, enabled);
                }
                SetStatus("Desktop widget updated.");
                await RefreshManagerAsync(_selectedInstanceId);
            }
            catch (Exception ex)
            {
                ShowManagerError("Layout apply failed", ex);
            }
            finally
            {
                _applyLayoutBtn.IsEnabled = true;
            }
        };

        _applySettingsBtn.Click += async (_, _) =>
        {
            try
            {
                _applySettingsBtn.IsEnabled = false;
                if (_selectedInstanceId is null) return;
                var settings = JsonObject.FromJson(_editSettings.Text);
                await _host.UpdateWidgetSettingsAsync(_selectedInstanceId, settings);
                SetStatus("Advanced settings applied.");
                await RefreshManagerAsync(_selectedInstanceId);
            }
            catch (JsonException ex)
            {
                SetStatus($"Invalid JSON: {ex.Message}");
            }
            catch (Exception ex)
            {
                ShowManagerError("Settings apply failed", ex);
            }
            finally
            {
                _applySettingsBtn.IsEnabled = true;
            }
        };

        _deleteBtn.Click += async (_, _) =>
        {
            try
            {
                _deleteBtn.IsEnabled = false;
                if (_selectedInstanceId is null) return;
                var deletedId = _selectedInstanceId;
                await _host.RemoveWidgetInstanceAsync(deletedId);
                _selectedInstanceId = null;
                SetStatus($"Removed desktop widget '{deletedId}'.");
                await RefreshManagerAsync();
            }
            catch (Exception ex)
            {
                ShowManagerError("Remove failed", ex);
            }
            finally
            {
                _deleteBtn.IsEnabled = true;
            }
        };
    }

    private async Task RefreshManagerAsync(string? preferredInstanceId = null)
    {
        try
        {
            var definitions = _host.GetWidgetDefinitions();
            var layoutItems = _host.GetLayoutItems();
            var rows = ManagerPresentation.BuildDesktopWidgets(layoutItems, definitions);
            var cards = ManagerPresentation.BuildWidgetLibrary(definitions);

            _desktopWidgets.Items.Clear();
            foreach (var row in rows)
            {
                _desktopWidgets.Items.Add(BuildDesktopWidgetItem(row));
            }

            _widgetLibrary.Items.Clear();
            foreach (var group in cards.GroupBy(card => card.GroupName))
            {
                _widgetLibrary.Items.Add(BuildLibraryGroup(group.Key, group));
            }

            _developerGrid.ItemsSource = null;
            _developerGrid.ItemsSource = layoutItems;
            UpdateOverview(rows, cards);
            UpdateDeveloperStatus();
            SelectInstanceOrClear(preferredInstanceId ?? _selectedInstanceId);
        }
        catch (Exception ex)
        {
            ShowManagerError("Refresh failed", ex);
        }

        await Task.CompletedTask;
    }

    private UIElement BuildDesktopWidgetItem(ManagerDesktopWidgetRow row)
    {
        var border = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 224, 230)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = row.Name, FontSize = 18, FontWeight = FontWeights.SemiBold });
        stack.Children.Add(new TextBlock { Text = $"{row.PackageName} / {row.GroupName}", Foreground = Brushes.DimGray, Margin = new Thickness(0, 2, 0, 8) });
        stack.Children.Add(new TextBlock { Text = $"{row.StateLabel}  |  {row.InteractionLabel}  |  {row.LockLabel}" });
        stack.Children.Add(new TextBlock { Text = $"Position: {row.PositionLabel}   Size: {row.SizeLabel}", Foreground = Brushes.DimGray, Margin = new Thickness(0, 3, 0, 0) });

        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        buttons.Children.Add(SmallButton("Configure", () =>
        {
            _selectedInstanceId = row.InstanceId;
            SelectDesktopWidget(row.InstanceId);
            PopulateEditForm(row.Source);
            return Task.CompletedTask;
        }));
        buttons.Children.Add(SmallButton(row.Source.Locked ? "Unlock" : "Lock", async () =>
        {
            await _host.UpdateWidgetLayoutAsync(row.InstanceId, row.Source.Bounds, row.Source.InteractionMode, !row.Source.Locked);
            await RefreshManagerAsync(row.InstanceId);
        }));
        buttons.Children.Add(SmallButton(row.Source.Enabled ? "Hide" : "Show", async () =>
        {
            await _host.SetWidgetEnabledAsync(row.InstanceId, !row.Source.Enabled);
            await RefreshManagerAsync(row.InstanceId);
        }));
        buttons.Children.Add(SmallButton("Remove", async () =>
        {
            await _host.RemoveWidgetInstanceAsync(row.InstanceId);
            _selectedInstanceId = null;
            await RefreshManagerAsync();
        }));
        stack.Children.Add(buttons);

        border.Child = stack;
        return new ListBoxItem { Tag = row.Source, Content = border, Padding = new Thickness(0), BorderThickness = new Thickness(0) };
    }

    private UIElement BuildLibraryGroup(string groupName, IEnumerable<ManagerWidgetCard> cards)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        stack.Children.Add(new TextBlock { Text = groupName, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var wrap = new WrapPanel();
        foreach (var card in cards)
        {
            wrap.Children.Add(BuildWidgetCard(card));
        }
        stack.Children.Add(wrap);
        return stack;
    }

    private UIElement BuildWidgetCard(ManagerWidgetCard card)
    {
        var border = new Border
        {
            Width = 250,
            MinHeight = 170,
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 224, 230)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 10, 10)
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = card.Name, FontSize = 17, FontWeight = FontWeights.SemiBold });
        stack.Children.Add(new TextBlock { Text = card.PackageName, Foreground = Brushes.DimGray, Margin = new Thickness(0, 2, 0, 8) });
        stack.Children.Add(new TextBlock { Text = card.Description, TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = $"{card.RecommendedSize}  |  {card.InteractionLabel}", Foreground = Brushes.DimGray, Margin = new Thickness(0, 8, 0, 8) });
        stack.Children.Add(SmallButton("Add to desktop", async () =>
        {
            var instanceId = await _host.AddWidgetInstanceAsync(card.WidgetType, card.DefaultRenderer);
            SetStatus($"Added {card.Name} to the desktop.");
            await RefreshManagerAsync(instanceId);
        }));

        border.Child = stack;
        return border;
    }

    private void UpdateOverview(IReadOnlyList<ManagerDesktopWidgetRow> rows, IReadOnlyList<ManagerWidgetCard> cards)
    {
        var webCount = rows.Count(row => row.Source.Renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase));
        _overview.Text = $"""
Edit mode: {(_host.IsEditMode ? "On" : "Off")}
Current theme: {_host.CurrentThemeId}
Desktop Widgets: {rows.Count}
Web Widgets: {webCount}
Available widgets: {cards.Count}
Data status: Running
""";
    }

    private void UpdateDeveloperStatus()
    {
        var widgets = string.Join(Environment.NewLine, _host.CurrentWidgets.Select(w =>
            $"  {w.InstanceId} | {w.WidgetType} | {w.Renderer} | {w.Bounds.X:0},{w.Bounds.Y:0} {w.Bounds.Width:0}x{w.Bounds.Height:0} | {w.InteractionMode}"));
        _developerStatus.Text = $"""
Runtime: edit={_host.IsEditMode}  theme={_host.CurrentThemeId}
Config: {_host.ConfigDirectory}
Widgets ({_host.CurrentWidgets.Count} running):
{widgets}
""";
    }

    private void OnDesktopWidgetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_desktopWidgets.SelectedItem is ListBoxItem { Tag: LayoutWidgetItem item })
        {
            _selectedInstanceId = item.InstanceId;
            PopulateEditForm(item);
        }
    }

    private void SelectDesktopWidget(string? instanceId)
    {
        if (instanceId is null)
        {
            return;
        }

        foreach (var item in _desktopWidgets.Items.OfType<ListBoxItem>())
        {
            if (item.Tag is LayoutWidgetItem layout && layout.InstanceId == instanceId)
            {
                _desktopWidgets.SelectedItem = item;
                return;
            }
        }
    }

    private void SelectInstanceOrClear(string? preferredInstanceId)
    {
        if (preferredInstanceId is not null)
        {
            var match = _host.GetLayoutItems().FirstOrDefault(i => i.InstanceId == preferredInstanceId);
            if (match is not null)
            {
                _selectedInstanceId = match.InstanceId;
                SelectDesktopWidget(match.InstanceId);
                PopulateEditForm(match);
                return;
            }
        }

        _selectedInstanceId = null;
        _desktopWidgets.SelectedItem = null;
        ClearEditForm();
    }

    private void PopulateEditForm(LayoutWidgetItem item)
    {
        _editEnabled.IsChecked = item.Enabled;
        _editX.Text = item.Bounds.X.ToString("0");
        _editY.Text = item.Bounds.Y.ToString("0");
        _editW.Text = item.Bounds.Width.ToString("0");
        _editH.Text = item.Bounds.Height.ToString("0");
        _editMode.SelectedItem = item.InteractionMode;
        _editLocked.IsChecked = item.Locked;

        try
        {
            var settings = _host.GetWidgetSettings(item.InstanceId);
            _editSettings.Text = settings.Count > 0 ? settings.ToPrettyJson() : "{}";
        }
        catch
        {
            _editSettings.Text = "{}";
        }
    }

    private void ClearEditForm()
    {
        _editEnabled.IsChecked = false;
        _editX.Text = "";
        _editY.Text = "";
        _editW.Text = "";
        _editH.Text = "";
        _editMode.SelectedIndex = 0;
        _editLocked.IsChecked = false;
        _editSettings.Text = "";
    }

    private Button MakeButton(string text, Func<Task> action)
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
                SetStatus($"{text} completed.");
                await RefreshManagerAsync(_selectedInstanceId);
            }
            catch (Exception ex)
            {
                ShowManagerError($"Command '{text}' failed", ex);
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }

    private Button SmallButton(string text, Func<Task> action)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, 6, 6),
            Padding = new Thickness(10, 5, 10, 5),
            MinWidth = 80
        };
        button.Click += async (_, _) =>
        {
            try
            {
                button.IsEnabled = false;
                await action();
            }
            catch (Exception ex)
            {
                ShowManagerError($"{text} failed", ex);
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
        return button;
    }

    private void ShowManagerError(string message, Exception? exception = null)
    {
        var text = $"Error: {message}";
        if (exception is not null)
        {
            text += $" - {exception.GetType().Name}: {exception.Message}";
            _ = AppCrashLog.WriteAsync(exception);
        }

        SetStatus(text);
    }

    private void SetStatus(string message)
    {
        _status.Text = message;
        _status.Visibility = Visibility.Visible;
    }

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 0, 0, 8)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 4, 6)
    };
}

public sealed class BoundsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (value is WidgetBounds b)
        {
            return $"{b.X:0},{b.Y:0} {b.Width:0}x{b.Height:0}";
        }
        return "";
    }

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
