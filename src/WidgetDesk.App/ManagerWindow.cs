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
    private readonly DataGrid _grid = new();
    private readonly ComboBox _addType = new() { IsEditable = false };
    private readonly ComboBox _addRenderer = new() { IsEditable = false };
    private readonly TextBlock _status = new();

    private readonly CheckBox _editEnabled = new() { Content = "Enabled", Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBox _editX = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editY = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editW = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly TextBox _editH = new() { Width = 64, Margin = new Thickness(0, 0, 8, 6) };
    private readonly ComboBox _editMode = new() { Width = 120, Margin = new Thickness(0, 0, 0, 6) };
    private readonly CheckBox _editLocked = new() { Content = "Locked", Margin = new Thickness(0, 0, 0, 6) };
    private readonly TextBox _editSettings = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Height = 100, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
    private readonly Button _applyLayoutBtn = new() { Content = "Apply layout", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 7, 12, 7), MinWidth = 108 };
    private readonly Button _applySettingsBtn = new() { Content = "Apply settings", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 7, 12, 7), MinWidth = 108 };
    private readonly Button _deleteBtn = new() { Content = "Delete", Padding = new Thickness(12, 7, 12, 7), MinWidth = 80, Background = new SolidColorBrush(Color.FromRgb(220, 80, 80)), Foreground = Brushes.White };
    private readonly TextBlock _statusLine = new() { FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    private string? _selectedInstanceId;

    public ManagerWindow(AppHost host)
    {
        _host = host;
        Title = "WidgetDesk Manager";
        Width = 760;
        Height = 680;
        MinWidth = 600;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(246, 247, 249));

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var title = new TextBlock
        {
            Text = "WidgetDesk",
            FontSize = 28,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(title, 0);
        root.Children.Add(title);

        var topBar = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };

        var commands = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        commands.Children.Add(MakeButton("Toggle edit mode", () => { _host.ToggleEditMode(); return Task.CompletedTask; }));
        commands.Children.Add(MakeButton("Reload layout", () => _host.ReloadLayoutAsync()));
        commands.Children.Add(MakeButton("Glass theme", () => _host.SwitchThemeAsync("macos-glass")));
        commands.Children.Add(MakeButton("Solid theme", () => _host.SwitchThemeAsync("minimal-solid")));
        commands.Children.Add(MakeButton("Open config", () => { _host.OpenConfigFolder(); return Task.CompletedTask; }));
        commands.Children.Add(MakeButton("Refresh", () => RefreshWidgetList()));
        topBar.Children.Add(commands);

        var addPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        addPanel.Children.Add(new TextBlock { Text = "Add widget: ", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6) });
        _addType.Items.Add("core.clock");
        _addType.Items.Add("core.performance");
        _addType.Items.Add("core.launcher");
        _addType.Items.Add("core.weather");
        _addType.Items.Add("core.calendar");
        _addType.SelectedIndex = 0;
        _addType.Width = 130;
        _addType.Margin = new Thickness(0, 0, 6, 6);
        addPanel.Children.Add(_addType);

        _addRenderer.Items.Add("wpf");
        _addRenderer.Items.Add("webview2");
        _addRenderer.SelectedIndex = 0;
        _addRenderer.Width = 100;
        _addRenderer.Margin = new Thickness(0, 0, 6, 6);
        addPanel.Children.Add(_addRenderer);

        var addBtn = new Button
        {
            Content = "Add",
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(12, 7, 12, 7),
            MinWidth = 80
        };
        addBtn.Click += async (_, _) =>
        {
            try
            {
                addBtn.IsEnabled = false;
                var widgetType = (string)_addType.SelectedItem;
                var renderer = (string)_addRenderer.SelectedItem;
                var previewId = GenerateUniqueInstanceId(widgetType);
                var instanceId = await _host.AddWidgetInstanceAsync(widgetType, renderer);
                SetStatus($"Added '{instanceId}'.");
                await RefreshWidgetList(instanceId);
            }
            catch (Exception ex)
            {
                ShowManagerError("Add failed", ex);
            }
            finally
            {
                addBtn.IsEnabled = true;
            }
        };
        addPanel.Children.Add(addBtn);
        topBar.Children.Add(addPanel);

        Grid.SetRow(topBar, 1);
        root.Children.Add(topBar);

        _grid.AutoGenerateColumns = false;
        _grid.IsReadOnly = true;
        _grid.SelectionMode = DataGridSelectionMode.Single;
        _grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        _grid.Margin = new Thickness(0, 0, 0, 8);
        _grid.Columns.Add(new DataGridTextColumn { Header = "InstanceId", Binding = new Binding("InstanceId"), Width = 120 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Type", Binding = new Binding("WidgetType"), Width = 100 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Renderer", Binding = new Binding("Renderer"), Width = 80 });
        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Enabled", Binding = new Binding("Enabled"), Width = 70 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Interaction", Binding = new Binding("InteractionMode"), Width = 90 });
        _grid.Columns.Add(new DataGridTextColumn
        {
            Header = "Bounds",
            Binding = new Binding("Bounds") { Converter = new BoundsConverter() },
            Width = 130
        });
        _grid.SelectionChanged += OnGridSelectionChanged;
        Grid.SetRow(_grid, 2);
        root.Children.Add(_grid);

        var editPanel = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Background = Brushes.White,
            Margin = new Thickness(0, 0, 0, 8)
        };
        var editStack = new StackPanel();
        editStack.Children.Add(new TextBlock { Text = "Edit Widget", FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(0, 0, 0, 8) });

        editStack.Children.Add(_editEnabled);

        var posPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        posPanel.Children.Add(new TextBlock { Text = "X:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 6) });
        posPanel.Children.Add(_editX);
        posPanel.Children.Add(new TextBlock { Text = "Y:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 6) });
        posPanel.Children.Add(_editY);
        posPanel.Children.Add(new TextBlock { Text = "W:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 6) });
        posPanel.Children.Add(_editW);
        posPanel.Children.Add(new TextBlock { Text = "H:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 6) });
        posPanel.Children.Add(_editH);
        editStack.Children.Add(posPanel);

        _editMode.Items.Add("Passive");
        _editMode.Items.Add("Interactive");
        var modePanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        modePanel.Children.Add(new TextBlock { Text = "Interaction:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        modePanel.Children.Add(_editMode);
        editStack.Children.Add(modePanel);

        editStack.Children.Add(_editLocked);
        editStack.Children.Add(new TextBlock { Text = "Settings (JSON):", Margin = new Thickness(0, 0, 0, 4) });
        editStack.Children.Add(_editSettings);

        var editBtns = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        editBtns.Children.Add(_applyLayoutBtn);
        editBtns.Children.Add(_applySettingsBtn);
        editBtns.Children.Add(_deleteBtn);
        editStack.Children.Add(editBtns);

        editPanel.Child = editStack;
        Grid.SetRow(editPanel, 3);
        root.Children.Add(editPanel);

        _status.Visibility = Visibility.Collapsed;
        _status.FontFamily = new FontFamily("Consolas");
        _status.FontSize = 13;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Background = Brushes.White;
        _status.Padding = new Thickness(14);

        var bottomPanel = new StackPanel();
        bottomPanel.Children.Add(_statusLine);
        bottomPanel.Children.Add(_status);
        Grid.SetRow(bottomPanel, 4);
        root.Children.Add(bottomPanel);

        Content = root;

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
                SetStatus("Layout applied.");
                await RefreshWidgetList(_selectedInstanceId);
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
                SetStatus("Settings applied.");
                await RefreshWidgetList(_selectedInstanceId);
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
                SetStatus($"Deleted '{deletedId}'.");
                await RefreshWidgetList(null);
            }
            catch (Exception ex)
            {
                ShowManagerError("Delete failed", ex);
            }
            finally
            {
                _deleteBtn.IsEnabled = true;
            }
        };

        Loaded += async (_, _) => await RefreshWidgetList();
    }

    private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_grid.SelectedItem is LayoutWidgetItem item)
        {
            _selectedInstanceId = item.InstanceId;
            PopulateEditForm(item);
        }
        else
        {
            _selectedInstanceId = null;
            ClearEditForm();
        }
    }

    /// <summary>Generates a unique instance ID for the given widget type by examining the current layout.</summary>
    private string GenerateUniqueInstanceId(string widgetType)
    {
        return _host.GenerateUniqueInstanceId(widgetType);
    }

    /// <summary>Refreshes the widget list and attempts to select the preferred instance (or clears if it no longer exists).</summary>
    private async Task RefreshWidgetList(string? preferredInstanceId = null)
    {
        try
        {
            var items = _host.GetLayoutItems();
            _grid.ItemsSource = null;
            _grid.ItemsSource = items;

            var widgets = string.Join(Environment.NewLine, _host.CurrentWidgets.Select(w =>
                $"  {w.InstanceId} | {w.WidgetType} | {w.Renderer} | {w.Bounds.X:0},{w.Bounds.Y:0} {w.Bounds.Width:0}x{w.Bounds.Height:0} | {w.InteractionMode}"));
            _statusLine.Text = $"""
Runtime: edit={_host.IsEditMode}  theme={_host.CurrentThemeId}
Widgets ({_host.CurrentWidgets.Count} running):
{widgets}
""";
            SelectInstanceOrClear(preferredInstanceId);
        }
        catch (Exception ex)
        {
            ShowManagerError("Refresh failed", ex);
        }
    }

    /// <summary>Attempts to select the given instance in the grid, or clears selection if the instance no longer exists.</summary>
    private void SelectInstanceOrClear(string? preferredInstanceId)
    {
        if (preferredInstanceId is not null)
        {
            var match = _grid.Items.OfType<LayoutWidgetItem>().FirstOrDefault(i => i.InstanceId == preferredInstanceId);
            if (match is not null)
            {
                _grid.SelectedItem = match;
                _selectedInstanceId = match.InstanceId;
                PopulateEditForm(match);
                return;
            }
        }

        // preferred ID not found or not provided; clear selection.
        _selectedInstanceId = null;
        _grid.SelectedItem = null;
        ClearEditForm();
    }

    /// <summary>Shows an error in the status area. Does not throw or crash.</summary>
    private void ShowManagerError(string message, Exception? exception = null)
    {
        var text = $"Error: {message}";
        if (exception is not null)
        {
            text += $" ¡ª {exception.GetType().Name}: {exception.Message}";
            // Log to crash file for diagnostics, but do not crash the window.
            _ = AppCrashLog.WriteAsync(exception);
        }

        SetStatus(text);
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
                SetStatus($"'{text}' completed.");
                await RefreshWidgetList(_selectedInstanceId);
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

    private void SetStatus(string message)
    {
        _status.Text = message;
        _status.Visibility = Visibility.Visible;
    }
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