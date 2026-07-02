using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using WpfBrush = System.Windows.Media.Brush;

namespace WidgetDesk.App;

public interface IWidgetRenderer : IAsyncDisposable
{
    FrameworkElement View { get; }
    Task InitializeAsync();
    Task ApplyThemeAsync(ResolvedTheme theme);
    Task UpdateSettingsAsync(JsonObject settings);
    Task OnEditModeChangedAsync(bool isEditMode);
}

public abstract class WpfWidgetRendererBase : IWidgetRenderer
{
    protected readonly WidgetRuntimeContext Context;
    protected readonly Border Root = new();
    private readonly List<IDataSubscription> _subscriptions = [];

    protected WpfWidgetRendererBase(WidgetRuntimeContext context)
    {
        Context = context;
        View = Root;
        Root.Padding = new Thickness(20);
        Root.BorderThickness = new Thickness(1);
        Root.SetResourceReference(Border.BackgroundProperty, "WidgetDesk.CardBackground");
        Root.SetResourceReference(Border.BorderBrushProperty, "WidgetDesk.CardBorder");
        Root.SetResourceReference(Border.CornerRadiusProperty, "WidgetDesk.CardRadius");
    }

    public FrameworkElement View { get; }

    public virtual Task InitializeAsync()
    {
        Build();
        return Task.CompletedTask;
    }

    public virtual Task ApplyThemeAsync(ResolvedTheme theme)
    {
        return Task.CompletedTask;
    }

    public virtual Task UpdateSettingsAsync(JsonObject settings)
    {
        Context.Instance.Settings = settings;
        Build();
        return Task.CompletedTask;
    }

    public virtual Task OnEditModeChangedAsync(bool isEditMode) => Task.CompletedTask;

    protected abstract void Build();

    protected void Subscribe(string key, JsonObject parameters, Action<DataSnapshot> onSnapshot)
    {
        _subscriptions.Add(Context.DataHub.Subscribe(key, parameters, onSnapshot));
    }

    protected static TextBlock Text(string text, double size, FontWeight? weight = null, WpfBrush? brush = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight ?? FontWeights.Normal,
        Foreground = brush ?? Brushes.White,
        TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    protected static T Detach<T>(T element) where T : FrameworkElement
    {
        switch (element.Parent)
        {
            case Panel panel:
                panel.Children.Remove(element);
                break;
            case Decorator decorator when ReferenceEquals(decorator.Child, element):
                decorator.Child = null;
                break;
            case ContentControl contentControl when ReferenceEquals(contentControl.Content, element):
                contentControl.Content = null;
                break;
        }

        return element;
    }

    public virtual ValueTask DisposeAsync()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
        return ValueTask.CompletedTask;
    }
}

public sealed class ClockRenderer : WpfWidgetRendererBase
{
    private readonly TextBlock _time = Text("--:--", 48, FontWeights.Bold);
    private readonly TextBlock _date = Text("", 14);
    private bool _subscribed;

    public ClockRenderer(WidgetRuntimeContext context) : base(context)
    {
    }

    protected override void Build()
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _time.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextPrimary");
        _date.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextSecondary");
        stack.Children.Add(Detach(_time));
        stack.Children.Add(Detach(_date));
        Root.Child = stack;

        if (!_subscribed)
        {
            _subscribed = true;
            Subscribe("time.now", new JsonObject(), snapshot =>
            {
                var value = JsonSerializer.Serialize(snapshot.Value);
                using var doc = JsonDocument.Parse(value);
                _time.Text = Context.Instance.Settings.GetBool("showSeconds", true)
                    ? doc.RootElement.GetProperty("time").GetString()
                    : doc.RootElement.GetProperty("hourMinute").GetString();
                _date.Text = DateTime.Now.ToString("dddd, MMM d");
            });
        }
    }

    public override Task UpdateSettingsAsync(JsonObject settings)
    {
        Context.Instance.Settings = settings;
        return Task.CompletedTask;
    }
}

public sealed class PerformanceRenderer : WpfWidgetRendererBase
{
    private readonly TextBlock _title = Text("Performance", 16, FontWeights.SemiBold);
    private readonly TextBlock _body = Text("Waiting for DataHub", 24, FontWeights.Bold);
    private bool _subscribed;

    public PerformanceRenderer(WidgetRuntimeContext context) : base(context)
    {
    }

    protected override void Build()
    {
        var stack = new StackPanel();
        _title.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextSecondary");
        _body.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextPrimary");
        stack.Children.Add(Detach(_title));
        stack.Children.Add(Detach(_body));
        Root.Child = stack;

        if (!_subscribed)
        {
            _subscribed = true;
            Subscribe("system.performance", new JsonObject(), snapshot =>
            {
                var value = JsonSerializer.Serialize(snapshot.Value);
                using var doc = JsonDocument.Parse(value);
                _body.Text = $"CPU {doc.RootElement.GetProperty("cpu").GetInt32()}%\nRAM {doc.RootElement.GetProperty("memoryMb").GetDouble():0.0} MB\nNET {doc.RootElement.GetProperty("network").GetString()}";
            });
        }
    }

    public override Task UpdateSettingsAsync(JsonObject settings)
    {
        Context.Instance.Settings = settings;
        _title.Text = settings.GetString("label", "Performance");
        return Task.CompletedTask;
    }
}

public sealed class LauncherRenderer : WpfWidgetRendererBase
{
    public LauncherRenderer(WidgetRuntimeContext context) : base(context)
    {
    }

    protected override void Build()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var items = Context.Instance.Settings.GetString("items", "notepad|calc|explorer").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var item in items)
        {
            var button = new Button
            {
                Content = item,
                MinWidth = 82,
                Height = 44,
                Margin = new Thickness(4, 0, 4, 0),
                Padding = new Thickness(12, 0, 12, 0)
            };
            button.Click += async (_, _) => await Context.ActionService.ExecuteAsync("launcher.open", new JsonObject { ["appId"] = item });
            panel.Children.Add(button);
        }

        Root.Child = panel;
    }
}

public sealed class CalendarRenderer : WpfWidgetRendererBase
{
    private readonly UniformGrid _days = new() { Columns = 7 };

    public CalendarRenderer(WidgetRuntimeContext context) : base(context)
    {
    }

    protected override void Build()
    {
        var root = new DockPanel();
        var title = Text(DateTime.Today.ToString("MMMM yyyy"), 22, FontWeights.Bold);
        title.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextPrimary");
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);

        _days.Children.Clear();
        var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var offset = (int)first.DayOfWeek;
        for (var i = 0; i < offset; i++)
        {
            _days.Children.Add(new Border());
        }

        for (var day = 1; day <= DateTime.DaysInMonth(first.Year, first.Month); day++)
        {
            var block = Text(day.ToString(), 14, day == DateTime.Today.Day ? FontWeights.Bold : FontWeights.Normal);
            block.HorizontalAlignment = HorizontalAlignment.Center;
            block.VerticalAlignment = VerticalAlignment.Center;
            block.SetResourceReference(TextBlock.ForegroundProperty, day == DateTime.Today.Day ? "WidgetDesk.Accent" : "WidgetDesk.TextPrimary");
            _days.Children.Add(new Border { Child = block, Height = 34 });
        }

        root.Children.Add(Detach(_days));
        Root.Child = root;
    }

    public override Task UpdateSettingsAsync(JsonObject settings)
    {
        Context.Instance.Settings = settings;
        return Task.CompletedTask;
    }
}

public sealed class MissingWidgetRenderer : WpfWidgetRendererBase
{
    public MissingWidgetRenderer(WidgetRuntimeContext context) : base(context)
    {
    }

    protected override void Build()
    {
        var title = Text($"Missing widget\n{Context.Instance.WidgetType}", 18, FontWeights.Bold);
        title.SetResourceReference(TextBlock.ForegroundProperty, "WidgetDesk.TextPrimary");
        Root.Child = title;
    }
}

public sealed class WebView2WidgetRenderer : IWidgetRenderer
{
    private readonly WidgetRuntimeContext _context;
    private readonly WebView2 _webView = new();
    private readonly Dictionary<string, IDataSubscription> _subscriptions = new(StringComparer.OrdinalIgnoreCase);
    private bool _ready;

    public WebView2WidgetRenderer(WidgetRuntimeContext context)
    {
        _context = context;
        View = _webView;
    }

    public FrameworkElement View { get; }

    public async Task InitializeAsync()
    {
        await _webView.EnsureCoreWebView2Async();
        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
        _webView.CoreWebView2.NavigationStarting += OnNavigationStarting;
        _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;

        var entry = _context.ConfigStore.ResolveWebWidgetEntry(_context.Instance.WidgetType);
        if (string.IsNullOrWhiteSpace(entry))
        {
            _webView.NavigateToString("<html><body>Missing Web Widget</body></html>");
            return;
        }

        _webView.Source = new Uri(entry);
    }

    public async Task ApplyThemeAsync(ResolvedTheme theme)
    {
        await PostEventAsync("theme.changed", new
        {
            tokens = theme.Tokens,
            cssVariables = _context.ThemeEngine.ToCssVariables()
        });
    }

    public Task UpdateSettingsAsync(JsonObject settings)
    {
        _context.Instance.Settings = settings;
        return PostEventAsync("settings.changed", new { settings });
    }

    public Task OnEditModeChangedAsync(bool isEditMode)
    {
        return PostEventAsync("editMode.changed", new { isEditMode });
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!e.Uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            e.Cancel = true;
        }
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var document = JsonDocument.Parse(e.WebMessageAsJson);
        var root = document.RootElement;
        if (root.TryGetProperty("type", out var type) && type.GetString() == "ready")
        {
            _ready = true;
            await PostEventAsync("theme.changed", new { tokens = _context.ThemeEngine.Current.Tokens, cssVariables = _context.ThemeEngine.ToCssVariables() });
            return;
        }

        if (!root.TryGetProperty("type", out type) || type.GetString() != "invoke")
        {
            return;
        }

        var id = root.GetProperty("id").GetString() ?? "";
        var method = root.GetProperty("method").GetString() ?? "";
        try
        {
            object result = method switch
            {
                "settings.get" => _context.Instance.Settings,
                "theme.get" => new { tokens = _context.ThemeEngine.Current.Tokens, cssVariables = _context.ThemeEngine.ToCssVariables() },
                "data.subscribe" => SubscribeFromWeb(root.GetProperty("params")),
                "action.execute" => await ExecuteActionFromWebAsync(root.GetProperty("params")),
                _ => throw new InvalidOperationException("UnknownMethod")
            };
            await PostResponseAsync(id, true, result, null);
        }
        catch (Exception ex)
        {
            await PostResponseAsync(id, false, null, new { code = ex.GetType().Name, message = ex.Message });
        }
    }

    private object SubscribeFromWeb(JsonElement parametersElement)
    {
        var key = parametersElement.GetProperty("key").GetString() ?? "";
        if (_context.Definition is not null && !_context.Definition.RequiredDataKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException($"Missing permission for data key: {key}");
        }

        var parameters = new JsonObject();
        if (parametersElement.TryGetProperty("parameters", out var rawParameters))
        {
            foreach (var property in rawParameters.EnumerateObject())
            {
                parameters[property.Name] = property.Value.ValueKind switch
                {
                    JsonValueKind.String => property.Value.GetString(),
                    JsonValueKind.Number => property.Value.GetDouble(),
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    _ => property.Value.ToString()
                };
            }
        }

        _subscriptions[key]?.Dispose();
        _subscriptions[key] = _context.DataHub.Subscribe(key, parameters, snapshot =>
        {
            _ = PostEventAsync("data.changed", new { key, snapshot });
        });
        return new { subscribed = true };
    }

    private async Task<object> ExecuteActionFromWebAsync(JsonElement parametersElement)
    {
        var action = parametersElement.GetProperty("action").GetString() ?? "";
        if (_context.Definition is not null && !_context.Definition.Permissions.Contains($"action.{action}", StringComparer.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException($"Missing permission for action: {action}");
        }

        var parameters = new JsonObject();
        if (parametersElement.TryGetProperty("parameters", out var rawParameters))
        {
            foreach (var property in rawParameters.EnumerateObject())
            {
                parameters[property.Name] = property.Value.ToString();
            }
        }

        await _context.ActionService.ExecuteAsync(action, parameters);
        return new { executed = true };
    }

    private Task PostEventAsync(string eventName, object payload)
    {
        if (_webView.CoreWebView2 is null)
        {
            return Task.CompletedTask;
        }

        var json = JsonSerializer.Serialize(new { type = "event", @event = eventName, payload });
        _webView.CoreWebView2.PostWebMessageAsJson(json);
        return Task.CompletedTask;
    }

    private Task PostResponseAsync(string id, bool ok, object? result, object? error)
    {
        if (_webView.CoreWebView2 is null || !_ready && id.Length == 0)
        {
            return Task.CompletedTask;
        }

        var json = JsonSerializer.Serialize(new { id, type = "response", ok, result, error });
        _webView.CoreWebView2.PostWebMessageAsJson(json);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        foreach (var subscription in _subscriptions.Values)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
        _webView.Dispose();
        return ValueTask.CompletedTask;
    }
}
