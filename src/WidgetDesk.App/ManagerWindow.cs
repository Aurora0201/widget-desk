using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WidgetDesk.App;

public sealed class ManagerWindow : Window
{
    private static readonly JsonSerializerOptions BridgeJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ManagerBridge _bridge;
    private readonly WebView2 _webView = new();

    public ManagerWindow(AppHost host)
    {
        _bridge = new ManagerBridge(host, this);

        Title = "WidgetDesk Manager";
        Width = 1120;
        Height = 760;
        MinWidth = 900;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = System.Windows.Media.Brushes.White;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        Content = _webView;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });

        SourceInitialized += (_, _) => ApplyNativeWindowFrame();
        StateChanged += (_, _) => ApplyNativeWindowFrame();

        Loaded += async (_, _) => await InitializeAsync();
        Closed += (_, _) => _webView.Dispose();
    }

    public void DragWindow()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            try { DragMove(); } catch { /* fallback when handle not ready */ }
            return;
        }

        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero);
    }

    public void MinimizeWindow() => WindowState = WindowState.Minimized;

    public void ToggleMaximizeWindow() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void ApplyNativeWindowFrame()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var cornerPreference = WindowState == WindowState.Maximized
            ? NativeMethods.DwmWindowCornerPreference.Default
            : NativeMethods.DwmWindowCornerPreference.Round;
        NativeMethods.SetDwmWindowAttribute(handle, NativeMethods.DwmWindowAttribute.WindowCornerPreference, (int)cornerPreference);

        var borderColor = WindowState == WindowState.Maximized
            ? NativeMethods.DwmColorDefault
            : NativeMethods.LightShellBorderColor;
        NativeMethods.SetDwmWindowAttribute(handle, NativeMethods.DwmWindowAttribute.BorderColor, borderColor);
    }

    private async Task InitializeAsync()
    {
        await _webView.EnsureCoreWebView2Async();
        var core = _webView.CoreWebView2;
        if (core is null)
        {
            return;
        }

        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = true;
        core.WebMessageReceived += OnWebMessageReceived;
        core.NavigationStarting += OnNavigationStarting;

        var managerUiDirectory = ResolveManagerUiDirectory();
        var indexPath = Path.Combine(managerUiDirectory, "index.html");
        if (File.Exists(indexPath))
        {
            core.SetVirtualHostNameToFolderMapping(
                "manager.widgetdesk.local",
                managerUiDirectory,
                CoreWebView2HostResourceAccessKind.DenyCors);
            _webView.Source = new Uri("https://manager.widgetdesk.local/index.html");
            return;
        }

        _webView.NavigateToString("""
<!doctype html>
<html>
<body style="font-family:Segoe UI,sans-serif;padding:24px">
  <h1>WidgetDesk Manager UI is not built</h1>
  <p>Run <code>npm install</code> and <code>npm run build</code> in <code>src/WidgetDesk.ManagerUi</code>.</p>
</body>
</html>
""");
    }

    private static string ResolveManagerUiDirectory()
    {
        var outputPath = Path.Combine(AppContext.BaseDirectory, "manager-ui");
        if (File.Exists(Path.Combine(outputPath, "index.html")))
        {
            return outputPath;
        }

        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "WidgetDesk.ManagerUi", "dist"));
    }

    private static void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (e.Uri.StartsWith("https://manager.widgetdesk.local/", StringComparison.OrdinalIgnoreCase) ||
            e.Uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
            e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        e.Cancel = true;
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_webView.CoreWebView2 is null)
        {
            return;
        }

        ManagerBridgeEnvelope? request = null;
        try
        {
            request = JsonSerializer.Deserialize<ManagerBridgeEnvelope>(e.WebMessageAsJson, BridgeJsonOptions);
            if (request is null)
            {
                throw new InvalidOperationException("Empty bridge request.");
            }

            var result = await _bridge.HandleAsync(request.Method, request.Params);
            var response = new ManagerBridgeResponse(request.Id, true, result, null);
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(response, BridgeJsonOptions));
        }
        catch (Exception ex)
        {
            _ = AppCrashLog.WriteAsync(ex);
            var response = new ManagerBridgeResponse(
                request?.Id ?? "",
                false,
                null,
                new ManagerBridgeError(ex.GetType().Name, ex.Message));
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(response, BridgeJsonOptions));
        }
    }
}

public sealed record ManagerBridgeEnvelope(string Id, string Method, JsonObject? Params);

public sealed record ManagerBridgeResponse(string Id, bool Ok, object? Result, ManagerBridgeError? Error);

public sealed record ManagerBridgeError(string Code, string Message);

public sealed class ManagerBridge
{
    private readonly AppHost _host;
    private readonly ManagerWindow? _window;

    public ManagerBridge(AppHost host, ManagerWindow? window = null)
    {
        _host = host;
        _window = window;
    }

    public async Task<object?> HandleAsync(string method, JsonObject? parameters)
    {
        switch (method)
        {
            case "manager.getState":
                return BuildState();
            case "manager.toggleEditMode":
                _host.ToggleEditMode();
                return BuildState();
            case "manager.reloadLayout":
                await _host.ReloadLayoutAsync();
                return BuildState();
            case "manager.dragWindow":
                _window?.DragWindow();
                return null;
            case "manager.minimizeWindow":
                _window?.MinimizeWindow();
                return null;
            case "manager.toggleMaximizeWindow":
                _window?.ToggleMaximizeWindow();
                return null;
            case "manager.closeWindow":
                _window?.Close();
                return null;
            case "manager.openConfigFolder":
                _host.OpenConfigFolder();
                return new { opened = true };
            case "manager.switchPackageTheme":
                await _host.SwitchThemeAsync(RequireString(parameters, "themeId"));
                return BuildState();
            case "manager.addWidget":
                await _host.AddWidgetInstanceAsync(
                    RequireString(parameters, "widgetType"),
                    OptionalString(parameters, "renderer"),
                    OptionalString(parameters, "themeId"));
                return BuildState();
            case "manager.switchInstanceTheme":
                await _host.SwitchInstanceThemeAsync(
                    RequireString(parameters, "instanceId"),
                    RequireString(parameters, "themeId"));
                return BuildState();
            case "manager.setPackageDefaultTheme":
                await _host.SwitchThemeAsync(RequireString(parameters, "themeId"));
                return BuildState();
            case "manager.setWidgetEnabled":
                await _host.SetWidgetEnabledAsync(
                    RequireString(parameters, "instanceId"),
                    RequireBool(parameters, "enabled"));
                return BuildState();
            case "manager.removeDesktopWidget":
                await _host.RemoveWidgetInstanceAsync(RequireString(parameters, "instanceId"));
                return BuildState();
            case "manager.updateDesktopWidget":
                await UpdateDesktopWidgetAsync(parameters);
                return BuildState();
            case "manager.switchSizePreset":
                await SwitchSizePresetAsync(parameters);
                return BuildState();
            case "manager.updatePlacement":
                await UpdatePlacementAsync(parameters);
                return BuildState();
            case "manager.setLayoutLocked":
                return BuildState();
            case "manager.resetDesktopPositions":
                await _host.ReloadLayoutAsync();
                return BuildState();
            case "manager.restoreDefaultLayout":
                await _host.ReloadLayoutAsync();
                return BuildState();
            case "manager.updateWidgetSettings":
                await _host.UpdateWidgetSettingsAsync(
                    RequireString(parameters, "instanceId"),
                    RequireObject(parameters, "settings"));
                return BuildState();
            default:
                throw new InvalidOperationException($"Unknown ManagerBridge method '{method}'.");
        }
    }

    private object BuildState()
    {
        var definitions = _host.GetWidgetDefinitions();
        var layoutItems = _host.GetLayoutItems();
        var desktopWidgets = ManagerPresentation.BuildDesktopWidgets(layoutItems, definitions);
        var widgetLibrary = ManagerPresentation.BuildWidgetLibrary(definitions);
        var themePackages = ManagerPresentation.BuildThemePackages(_host.GetInstalledThemeIds(), _host.CurrentThemeId, definitions);
        var webCount = desktopWidgets.Count(row => row.Source.Renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase));
        var packageTree = widgetLibrary
            .GroupBy(card => new { card.PackageName })
            .Select(package => new
            {
                packageId = ManagerPresentation.BuiltInPackageId,
                packageName = package.Key.PackageName,
                description = "Built-in WidgetDesk skin package for core desktop widgets.",
                categories = package
                    .GroupBy(card => card.GroupName)
                    .OrderBy(group => group.Key)
                    .Select(group => new
                    {
                        categoryId = ToId(group.Key),
                        categoryName = group.Key,
                        widgets = group.Select(card => new
                        {
                            card.WidgetType,
                            card.Name,
                            card.Description,
                            card.DefaultSizePresetId,
                            card.SizePresets,
                            card.DefaultThemeId,
                            availableThemes = themePackages
                                .FirstOrDefault(packageTheme => packageTheme.PackageId == ManagerPresentation.BuiltInPackageId)
                                ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                            card.InteractionLabel,
                            card.Permissions
                        })
                    })
            });

        return new
        {
            runtime = new
            {
                editMode = _host.IsEditMode,
                currentThemeId = _host.CurrentThemeId,
                currentThemeName = ManagerPresentation.GetThemeName(_host.CurrentThemeId),
                desktopWidgetCount = desktopWidgets.Count,
                webWidgetCount = webCount,
                availableWidgetCount = widgetLibrary.Count,
                dataStatus = "Running",
                configDirectory = _host.ConfigDirectory
            },
            packageTree,
            desktopLayout = new
            {
                editMode = _host.IsEditMode,
                layoutLocked = !_host.IsEditMode,
                autoSaveState = "Idle",
                lastSavedAt = ""
            },
            themePackages = themePackages.Select(package => new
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
                    isCurrent = theme.IsCurrent,
                    isPackageDefault = theme.IsPackageDefault
                })
            }),
            desktopWidgets = desktopWidgets.Select(row => new
            {
                row.InstanceId,
                row.WidgetType,
                row.Name,
                row.PackageName,
                row.GroupName,
                row.StateLabel,
                row.InteractionLabel,
                row.LockLabel,
                row.SizeLabel,
                row.PositionLabel,
                enabled = row.Source.Enabled,
                locked = row.Source.Locked,
                renderer = row.Source.Renderer,
                interactionMode = row.Source.InteractionMode,
                bounds = row.Source.Bounds,
                placement = new
                {
                    anchor = "TopLeft",
                    offsetX = row.Source.Bounds.X,
                    offsetY = row.Source.Bounds.Y
                },
                selectedSizePresetId = SelectSizePresetId(row.Source, definitions),
                selectedSizePresetName = SelectSizePresetName(row.Source, definitions),
                availableSizePresets = GetSizePresets(row.Source, definitions),
                selectedThemeId = ResolveThemeId(row.Source),
                selectedThemeName = ManagerPresentation.GetThemeName(ResolveThemeId(row.Source)),
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == ManagerPresentation.BuiltInPackageId)
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                settings = _host.GetWidgetSettings(row.InstanceId)
            }),
            runningWidgets = desktopWidgets.Select(row => new
            {
                row.InstanceId,
                row.WidgetType,
                row.Name,
                packageId = ManagerPresentation.BuiltInPackageId,
                row.PackageName,
                row.GroupName,
                row.StateLabel,
                row.InteractionLabel,
                row.LockLabel,
                row.SizeLabel,
                row.PositionLabel,
                enabled = row.Source.Enabled,
                locked = row.Source.Locked,
                renderer = row.Source.Renderer,
                interactionMode = row.Source.InteractionMode,
                bounds = row.Source.Bounds,
                placement = new
                {
                    anchor = "TopLeft",
                    offsetX = row.Source.Bounds.X,
                    offsetY = row.Source.Bounds.Y
                },
                selectedSizePresetId = SelectSizePresetId(row.Source, definitions),
                selectedSizePresetName = SelectSizePresetName(row.Source, definitions),
                availableSizePresets = GetSizePresets(row.Source, definitions),
                selectedThemeId = ResolveThemeId(row.Source),
                selectedThemeName = ManagerPresentation.GetThemeName(ResolveThemeId(row.Source)),
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == ManagerPresentation.BuiltInPackageId)
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                runtimeHealth = row.Source.Enabled ? "Running" : "Disabled",
                settings = _host.GetWidgetSettings(row.InstanceId)
            }),
            widgetLibrary = widgetLibrary.Select(card => new
            {
                card.WidgetType,
                card.Name,
                card.PackageName,
                card.GroupName,
                card.Description,
                card.DefaultRenderer,
                card.RecommendedSize,
                card.DefaultSizePresetId,
                card.SizePresets,
                card.DefaultThemeId,
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == ManagerPresentation.BuiltInPackageId)
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                card.InteractionLabel,
                card.Permissions
            }),
            developer = new
            {
                configDirectory = _host.ConfigDirectory,
                runningWidgets = _host.CurrentWidgets.Select(widget => new
                {
                    widget.InstanceId,
                    widget.WidgetType,
                    widget.Renderer,
                    widget.Enabled,
                    widget.Locked,
                    widget.ThemeId,
                    interactionMode = widget.InteractionMode.ToString(),
                    bounds = WidgetBounds.FromRect(widget.Bounds)
                })
            }
        };
    }

    private async Task UpdateDesktopWidgetAsync(JsonObject? parameters)
    {
        var bounds = RequireObject(parameters, "bounds");
        var nextBounds = new WidgetBounds
        {
            X = RequireDouble(bounds, "x"),
            Y = RequireDouble(bounds, "y"),
            Width = RequireDouble(bounds, "width"),
            Height = RequireDouble(bounds, "height")
        };

        await _host.UpdateWidgetLayoutAsync(
            RequireString(parameters, "instanceId"),
            nextBounds,
            OptionalString(parameters, "interactionMode", "Passive"),
            RequireBool(parameters, "locked"));

        if (TryGetBool(parameters, "enabled", out var enabled))
        {
            await _host.SetWidgetEnabledAsync(RequireString(parameters, "instanceId"), enabled);
        }
    }

    private async Task SwitchSizePresetAsync(JsonObject? parameters)
    {
        var instanceId = RequireString(parameters, "instanceId");
        var sizePresetId = RequireString(parameters, "sizePresetId");
        var item = _host.GetLayoutItems().FirstOrDefault(widget => widget.InstanceId.Equals(instanceId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Unknown widget instance '{instanceId}'.");
        var definitions = _host.GetWidgetDefinitions();
        var presets = GetSizePresets(item, definitions);
        var preset = presets.FirstOrDefault(candidate => candidate.Id.Equals(sizePresetId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Unknown size preset '{sizePresetId}'.");

        await _host.UpdateWidgetLayoutAsync(
            instanceId,
            new WidgetBounds
            {
                X = item.Bounds.X,
                Y = item.Bounds.Y,
                Width = preset.Width,
                Height = preset.Height
            },
            item.InteractionMode,
            item.Locked);
    }

    private async Task UpdatePlacementAsync(JsonObject? parameters)
    {
        var instanceId = RequireString(parameters, "instanceId");
        var placement = RequireObject(parameters, "placement");
        var item = _host.GetLayoutItems().FirstOrDefault(widget => widget.InstanceId.Equals(instanceId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Unknown widget instance '{instanceId}'.");

        await _host.UpdateWidgetLayoutAsync(
            instanceId,
            new WidgetBounds
            {
                X = RequireDouble(placement, "offsetX"),
                Y = RequireDouble(placement, "offsetY"),
                Width = item.Bounds.Width,
                Height = item.Bounds.Height
            },
            item.InteractionMode,
            item.Locked);
    }

    private static string RequireString(JsonObject? parameters, string name)
    {
        var value = OptionalString(parameters, name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Missing required string parameter '{name}'.");
        }

        return value;
    }

    private static string OptionalString(JsonObject? parameters, string name, string fallback = "")
    {
        return parameters?.TryGetValue(name, out var value) == true && value is not null
            ? value.ToString() ?? fallback
            : fallback;
    }

    private static bool RequireBool(JsonObject? parameters, string name)
    {
        if (TryGetBool(parameters, name, out var value))
        {
            return value;
        }

        throw new InvalidOperationException($"Missing required bool parameter '{name}'.");
    }

    private static bool TryGetBool(JsonObject? parameters, string name, out bool value)
    {
        value = false;
        if (parameters?.TryGetValue(name, out var raw) != true || raw is null)
        {
            return false;
        }

        value = raw switch
        {
            bool boolean => boolean,
            JsonElement element when element.ValueKind is JsonValueKind.True or JsonValueKind.False => element.GetBoolean(),
            _ => bool.TryParse(raw.ToString(), out var parsed) && parsed
        };
        return true;
    }

    private static double RequireDouble(JsonObject parameters, string name)
    {
        if (parameters.TryGetValue(name, out var raw) && raw is not null)
        {
            return raw switch
            {
                double number => number,
                int number => number,
                JsonElement element when element.ValueKind == JsonValueKind.Number => element.GetDouble(),
                _ when double.TryParse(raw.ToString(), out var parsed) => parsed,
                _ => throw new InvalidOperationException($"Invalid number parameter '{name}'.")
            };
        }

        throw new InvalidOperationException($"Missing required number parameter '{name}'.");
    }

    private static JsonObject RequireObject(JsonObject? parameters, string name)
    {
        if (parameters?.TryGetValue(name, out var node) == true && node is JsonObject obj)
        {
            return obj;
        }

        throw new InvalidOperationException($"Missing required object parameter '{name}'.");
    }

    private static IReadOnlyList<ManagerSizePreset> GetSizePresets(LayoutWidgetItem item, IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        return definitions.TryGetValue(item.WidgetType, out var definition)
            ? ManagerPresentation.BuildSizePresets(definition.DefaultSize)
            : ManagerPresentation.BuildSizePresets(new System.Windows.Size(item.Bounds.Width, item.Bounds.Height));
    }

    private static string SelectSizePresetId(LayoutWidgetItem item, IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        var presets = GetSizePresets(item, definitions);
        return presets
            .OrderBy(preset => Math.Abs(preset.Width - item.Bounds.Width) + Math.Abs(preset.Height - item.Bounds.Height))
            .FirstOrDefault()?.Id ?? "medium";
    }

    private static string SelectSizePresetName(LayoutWidgetItem item, IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        var selectedId = SelectSizePresetId(item, definitions);
        return GetSizePresets(item, definitions).FirstOrDefault(preset => preset.Id == selectedId)?.DisplayName ?? "Medium";
    }

    private string ResolveThemeId(LayoutWidgetItem item)
    {
        return string.IsNullOrWhiteSpace(item.ThemeId)
            ? _host.CurrentThemeId
            : item.ThemeId;
    }

    private static string ToId(string value)
    {
        return value.Trim().ToLowerInvariant().Replace(" ", "-");
    }
}

internal static class NativeMethods
{
    public const int WM_NCLBUTTONDOWN = 0xA1;
    public const int HTCAPTION = 0x2;
    public const int DwmColorDefault = unchecked((int)0xFFFFFFFF);
    public const int LightShellBorderColor = 0x00EBE7E5;

    public enum DwmWindowAttribute
    {
        WindowCornerPreference = 33,
        BorderColor = 34
    }

    public enum DwmWindowCornerPreference
    {
        Default = 0,
        Round = 2
    }

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    public static void SetDwmWindowAttribute(IntPtr hwnd, DwmWindowAttribute attribute, int value)
    {
        _ = DwmSetWindowAttribute(hwnd, (int)attribute, ref value, sizeof(int));
    }
}
