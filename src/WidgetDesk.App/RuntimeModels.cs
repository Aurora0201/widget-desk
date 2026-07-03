using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using WpfSize = System.Windows.Size;

namespace WidgetDesk.App;

public enum WidgetInteractionMode
{
    Passive,
    Interactive
}

public enum WidgetInstanceState
{
    Configured,
    Resolved,
    Creating,
    Running,
    Reloading,
    Disabled,
    Disposed,
    Failed
}

public enum DataFreshness
{
    Fresh,
    Stale,
    Loading,
    Error
}

public sealed class WidgetDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string PackageId { get; init; } = "widgetdesk-core";
    public string CategoryId { get; init; } = "";
    public string Description { get; init; } = "";
    public required string DefaultRenderer { get; init; }
    public string ImplementationRef { get; init; } = "";
    public WpfSize DefaultSize { get; init; }
    public WidgetInteractionMode DefaultInteractionMode { get; init; }
    public bool CanResize { get; init; }
    public string DefaultSizePresetId { get; init; } = "medium";
    public string DefaultThemeId { get; init; } = "macos-glass";
    public IReadOnlyList<WidgetSizePreset> SizePresets { get; init; } = [];
    public required IReadOnlyList<string> RequiredDataKeys { get; init; }
    public required IReadOnlyList<string> Permissions { get; init; }
}

public sealed record WidgetSizePreset(string Id, string DisplayName, double Width, double Height, string Description);

public sealed class WidgetPackageManifest
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "";
    public bool Protected { get; set; }
    public string DefaultThemeId { get; set; } = "";
    public List<WidgetCategoryManifest> Categories { get; set; } = [];
    public List<string> WidgetDefinitionIds { get; set; } = [];
    public List<string> ThemeIds { get; set; } = [];
}

public sealed class WidgetCategoryManifest
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class WidgetDefinitionManifest
{
    public string WidgetType { get; set; } = "";
    public string PackageId { get; set; } = "";
    public string CategoryId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string Renderer { get; set; } = "native";
    public string ImplementationRef { get; set; } = "";
    public string DefaultSizePresetId { get; set; } = "";
    public string DefaultThemeId { get; set; } = "";
    public List<WidgetSizePresetManifest> SizePresets { get; set; } = [];
    public List<string> RequiredDataKeys { get; set; } = [];
    public List<string> Permissions { get; set; } = [];
    public JsonObject SettingsSchema { get; set; } = new();
}

public sealed class WidgetSizePresetManifest
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public double Width { get; set; }
    public double Height { get; set; }
    public string Description { get; set; } = "";
}

public sealed class ThemeManifest
{
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PackageId { get; set; } = "";
    public string Description { get; set; } = "";
    public string Accent { get; set; } = "";
    public Dictionary<string, string> Tokens { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class WidgetInstance
{
    public required string InstanceId { get; init; }
    public required string WidgetType { get; init; }
    public required string Renderer { get; set; }
    public bool Enabled { get; set; } = true;
    public Rect Bounds { get; set; }
    public string ThemeId { get; set; } = "";
    public bool Locked { get; set; }
    public WidgetInteractionMode InteractionMode { get; set; }
    public string? SettingsRef { get; set; }
    public JsonObject Settings { get; set; } = new();
    public WidgetInstanceState State { get; set; } = WidgetInstanceState.Configured;
}

public sealed class LayoutDocument
{
    public int Version { get; set; } = 1;
    public string Name { get; set; } = "default";
    public bool LayoutLocked { get; set; }
    public List<LayoutWidgetItem> Widgets { get; set; } = [];
}

public sealed class LayoutWidgetItem
{
    public string InstanceId { get; set; } = "";
    public string WidgetType { get; set; } = "";
    public string Renderer { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public WidgetBounds Bounds { get; set; } = new();
    public string SelectedSizePresetId { get; set; } = "";
    public WidgetPlacement? Placement { get; set; }
    public string ThemeId { get; set; } = "";
    public bool Locked { get; set; }
    public string InteractionMode { get; set; } = "Passive";
    public string? SettingsRef { get; set; }
}

public sealed class WidgetPlacement
{
    public string Anchor { get; set; } = "TopLeft";
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }
}

public sealed class WidgetBounds
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    public Rect ToRect() => new(X, Y, Width, Height);

    public static WidgetBounds FromRect(Rect rect) => new()
    {
        X = Math.Round(rect.X),
        Y = Math.Round(rect.Y),
        Width = Math.Round(rect.Width),
        Height = Math.Round(rect.Height)
    };
}

public sealed class WidgetSettingsDocument
{
    public int Version { get; set; } = 1;
    public string InstanceId { get; set; } = "";
    public string WidgetType { get; set; } = "";
    public JsonObject Settings { get; set; } = new();
    public JsonObject ThemeOverrides { get; set; } = new();
}

public sealed class AppSettings
{
    public string Theme { get; set; } = "macos-glass";
    public Dictionary<string, string> PackageDefaultThemes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool EnableHotReload { get; set; } = true;
    public bool ShowTrayIcon { get; set; } = true;
    public int SaveDebounceMs { get; set; } = 500;
    public int MaxWebWidgets { get; set; } = 5;
}

public sealed record DataSnapshot(
    string Key,
    object? Value,
    DateTimeOffset Timestamp,
    DataFreshness Freshness,
    string Source,
    string? Error = null);

public sealed record WidgetRuntimeContext(
    WidgetInstance Instance,
    WidgetDefinition? Definition,
    ConfigStore ConfigStore,
    DataHub DataHub,
    ThemeEngine ThemeEngine,
    ActionService ActionService);

public sealed class ResolvedTheme
{
    public string Id { get; init; } = "macos-glass";
    public Dictionary<string, string> Tokens { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public string Get(string key, string fallback) =>
        Tokens.TryGetValue(key, out var value) ? value : fallback;
}

public sealed class WebWidgetManifest
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "0.1.0";
    public string Renderer { get; set; } = "webview2";
    public string Entry { get; set; } = "";
    public WidgetBounds DefaultSize { get; set; } = new() { Width = 320, Height = 220 };
    public List<string> Permissions { get; set; } = [];
    public List<string> Data { get; set; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(LayoutDocument))]
[JsonSerializable(typeof(WidgetSettingsDocument))]
[JsonSerializable(typeof(WebWidgetManifest))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(ManagerBridgeEnvelope))]
[JsonSerializable(typeof(ManagerBridgeResponse))]
[JsonSerializable(typeof(WidgetPackageManifest))]
[JsonSerializable(typeof(WidgetDefinitionManifest))]
[JsonSerializable(typeof(ThemeManifest))]
public partial class WidgetDeskJsonContext : JsonSerializerContext;

public sealed class JsonObject : Dictionary<string, object?>
{
    public JsonObject() : base(StringComparer.OrdinalIgnoreCase)
    {
    }

    public string GetString(string key, string fallback = "") =>
        TryGetValue(key, out var value) ? value?.ToString() ?? fallback : fallback;

    public bool GetBool(string key, bool fallback = false)
    {
        if (!TryGetValue(key, out var value) || value is null)
        {
            return fallback;
        }

        return value switch
        {
            bool boolean => boolean,
            JsonElement element when element.ValueKind is JsonValueKind.True or JsonValueKind.False => element.GetBoolean(),
            _ => bool.TryParse(value.ToString(), out var parsed) ? parsed : fallback
        };
    }

    public int GetInt(string key, int fallback = 0)
    {
        if (!TryGetValue(key, out var value) || value is null)
        {
            return fallback;
        }

        return value switch
        {
            int number => number,
            JsonElement element when element.ValueKind == JsonValueKind.Number => element.GetInt32(),
            _ => int.TryParse(value.ToString(), out var parsed) ? parsed : fallback
        };
    }

    public static JsonObject FromJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return FromElement(doc.RootElement);
    }

    public string ToPrettyJson()
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        WriteObject(writer, this);
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static JsonObject FromElement(JsonElement element)
    {
        var obj = new JsonObject();
        foreach (var prop in element.EnumerateObject())
        {
            obj[prop.Name] = FromJsonValue(prop.Value);
        }
        return obj;
    }

    private static object? FromJsonValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt32(out var i) ? i : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Object => FromElement(element),
            JsonValueKind.Array => element.EnumerateArray().Select(FromJsonValue).ToList(),
            _ => element.ToString()
        };
    }

    private static void WriteObject(Utf8JsonWriter writer, JsonObject obj)
    {
        writer.WriteStartObject();
        foreach (var (key, value) in obj)
        {
            writer.WritePropertyName(key);
            WriteValue(writer, value);
        }
        writer.WriteEndObject();
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string s:
                writer.WriteStringValue(s);
                break;
            case bool b:
                writer.WriteBooleanValue(b);
                break;
            case int i:
                writer.WriteNumberValue(i);
                break;
            case long l:
                writer.WriteNumberValue(l);
                break;
            case double d:
                writer.WriteNumberValue(d);
                break;
            case decimal m:
                writer.WriteNumberValue(m);
                break;
            case JsonElement je:
                je.WriteTo(writer);
                break;
            case JsonObject jo:
                WriteObject(writer, jo);
                break;
            case System.Collections.IList list:
                writer.WriteStartArray();
                foreach (var item in list)
                {
                    WriteValue(writer, item);
                }
                writer.WriteEndArray();
                break;
            default:
                writer.WriteStringValue(value.ToString());
                break;
        }
    }
}
