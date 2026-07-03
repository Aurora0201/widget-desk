using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WidgetDesk.App;

public sealed class ManagerWindow : Window
{
    private readonly AppHost _host;
    private readonly TextBlock _status = new();
    private readonly WebView2 _overviewWeb = new();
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
        Background = Brush("#F4F6F8");

        _editMode.Items.Add("Passive");
        _editMode.Items.Add("Interactive");

        Resources.Add(typeof(Button), BuildButtonStyle());
        Resources.Add(typeof(TabControl), BuildTabControlStyle());
        Resources.Add(typeof(TabItem), BuildTabItemStyle());
        Resources.Add(typeof(ListBox), BuildListBoxStyle());
        Resources.Add(typeof(ListBoxItem), BuildListBoxItemStyle());

        var root = new DockPanel { Margin = new Thickness(22) };
        DockPanel.SetDock(_status, Dock.Bottom);
        var header = BuildHeader();
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        _status.Visibility = Visibility.Collapsed;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Background = Brush("#FFF7EA");
        _status.Foreground = Brush("#5F3B00");
        _status.Padding = new Thickness(12, 10, 12, 10);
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
        var panel = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = "WidgetDesk Manager", FontSize = 28, FontWeight = FontWeights.Bold, Foreground = Brush("#111827") });
        title.Children.Add(new TextBlock { Text = "Manage skin packages, desktop widgets, package themes, and diagnostics.", Foreground = Brush("#586170"), Margin = new Thickness(0, 3, 0, 0) });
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
        _overviewWeb.Margin = new Thickness(0, 14, 0, 0);
        _overviewWeb.DefaultBackgroundColor = System.Drawing.Color.FromArgb(0, 244, 246, 248);
        _overviewWeb.HorizontalAlignment = HorizontalAlignment.Stretch;
        _overviewWeb.VerticalAlignment = VerticalAlignment.Stretch;
        return _overviewWeb;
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
        stack.Children.Add(SectionTitle("Package Themes"));
        stack.Children.Add(new TextBlock { Text = "Theme changes use ThemeEngine and apply inside the owning package.", Foreground = Brush("#586170"), Margin = new Thickness(0, 0, 0, 10) });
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
            var themePackages = ManagerPresentation.BuildThemePackages(_host.GetInstalledThemeIds(), _host.CurrentThemeId, definitions);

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
            await UpdateOverviewAsync(rows, cards, themePackages);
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

    private async Task UpdateOverviewAsync(
        IReadOnlyList<ManagerDesktopWidgetRow> rows,
        IReadOnlyList<ManagerWidgetCard> cards,
        IReadOnlyList<ManagerThemePackage> themePackages)
    {
        await EnsureOverviewWebAsync();
        _overviewWeb.NavigateToString(BuildOverviewHtml(rows, cards, themePackages));
    }

    private async Task EnsureOverviewWebAsync()
    {
        if (_overviewWeb.CoreWebView2 is not null)
        {
            return;
        }

        await _overviewWeb.EnsureCoreWebView2Async();
        var core = _overviewWeb.CoreWebView2;
        if (core is null)
        {
            return;
        }

        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = true;
        core.WebMessageReceived += OnOverviewWebMessageReceived;
    }

    private async void OnOverviewWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var root = document.RootElement;
            var action = root.TryGetProperty("action", out var actionElement) ? actionElement.GetString() : "";
            switch (action)
            {
                case "toggleEdit":
                    _host.ToggleEditMode();
                    SetStatus("Edit mode toggled.");
                    break;
                case "reloadLayout":
                    await _host.ReloadLayoutAsync();
                    SetStatus("Desktop widgets reloaded.");
                    break;
                case "openConfig":
                    _host.OpenConfigFolder();
                    SetStatus("Config folder opened.");
                    break;
                case "switchTheme":
                    var themeId = root.TryGetProperty("themeId", out var themeElement) ? themeElement.GetString() : "";
                    if (!string.IsNullOrWhiteSpace(themeId))
                    {
                        await _host.SwitchThemeAsync(themeId);
                        SetStatus($"Applied {ManagerPresentation.GetThemeName(themeId)}.");
                    }
                    break;
            }

            await RefreshManagerAsync(_selectedInstanceId);
        }
        catch (Exception ex)
        {
            ShowManagerError("Overview action failed", ex);
        }
    }

    private string BuildOverviewHtml(
        IReadOnlyList<ManagerDesktopWidgetRow> rows,
        IReadOnlyList<ManagerWidgetCard> cards,
        IReadOnlyList<ManagerThemePackage> themePackages)
    {
        var webCount = rows.Count(row => row.Source.Renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase));
        var state = new
        {
            editMode = _host.IsEditMode ? "On" : "Off",
            currentThemeName = ManagerPresentation.GetThemeName(_host.CurrentThemeId),
            desktopWidgets = rows.Count,
            webWidgets = webCount,
            availableWidgets = cards.Count,
            packages = themePackages.Select(package => new
            {
                packageId = package.PackageId,
                packageName = package.PackageName,
                description = package.Description,
                widgetCount = package.WidgetCount,
                themes = package.Themes.Select(theme => new
                {
                    themeId = theme.ThemeId,
                    name = theme.Name,
                    description = theme.Description,
                    accent = theme.Accent,
                    isCurrent = theme.IsCurrent
                })
            })
        };
        var json = JsonSerializer.Serialize(state, new JsonSerializerOptions
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

        return $$"""
<!doctype html>
<html>
<head>
  <meta charset="utf-8" />
  <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'">
  <style>
    :root {
      color-scheme: light;
      --bg: #f4f6f8;
      --panel: #ffffff;
      --panel-2: #f8fafc;
      --line: #dbe3ec;
      --line-strong: #b8c5d4;
      --ink: #111827;
      --muted: #526173;
      --soft: #eef3f7;
      --accent: #116d6e;
      --accent-ink: #0b4a4b;
      --blue: #7aa2ff;
    }
    * { box-sizing: border-box; }
    html, body {
      margin: 0;
      width: 100%;
      min-height: 100%;
      background: var(--bg);
      color: var(--ink);
      font-family: "Segoe UI Variable", "Segoe UI", system-ui, sans-serif;
      font-size: 14px;
    }
    body { overflow: auto; }
    .page { padding: 2px 0 24px; }
    .headline {
      display: flex;
      align-items: flex-end;
      justify-content: space-between;
      gap: 16px;
      margin: 0 0 12px;
    }
    h1, h2, h3, p { margin: 0; }
    h1 { font-size: 22px; line-height: 1.15; letter-spacing: 0; }
    .lede { color: var(--muted); margin-top: 6px; max-width: 760px; line-height: 1.45; }
    .status-pill {
      flex: 0 0 auto;
      border: 1px solid var(--line);
      background: var(--panel);
      color: var(--accent-ink);
      border-radius: 999px;
      padding: 7px 12px;
      font-weight: 700;
      white-space: nowrap;
    }
    .package {
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: 12px;
      overflow: hidden;
      margin-bottom: 14px;
    }
    .package-head {
      display: grid;
      grid-template-columns: minmax(0, 1fr) auto;
      gap: 12px;
      align-items: center;
      padding: 17px 18px 12px;
      border-bottom: 1px solid var(--line);
      background: linear-gradient(180deg, #ffffff 0%, #fbfcfe 100%);
    }
    .package-title { font-size: 20px; font-weight: 800; line-height: 1.2; }
    .package-meta { margin-top: 4px; color: var(--muted); font-weight: 600; }
    .count {
      background: var(--soft);
      border-radius: 999px;
      padding: 7px 11px;
      color: #334155;
      font-size: 12px;
      font-weight: 800;
    }
    .theme-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 10px;
      padding: 12px 16px 16px;
    }
    .theme {
      min-height: 132px;
      border: 1px solid var(--line);
      border-radius: 10px;
      background: var(--panel-2);
      padding: 13px;
      display: grid;
      grid-template-rows: auto auto 1fr auto;
      gap: 8px;
    }
    .theme.current {
      background: #f0f8f8;
      border-color: var(--accent);
    }
    .swatch {
      width: 36px;
      height: 18px;
      border-radius: 6px;
      border: 1px solid rgba(0,0,0,.08);
    }
    .theme-name { font-size: 16px; font-weight: 800; line-height: 1.2; }
    .theme-desc { color: var(--muted); line-height: 1.35; font-weight: 600; }
    button {
      width: 100%;
      border: 1px solid var(--line-strong);
      border-radius: 8px;
      background: #fff;
      color: var(--ink);
      min-height: 34px;
      font: inherit;
      font-weight: 800;
      cursor: pointer;
    }
    button:hover { background: #f1f5f9; border-color: #91a2b6; }
    button:focus-visible { outline: 2px solid var(--accent); outline-offset: 2px; }
    button[disabled] {
      cursor: default;
      color: #718096;
      background: #f5f8fb;
      border-color: #dbe3ec;
    }
    .lower {
      display: grid;
      grid-template-columns: minmax(0, 1fr) 280px;
      gap: 14px;
      align-items: start;
    }
    .panel {
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: 12px;
      padding: 16px;
    }
    .panel h2 { font-size: 17px; line-height: 1.2; }
    .metrics {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(118px, 1fr));
      gap: 9px;
      margin-top: 12px;
    }
    .metric {
      min-height: 72px;
      border: 1px solid var(--line);
      border-radius: 9px;
      background: var(--panel-2);
      padding: 10px 11px;
    }
    .metric strong { display: block; font-size: 18px; line-height: 1.15; }
    .metric span { display: block; color: var(--muted); margin-top: 5px; font-size: 12px; font-weight: 700; }
    .actions {
      display: grid;
      gap: 8px;
      margin-top: 12px;
    }
    @media (max-width: 760px) {
      .headline, .package-head { display: block; }
      .status-pill, .count { display: inline-block; margin-top: 10px; }
      .lower { grid-template-columns: 1fr; }
    }
  </style>
</head>
<body>
  <main class="page">
    <section class="headline">
      <div>
        <h1>Installed Skin Packages</h1>
        <p class="lede">Packages own their themes. Choose a skin inside its package first; widget and layout operations stay secondary.</p>
      </div>
      <div class="status-pill">Current: <span id="currentTheme"></span></div>
    </section>
    <section id="packages"></section>
    <section class="lower">
      <div class="panel">
        <h2>Runtime Status</h2>
        <p class="lede">Check what is running before changing layout or entering edit mode.</p>
        <div class="metrics" id="metrics"></div>
      </div>
      <aside class="panel">
        <h2>Common Actions</h2>
        <div class="actions">
          <button data-action="toggleEdit">Toggle edit mode</button>
          <button data-action="reloadLayout">Reload desktop widgets</button>
          <button data-action="openConfig">Open config folder</button>
        </div>
      </aside>
    </section>
  </main>
  <script>
    const state = {{json}};
    const post = (payload) => chrome.webview.postMessage(payload);
    document.getElementById('currentTheme').textContent = state.currentThemeName;
    document.getElementById('packages').innerHTML = state.packages.map(pkg => `
      <article class="package">
        <header class="package-head">
          <div>
            <div class="package-title">${pkg.packageName}</div>
            <div class="package-meta">${pkg.widgetCount} widgets · ${pkg.description}</div>
          </div>
          <div class="count">${pkg.themes.length} skins</div>
        </header>
        <div class="theme-grid">
          ${pkg.themes.map(theme => `
            <section class="theme ${theme.isCurrent ? 'current' : ''}">
              <div class="swatch" style="background:${theme.accent}"></div>
              <div class="theme-name">${theme.name}</div>
              <p class="theme-desc">${theme.description}</p>
              <button ${theme.isCurrent ? 'disabled' : ''} data-action="switchTheme" data-theme-id="${theme.themeId}">
                ${theme.isCurrent ? 'In use' : 'Apply'}
              </button>
            </section>
          `).join('')}
        </div>
      </article>
    `).join('');
    const metrics = [
      ['Edit mode', state.editMode],
      ['Desktop widgets', state.desktopWidgets],
      ['Web widgets', state.webWidgets],
      ['Available widgets', state.availableWidgets],
      ['Data status', 'Running']
    ];
    document.getElementById('metrics').innerHTML = metrics.map(([label, value]) => `
      <div class="metric"><strong>${value}</strong><span>${label}</span></div>
    `).join('');
    document.addEventListener('click', (event) => {
      const button = event.target.closest('button[data-action]');
      if (!button || button.disabled) return;
      post({ action: button.dataset.action, themeId: button.dataset.themeId || null });
    });
  </script>
</body>
</html>
""";
    }

    private UIElement BuildMetric(string label, string value)
    {
        var border = new Border
        {
            Width = 138,
            MinHeight = 70,
            Background = Brush("#F7F9FC"),
            BorderBrush = Brush("#E2E8F0"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 10, 10)
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = value, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brush("#111827"), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Brush("#586170"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        border.Child = stack;
        return border;
    }

    private UIElement BuildThemePackageCard(ManagerThemePackage package)
    {
        var border = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brush("#DDE3EA"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 12)
        };

        var root = new StackPanel();
        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 12) };
        var count = new Border
        {
            Background = Brush("#EEF3F7"),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 4, 10, 5),
            Child = new TextBlock { Text = $"{package.Themes.Count} skins", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brush("#334155") }
        };
        DockPanel.SetDock(count, Dock.Right);
        header.Children.Add(count);

        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = package.PackageName, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brush("#111827") });
        title.Children.Add(new TextBlock { Text = $"{package.WidgetCount} widgets · {package.Description}", Foreground = Brush("#586170"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 14, 0) });
        header.Children.Add(title);
        root.Children.Add(header);

        var themes = new WrapPanel();
        foreach (var theme in package.Themes)
        {
            themes.Children.Add(BuildPackageThemeTile(theme));
        }
        root.Children.Add(themes);

        border.Child = root;
        return border;
    }

    private UIElement BuildPackageThemeTile(ManagerPackageTheme theme)
    {
        var border = new Border
        {
            Width = 244,
            MinHeight = 112,
            Background = theme.IsCurrent ? Brush("#F1F7F7") : Brush("#FAFBFC"),
            BorderBrush = theme.IsCurrent ? Brush("#116D6E") : Brush("#E2E8F0"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 10, 10)
        };

        var stack = new StackPanel();
        var swatch = new Border
        {
            Width = 34,
            Height = 18,
            CornerRadius = new CornerRadius(5),
            Background = Brush(theme.Accent),
            Margin = new Thickness(0, 0, 0, 10)
        };
        stack.Children.Add(swatch);
        stack.Children.Add(new TextBlock { Text = theme.Name, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brush("#111827") });
        stack.Children.Add(new TextBlock { Text = theme.Description, TextWrapping = TextWrapping.Wrap, Foreground = Brush("#586170"), FontSize = 12, Margin = new Thickness(0, 4, 0, 10) });

        var action = SmallButton(theme.IsCurrent ? "In use" : "Apply", () => _host.SwitchThemeAsync(theme.ThemeId));
        action.IsEnabled = !theme.IsCurrent;
        stack.Children.Add(action);

        border.Child = stack;
        return border;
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

    private static Style BuildButtonStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#111827")));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FFFFFF")));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#CBD5E1")));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 7, 12, 7)));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 34.0));
        style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 92.0));
        style.Setters.Add(new Setter(Control.TemplateProperty, RoundedButtonTemplate()));

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#F1F5F9")));
        hover.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#94A3B8")));
        style.Triggers.Add(hover);

        var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#E2E8F0")));
        style.Triggers.Add(pressed);

        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#94A3B8")));
        disabled.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#F8FAFC")));
        disabled.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#E2E8F0")));
        style.Triggers.Add(disabled);

        return style;
    }

    private static ControlTemplate RoundedButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "ButtonChrome";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.AppendChild(content);

        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    private static Style BuildTabControlStyle()
    {
        var style = new Style(typeof(TabControl));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        return style;
    }

    private static Style BuildTabItemStyle()
    {
        var style = new Style(typeof(TabItem));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#475569")));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 8, 12, 8)));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
        style.Setters.Add(new Setter(Control.TemplateProperty, TabItemTemplate()));

        var selected = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0F172A")));
        selected.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FFFFFF")));
        selected.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#CBD5E1")));
        style.Triggers.Add(selected);

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0F172A")));
        hover.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#EEF3F7")));
        style.Triggers.Add(hover);

        return style;
    }

    private static ControlTemplate TabItemTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.MarginProperty, new Thickness(0, 0, 6, 0));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.AppendChild(content);

        return new ControlTemplate(typeof(TabItem)) { VisualTree = border };
    }

    private static Style BuildListBoxStyle()
    {
        var style = new Style(typeof(ListBox));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        return style;
    }

    private static Style BuildListBoxItemStyle()
    {
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        style.Setters.Add(new Setter(Control.TemplateProperty, ListBoxItemTemplate()));

        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#116D6E")));
        style.Triggers.Add(selected);

        return style;
    }

    private static ControlTemplate ListBoxItemTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        border.AppendChild(content);

        return new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };
    }

    private static SolidColorBrush Brush(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    }

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontWeight = FontWeights.SemiBold,
        Foreground = Brush("#111827"),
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
