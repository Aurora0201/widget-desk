using WpfSize = System.Windows.Size;

namespace WidgetDesk.App;

public sealed record ManagerWidgetCard(
    string WidgetType,
    string Name,
    string PackageName,
    string GroupName,
    string Description,
    string DefaultRenderer,
    string ImplementationRef,
    string RecommendedSize,
    string DefaultSizePresetId,
    IReadOnlyList<ManagerSizePreset> SizePresets,
    string DefaultThemeId,
    IReadOnlyList<ManagerPackageTheme> AvailableThemes,
    string InteractionLabel,
    IReadOnlyList<string> Permissions);

public sealed record ManagerSizePreset(
    string Id,
    string DisplayName,
    double Width,
    double Height,
    string Description);

public sealed record ManagerDesktopWidgetRow(
    string InstanceId,
    string WidgetType,
    string Name,
    string PackageName,
    string GroupName,
    string StateLabel,
    string InteractionLabel,
    string LockLabel,
    string SizeLabel,
    string PositionLabel,
    LayoutWidgetItem Source);

public sealed record ManagerThemePackage(
    string PackageId,
    string PackageName,
    string Description,
    IReadOnlyList<ManagerPackageTheme> Themes,
    int WidgetCount);

public sealed record ManagerPackageTheme(
    string ThemeId,
    string Name,
    string Description,
    string Accent,
    bool IsCurrent,
    bool IsPackageDefault);

public static class ManagerPresentation
{
    public const string BuiltInPackageId = "widgetdesk.core";
    public const string BuiltInPackageName = "System Widgets";

    public static IReadOnlyList<ManagerWidgetCard> BuildWidgetLibrary(IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        return definitions.Values
            .OrderBy(GetGroupName)
            .ThenBy(definition => definition.Name)
            .Select(definition => new ManagerWidgetCard(
                definition.Id,
                definition.Name,
                BuiltInPackageName,
                GetGroupName(definition),
                GetDescription(definition.Id),
                definition.DefaultRenderer,
                definition.ImplementationRef,
                FormatSize(definition.DefaultSize.Width, definition.DefaultSize.Height),
                "medium",
                BuildSizePresets(definition.DefaultSize),
                "macos-glass",
                BuildPackageThemes(["macos-glass", "minimal-solid"], "macos-glass"),
                FormatInteraction(definition.DefaultInteractionMode.ToString()),
                definition.Permissions))
            .ToList();
    }

    public static IReadOnlyList<ManagerDesktopWidgetRow> BuildDesktopWidgets(
        IEnumerable<LayoutWidgetItem> items,
        IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        return items
            .Select(item =>
            {
                definitions.TryGetValue(item.WidgetType, out var definition);
                var name = definition?.Name ?? ToTitle(item.WidgetType.Replace("core.", ""));
                var groupName = definition is null ? "Unknown" : GetGroupName(definition);
                return new ManagerDesktopWidgetRow(
                    item.InstanceId,
                    item.WidgetType,
                    name,
                    BuiltInPackageName,
                    groupName,
                    item.Enabled ? "Visible" : "Hidden",
                    FormatInteraction(item.InteractionMode),
                    item.Locked ? "Locked" : "Unlocked",
                    FormatSize(item.Bounds.Width, item.Bounds.Height),
                    $"Top Left + {item.Bounds.X:0}, {item.Bounds.Y:0}",
                    item);
            })
            .OrderBy(row => row.GroupName)
            .ThenBy(row => row.Name)
            .ThenBy(row => row.InstanceId)
            .ToList();
    }

    public static IReadOnlyList<ManagerThemePackage> BuildThemePackages(
        IEnumerable<string> installedThemeIds,
        string currentThemeId,
        IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        var installed = installedThemeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id)
            .ToList();

        if (installed.Count == 0)
        {
            installed.Add("macos-glass");
        }

        return
        [
            new ManagerThemePackage(
                BuiltInPackageId,
                BuiltInPackageName,
                "Built-in WidgetDesk skin package for the core desktop widgets.",
                BuildPackageThemes(installed, currentThemeId),
                definitions.Count)
        ];
    }

    public static IReadOnlyList<ManagerPackageTheme> BuildPackageThemes(IEnumerable<string> installedThemeIds, string defaultThemeId)
    {
        return installedThemeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .Select(id => new ManagerPackageTheme(
                id,
                GetThemeName(id),
                GetThemeDescription(id),
                GetThemeAccent(id),
                id.Equals(defaultThemeId, StringComparison.OrdinalIgnoreCase),
                id.Equals(defaultThemeId, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public static string GetGroupName(WidgetDefinition definition) => definition.Id switch
    {
        "core.clock" or "core.calendar" => "Time And Date",
        "core.performance" => "System Status",
        "core.weather" => "Information Services",
        "core.launcher" => "Quick Actions",
        _ => "Other"
    };

    public static string GetDescription(string widgetType) => widgetType switch
    {
        "core.clock" => "Show the current time on the desktop.",
        "core.calendar" => "Show the current month calendar.",
        "core.performance" => "Show lightweight system status.",
        "core.weather" => "Show mock weather information through a local Web Widget.",
        "core.launcher" => "Open common local apps from the desktop.",
        _ => "Desktop widget"
    };

    public static string GetThemeName(string themeId) => themeId switch
    {
        "macos-glass" => "macOS Glass",
        "minimal-solid" => "Minimal Solid",
        _ => ToTitle(themeId.Replace('-', ' '))
    };

    public static string GetThemeDescription(string themeId) => themeId switch
    {
        "macos-glass" => "Translucent dark glass surface for the built-in package.",
        "minimal-solid" => "Quiet solid surface for focused desktop use.",
        _ => "Package theme"
    };

    public static string GetThemeAccent(string themeId) => themeId switch
    {
        "macos-glass" => "#7AA2FF",
        "minimal-solid" => "#116D6E",
        _ => "#626A73"
    };

    public static string FormatInteraction(string interactionMode)
    {
        return Enum.TryParse<WidgetInteractionMode>(interactionMode, true, out var parsed)
            ? FormatInteraction(parsed)
            : "Default";
    }

    public static string FormatInteraction(WidgetInteractionMode interactionMode) => interactionMode switch
    {
        WidgetInteractionMode.Interactive => "Clickable",
        _ => "Click-through"
    };

    public static IReadOnlyList<ManagerSizePreset> BuildSizePresets(WpfSize defaultSize)
    {
        var mediumWidth = Math.Max(120, defaultSize.Width);
        var mediumHeight = Math.Max(80, defaultSize.Height);
        return
        [
            new ManagerSizePreset(
                "small",
                "Small",
                Math.Round(mediumWidth * 0.82),
                Math.Round(mediumHeight * 0.82),
                "Compact author preset."),
            new ManagerSizePreset(
                "medium",
                "Medium",
                Math.Round(mediumWidth),
                Math.Round(mediumHeight),
                "Default author preset."),
            new ManagerSizePreset(
                "large",
                "Large",
                Math.Round(mediumWidth * 1.22),
                Math.Round(mediumHeight * 1.22),
                "Expanded author preset.")
        ];
    }

    private static string FormatSize(double width, double height)
    {
        var area = width * height;
        var label = area switch
        {
            < 50000 => "Small",
            < 100000 => "Medium",
            _ => "Large"
        };

        return $"{label} ({width:0}x{height:0})";
    }

    private static string ToTitle(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Widget";
        }

        return char.ToUpperInvariant(value[0]) + value[1..];
    }
}
