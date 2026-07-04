using System.IO;
using System.Text.Json;

namespace WidgetDesk.App;

public sealed class PackageCatalog
{
    public IReadOnlyDictionary<string, WidgetPackageManifest> Packages { get; }
    public IReadOnlyDictionary<string, WidgetDefinitionManifest> WidgetDefinitions { get; }
    public IReadOnlyDictionary<string, ThemeManifest> Themes { get; }
    public IReadOnlyList<string> ValidationErrors { get; }

    private PackageCatalog(
        IReadOnlyDictionary<string, WidgetPackageManifest> packages,
        IReadOnlyDictionary<string, WidgetDefinitionManifest> widgetDefinitions,
        IReadOnlyDictionary<string, ThemeManifest> themes,
        IReadOnlyList<string> validationErrors)
    {
        Packages = packages;
        WidgetDefinitions = widgetDefinitions;
        Themes = themes;
        ValidationErrors = validationErrors;
    }

    public static PackageCatalog Load(string packagesDirectory)
    {
        var packages = new Dictionary<string, WidgetPackageManifest>(StringComparer.OrdinalIgnoreCase);
        var widgetDefinitions = new Dictionary<string, WidgetDefinitionManifest>(StringComparer.OrdinalIgnoreCase);
        var themes = new Dictionary<string, ThemeManifest>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        if (!Directory.Exists(packagesDirectory))
        {
            errors.Add($"Packages directory not found: {packagesDirectory}");
            return new PackageCatalog(packages, widgetDefinitions, themes, errors);
        }

        foreach (var packageDir in Directory.EnumerateDirectories(packagesDirectory))
        {
            var packageJsonPath = Path.Combine(packageDir, "package.json");
            if (!File.Exists(packageJsonPath))
            {
                continue;
            }

            WidgetPackageManifest? package;
            try
            {
                package = JsonSerializer.Deserialize(
                    File.ReadAllText(packageJsonPath),
                    WidgetDeskJsonContext.Default.WidgetPackageManifest);
            }
            catch (Exception ex)
            {
                errors.Add($"Failed to parse package.json in '{Path.GetFileName(packageDir)}': {ex.Message}");
                continue;
            }

            if (package is null || string.IsNullOrWhiteSpace(package.Id))
            {
                errors.Add($"Package in '{Path.GetFileName(packageDir)}' has empty or missing id.");
                continue;
            }

            if (!string.Equals(package.Id, Path.GetFileName(packageDir), StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Package directory '{Path.GetFileName(packageDir)}' does not match package id '{package.Id}'.");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(package.NativeTrust) &&
                !string.Equals(package.NativeTrust, "trusted", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Package '{package.Id}' nativeTrust '{package.NativeTrust}' is not valid. Use 'trusted' or omit the field.");
            }

            if (!string.IsNullOrWhiteSpace(package.SdkVersion) &&
                !Version.TryParse(package.SdkVersion, out _))
            {
                errors.Add($"Package '{package.Id}' sdkVersion '{package.SdkVersion}' is not a valid version.");
            }

            if (!string.IsNullOrWhiteSpace(package.MinimumWidgetDeskVersion) &&
                !Version.TryParse(package.MinimumWidgetDeskVersion, out _))
            {
                errors.Add($"Package '{package.Id}' minimumWidgetDeskVersion '{package.MinimumWidgetDeskVersion}' is not a valid version.");
            }

            // Load widget definitions
            var widgetsDir = Path.Combine(packageDir, "widgets");
            if (Directory.Exists(widgetsDir))
            {
                foreach (var widgetFile in Directory.EnumerateFiles(widgetsDir, "*.json"))
                {
                    WidgetDefinitionManifest? def;
                    try
                    {
                        def = JsonSerializer.Deserialize(
                            File.ReadAllText(widgetFile),
                            WidgetDeskJsonContext.Default.WidgetDefinitionManifest);
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"Failed to parse widget definition '{Path.GetFileName(widgetFile)}' in package '{package.Id}': {ex.Message}");
                        continue;
                    }

                    if (def is null || string.IsNullOrWhiteSpace(def.WidgetType))
                    {
                        errors.Add($"Widget in '{Path.GetFileName(widgetFile)}' has empty widgetType.");
                        continue;
                    }

                    if (!string.Equals(def.PackageId, package.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"Widget '{def.WidgetType}' packageId '{def.PackageId}' does not match package id '{package.Id}'.");
                        continue;
                    }

                    // Validate defaultSizePresetId exists
                    if (!string.IsNullOrWhiteSpace(def.DefaultSizePresetId) &&
                        def.SizePresets.All(p => !string.Equals(p.Id, def.DefaultSizePresetId, StringComparison.OrdinalIgnoreCase)))
                    {
                        errors.Add($"Widget '{def.WidgetType}' defaultSizePresetId '{def.DefaultSizePresetId}' not found in sizePresets.");
                        continue;
                    }

                    // Validate renderer is a known type
                    if (def.Renderer is not ("native" or "webview2"))
                    {
                        errors.Add($"Widget '{def.WidgetType}' renderer '{def.Renderer}' is not valid. Must be 'native' or 'webview2'.");
                        continue;
                    }

                    // Validate implementationRef is not empty
                    if (string.IsNullOrWhiteSpace(def.ImplementationRef))
                    {
                        errors.Add($"Widget '{def.WidgetType}' has empty implementationRef.");
                        continue;
                    }

                    widgetDefinitions[def.WidgetType] = def;
                }
            }

            // Load themes
            var themesDir = Path.Combine(packageDir, "themes");
            if (Directory.Exists(themesDir))
            {
                foreach (var themeFile in Directory.EnumerateFiles(themesDir, "*.json"))
                {
                    ThemeManifest? theme;
                    try
                    {
                        theme = JsonSerializer.Deserialize(
                            File.ReadAllText(themeFile),
                            WidgetDeskJsonContext.Default.ThemeManifest);
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"Failed to parse theme '{Path.GetFileName(themeFile)}' in package '{package.Id}': {ex.Message}");
                        continue;
                    }

                    if (theme is null || string.IsNullOrWhiteSpace(theme.Id))
                    {
                        errors.Add($"Theme in '{Path.GetFileName(themeFile)}' has empty id.");
                        continue;
                    }

                    if (!string.Equals(theme.PackageId, package.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"Theme '{theme.Id}' packageId does not match package id '{package.Id}'.");
                        continue;
                    }

                    themes[theme.Id] = theme;
                }
            }

            // Validate package.defaultThemeId
            if (!string.IsNullOrWhiteSpace(package.DefaultThemeId) &&
                !package.ThemeIds.Contains(package.DefaultThemeId, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add($"Package '{package.Id}' defaultThemeId '{package.DefaultThemeId}' not found in package themes.");
            }

            // Validate widget defaultThemeId
            foreach (var def in widgetDefinitions.Values)
            {
                if (!string.IsNullOrWhiteSpace(def.DefaultThemeId) &&
                    string.Equals(def.PackageId, package.Id, StringComparison.OrdinalIgnoreCase) &&
                    !package.ThemeIds.Contains(def.DefaultThemeId, StringComparer.OrdinalIgnoreCase))
                {
                    errors.Add($"Widget '{def.WidgetType}' defaultThemeId '{def.DefaultThemeId}' not found in package '{package.Id}' themes.");
                }
            }

            packages[package.Id] = package;
        }

        return new PackageCatalog(packages, widgetDefinitions, themes, errors);
    }

    public WidgetPackageManifest? GetPackageForWidget(string widgetType)
    {
        if (WidgetDefinitions.TryGetValue(widgetType, out var def) &&
            Packages.TryGetValue(def.PackageId, out var pkg))
        {
            return pkg;
        }
        return null;
    }

    public IReadOnlyList<ThemeManifest> GetThemesForPackage(string packageId)
    {
        if (!Packages.TryGetValue(packageId, out var pkg))
        {
            return [];
        }
        return pkg.ThemeIds
            .Select(id => Themes.TryGetValue(id, out var theme) ? theme : null)
            .Where(t => t is not null)
            .Cast<ThemeManifest>()
            .ToList();
    }

    public string GetDefaultThemeForWidget(string widgetType)
    {
        if (!WidgetDefinitions.TryGetValue(widgetType, out var def))
        {
            return "macos-glass";
        }

        if (!string.IsNullOrWhiteSpace(def.DefaultThemeId))
        {
            return def.DefaultThemeId;
        }

        if (Packages.TryGetValue(def.PackageId, out var pkg) &&
            !string.IsNullOrWhiteSpace(pkg.DefaultThemeId))
        {
            return pkg.DefaultThemeId;
        }

        if (Packages.TryGetValue(def.PackageId, out var pkg2) && pkg2.ThemeIds.Count > 0)
        {
            return pkg2.ThemeIds[0];
        }

        return "macos-glass";
    }
}
