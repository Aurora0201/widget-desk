using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WpfBrush = System.Windows.Media.Brush;

namespace WidgetDesk.App;

public sealed class ThemeEngine
{
    private readonly ConfigStore _configStore;
    private ResolvedTheme _theme;

    public ThemeEngine(ConfigStore configStore)
    {
        _configStore = configStore;
        _theme = configStore.LoadTheme(configStore.AppSettings.Theme);
    }

    public event Action<ResolvedTheme>? ThemeChanged;

    public ResolvedTheme Current => _theme;

    public void Reload()
    {
        _theme = _configStore.LoadTheme(_configStore.AppSettings.Theme);
        ApplyToApplicationResources();
        ThemeChanged?.Invoke(_theme);
    }

    public void ApplyToApplicationResources()
    {
        if (Application.Current is null)
        {
            return;
        }

        var resources = Application.Current.Resources;
        resources["WidgetDesk.CardBackground"] = BrushFromToken("color.background.card", "#CC20242C");
        resources["WidgetDesk.CardAltBackground"] = BrushFromToken("color.background.card.alt", "#CC2B3038");
        resources["WidgetDesk.TextPrimary"] = BrushFromToken("color.text.primary", "#FFF7F8FA");
        resources["WidgetDesk.TextSecondary"] = BrushFromToken("color.text.secondary", "#FFB8C0CC");
        resources["WidgetDesk.CardBorder"] = BrushFromToken("color.border.card", "#40FFFFFF");
        resources["WidgetDesk.Accent"] = BrushFromToken("color.accent", "#FF7AA2FF");
        resources["WidgetDesk.CardRadius"] = new CornerRadius(DoubleFromToken("radius.card", 24));
    }

    public Dictionary<string, string> ToCssVariables()
    {
        var variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in _theme.Tokens)
        {
            variables[$"--wd-{key.Replace('.', '-')}"] = key.StartsWith("radius.", StringComparison.OrdinalIgnoreCase) ? $"{value}px" : value;
        }

        return variables;
    }

    private WpfBrush BrushFromToken(string key, string fallback)
    {
        var value = _theme.Get(key, fallback);
        try
        {
            return (WpfBrush)new BrushConverter().ConvertFromString(value)!;
        }
        catch
        {
            return (WpfBrush)new BrushConverter().ConvertFromString(fallback)!;
        }
    }

    private double DoubleFromToken(string key, double fallback)
    {
        return double.TryParse(_theme.Get(key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }

    public static ResolvedTheme DefaultTheme() => new()
    {
        Id = "fallback",
        Tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["color.background.card"] = "#CC20242C",
            ["color.background.card.alt"] = "#CC2B3038",
            ["color.text.primary"] = "#FFF7F8FA",
            ["color.text.secondary"] = "#FFB8C0CC",
            ["color.border.card"] = "#40FFFFFF",
            ["color.accent"] = "#FF7AA2FF",
            ["radius.card"] = "24",
            ["font.family"] = "Segoe UI"
        }
    };
}

public sealed class ActionService
{
    private readonly Dictionary<string, Func<JsonObject, Task>> _handlers = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> RegisteredActions => _handlers.Keys;

    public bool IsRegistered(string id) => _handlers.ContainsKey(id);

    public void Register(string id, Func<JsonObject, Task> handler)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Action id must not be empty or whitespace.", nameof(id));
        ArgumentNullException.ThrowIfNull(handler);

        _handlers[id] = handler;
    }

    public async Task ExecuteAsync(string id, JsonObject parameters)
    {
        if (!_handlers.TryGetValue(id, out var handler))
            throw new InvalidOperationException($"Unknown action: '{id}'.");

        await handler(parameters);
    }
}
