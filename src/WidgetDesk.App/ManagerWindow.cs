using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WidgetDesk.App;

public sealed class ManagerWindow : Window
{
    private static readonly JsonSerializerOptions BridgeJsonOptions = new(JsonSerializerDefaults.Web);
    private const int ResizeHitTestInset = 8;
    private const double InitialWindowWidth = 1120;
    private const double InitialWindowHeight = 760;
    private const double MinimumWindowWidth = 1120;
    private const double MinimumWindowHeight = 720;
    private readonly ManagerBridge _bridge;
    private readonly WebView2 _webView = new();

    public ManagerWindow(AppHost host)
    {
        _bridge = new ManagerBridge(host, this);

        Title = "WidgetDesk Manager";
        Width = InitialWindowWidth;
        Height = InitialWindowHeight;
        MinWidth = MinimumWindowWidth;
        MinHeight = MinimumWindowHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = System.Windows.Media.Brushes.White;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        Content = _webView;

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });

        SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
            ApplyNativeCornerPreference();
        };
        StateChanged += (_, _) => ApplyNativeCornerPreference();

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

    public void ResizeWindow(string edge)
    {
        if (WindowState == WindowState.Maximized)
        {
            return;
        }

        var sizeCommand = edge.ToLowerInvariant() switch
        {
            "left" => NativeMethods.WMSZ_LEFT,
            "right" => NativeMethods.WMSZ_RIGHT,
            "top" => NativeMethods.WMSZ_TOP,
            "bottom" => NativeMethods.WMSZ_BOTTOM,
            "top-left" => NativeMethods.WMSZ_TOPLEFT,
            "top-right" => NativeMethods.WMSZ_TOPRIGHT,
            "bottom-left" => NativeMethods.WMSZ_BOTTOMLEFT,
            "bottom-right" => NativeMethods.WMSZ_BOTTOMRIGHT,
            _ => 0
        };
        if (sizeCommand == 0)
        {
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(handle, NativeMethods.WM_SYSCOMMAND, (IntPtr)(NativeMethods.SC_SIZE + sizeCommand), IntPtr.Zero);
    }


    public void MinimizeWindow() => WindowState = WindowState.Minimized;

    public void ToggleMaximizeWindow() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void ApplyNativeCornerPreference()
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
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != NativeMethods.WM_NCHITTEST || WindowState == WindowState.Maximized)
        {
            return IntPtr.Zero;
        }

        var x = NativeMethods.GetXLParam(lParam);
        var y = NativeMethods.GetYLParam(lParam);
        var position = PointFromScreen(new Point(x, y));
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return IntPtr.Zero;
        }

        var onLeft = position.X >= 0 && position.X <= ResizeHitTestInset;
        var onRight = position.X <= width && position.X >= width - ResizeHitTestInset;
        var onTop = position.Y >= 0 && position.Y <= ResizeHitTestInset;
        var onBottom = position.Y <= height && position.Y >= height - ResizeHitTestInset;

        var hitTest = (onLeft, onRight, onTop, onBottom) switch
        {
            (true, _, true, _) => NativeMethods.HTTOPLEFT,
            (_, true, true, _) => NativeMethods.HTTOPRIGHT,
            (true, _, _, true) => NativeMethods.HTBOTTOMLEFT,
            (_, true, _, true) => NativeMethods.HTBOTTOMRIGHT,
            (true, _, _, _) => NativeMethods.HTLEFT,
            (_, true, _, _) => NativeMethods.HTRIGHT,
            (_, _, true, _) => NativeMethods.HTTOP,
            (_, _, _, true) => NativeMethods.HTBOTTOM,
            _ => 0
        };

        if (hitTest == 0)
        {
            return IntPtr.Zero;
        }

        handled = true;
        return (IntPtr)hitTest;
    }

    private async Task InitializeAsync()
    {
        await _webView.EnsureCoreWebView2Async();
        _webView.DefaultBackgroundColor = System.Drawing.Color.White;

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
            case "manager.resizeWindow":
                _window?.ResizeWindow(RequireString(parameters, "edge"));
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
                    OptionalString(parameters, "themeId"),
                    OptionalString(parameters, "sizePresetId"));
                return BuildState();
            case "manager.switchInstanceTheme":
                await _host.SwitchInstanceThemeAsync(
                    RequireString(parameters, "instanceId"),
                    RequireString(parameters, "themeId"));
                return BuildState();
            case "manager.setPackageDefaultTheme":
                await _host.SetPackageDefaultThemeAsync(
                    RequireString(parameters, "packageId"),
                    RequireString(parameters, "themeId"));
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
            case "manager.setWidgetLocked":
                await _host.SetWidgetLockedAsync(
                    RequireString(parameters, "instanceId"),
                    RequireBool(parameters, "locked"));
                return BuildState();
            case "manager.setAllWidgetsLocked":
                await _host.SetAllWidgetsLockedAsync(RequireBool(parameters, "locked"));
                return BuildState();
            case "manager.resetDesktopPositions":
                await _host.ResetDesktopPositionsAsync();
                return BuildState();
            case "manager.restoreDefaultLayout":
                await _host.RestoreDefaultLayoutAsync();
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
        var catalog = _host.LoadPackageCatalog();
        var layoutItems = _host.GetLayoutItems();
        var themePackages = BuildThemePackages(catalog);
        var widgetLibrary = BuildWidgetLibrary(definitions, catalog, themePackages);
        var desktopWidgets = BuildDesktopWidgets(layoutItems, definitions, catalog);
        var webCount = desktopWidgets.Count(row => row.Source.Renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase));
        var packageTree = widgetLibrary
            .GroupBy(card => new { PackageId = GetPackageId(card.WidgetType, definitions, catalog), card.PackageName })
            .Select(package => new
            {
                packageId = package.Key.PackageId,
                packageName = package.Key.PackageName,
                description = catalog.Packages.TryGetValue(package.Key.PackageId, out var manifest)
                    ? manifest.DisplayName
                    : "Widget package.",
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
                                .FirstOrDefault(packageTheme => packageTheme.PackageId == package.Key.PackageId)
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
                    anchor = ResolvePlacement(row.Source).Anchor,
                    offsetX = ResolvePlacement(row.Source).OffsetX,
                    offsetY = ResolvePlacement(row.Source).OffsetY
                },
                selectedSizePresetId = SelectSizePresetId(row.Source, definitions),
                selectedSizePresetName = SelectSizePresetName(row.Source, definitions),
                availableSizePresets = GetSizePresets(row.Source, definitions),
                selectedThemeId = ResolveThemeId(row.Source),
                selectedThemeName = ManagerPresentation.GetThemeName(ResolveThemeId(row.Source)),
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == GetPackageId(row.WidgetType, definitions, catalog))
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                settings = _host.GetWidgetSettings(row.InstanceId)
            }),
            runningWidgets = desktopWidgets.Select(row => new
            {
                row.InstanceId,
                row.WidgetType,
                row.Name,
                packageId = GetPackageId(row.WidgetType, definitions, catalog),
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
                    anchor = ResolvePlacement(row.Source).Anchor,
                    offsetX = ResolvePlacement(row.Source).OffsetX,
                    offsetY = ResolvePlacement(row.Source).OffsetY
                },
                selectedSizePresetId = SelectSizePresetId(row.Source, definitions),
                selectedSizePresetName = SelectSizePresetName(row.Source, definitions),
                availableSizePresets = GetSizePresets(row.Source, definitions),
                selectedThemeId = ResolveThemeId(row.Source),
                selectedThemeName = ManagerPresentation.GetThemeName(ResolveThemeId(row.Source)),
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == GetPackageId(row.WidgetType, definitions, catalog))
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
                card.ImplementationRef,
                card.RecommendedSize,
                card.DefaultSizePresetId,
                card.SizePresets,
                card.DefaultThemeId,
                availableThemes = themePackages
                    .FirstOrDefault(packageTheme => packageTheme.PackageId == GetPackageId(card.WidgetType, definitions, catalog))
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>(),
                card.InteractionLabel,
                card.Permissions
            }),
            developer = new
            {
                configDirectory = _host.ConfigDirectory,
                nativePackageDiagnostics = _host.NativePackageDiagnostics.Select(diagnostic => new
                {
                    diagnostic.PackageId,
                    outcome = diagnostic.Outcome.ToString(),
                    diagnostic.Message,
                    exceptionType = diagnostic.Exception?.GetType().Name ?? "",
                    exceptionMessage = diagnostic.Exception?.Message ?? ""
                }),
                runningWidgets = _host.CurrentWidgets.Select(widget => new
                {
                    widget.InstanceId,
                    widget.WidgetType,
                    widget.Renderer,
                    implementationType = FormatImplementationType(definitions.TryGetValue(widget.WidgetType, out var developerDefinition)
                        ? developerDefinition.DefaultRenderer
                        : widget.Renderer),
                    implementationRef = definitions.TryGetValue(widget.WidgetType, out var implementationDefinition)
                        ? implementationDefinition.ImplementationRef
                        : "",
                    widget.Enabled,
                    widget.Locked,
                    widget.ThemeId,
                    interactionMode = widget.InteractionMode.ToString(),
                    bounds = WidgetBounds.FromRect(widget.Bounds)
                })
            }
        };
    }

    private IReadOnlyList<ManagerWidgetCard> BuildWidgetLibrary(
        IReadOnlyDictionary<string, WidgetDefinition> definitions,
        PackageCatalog catalog,
        IReadOnlyList<ManagerThemePackage> themePackages)
    {
        return definitions.Values
            .OrderBy(definition => GetPackageName(definition.PackageId, catalog))
            .ThenBy(definition => GetCategoryName(definition, catalog))
            .ThenBy(definition => definition.Name)
            .Select(definition =>
            {
                var packageThemes = themePackages
                    .FirstOrDefault(package => package.PackageId.Equals(definition.PackageId, StringComparison.OrdinalIgnoreCase))
                    ?.Themes ?? Array.Empty<ManagerPackageTheme>();
                return new ManagerWidgetCard(
                    definition.Id,
                    definition.Name,
                    GetPackageName(definition.PackageId, catalog),
                    GetCategoryName(definition, catalog),
                    definition.Description,
                    definition.DefaultRenderer,
                    definition.ImplementationRef,
                    FormatSize(definition.DefaultSize.Width, definition.DefaultSize.Height),
                    definition.DefaultSizePresetId,
                    BuildSizePresets(definition),
                    ResolveWidgetDefaultTheme(definition, catalog),
                    packageThemes,
                    ManagerPresentation.FormatInteraction(definition.DefaultInteractionMode),
                    definition.Permissions);
            })
            .ToList();
    }

    private IReadOnlyList<ManagerDesktopWidgetRow> BuildDesktopWidgets(
        IEnumerable<LayoutWidgetItem> items,
        IReadOnlyDictionary<string, WidgetDefinition> definitions,
        PackageCatalog catalog)
    {
        return items
            .Select(item =>
            {
                definitions.TryGetValue(item.WidgetType, out var definition);
                var packageId = definition?.PackageId ?? catalog.GetPackageForWidget(item.WidgetType)?.Id ?? ManagerPresentation.BuiltInPackageId;
                var name = definition?.Name ?? ToTitle(item.WidgetType.Replace("core.", ""));
                var groupName = definition is null ? "Unknown" : GetCategoryName(definition, catalog);
                return new ManagerDesktopWidgetRow(
                    item.InstanceId,
                    item.WidgetType,
                    name,
                    GetPackageName(packageId, catalog),
                    groupName,
                    item.Enabled ? "Visible" : "Hidden",
                    ManagerPresentation.FormatInteraction(item.InteractionMode),
                    item.Locked ? "Locked" : "Unlocked",
                    FormatSize(item.Bounds.Width, item.Bounds.Height),
                    $"Top Left + {item.Bounds.X:0}, {item.Bounds.Y:0}",
                    item);
            })
            .OrderBy(row => row.PackageName)
            .ThenBy(row => row.GroupName)
            .ThenBy(row => row.Name)
            .ThenBy(row => row.InstanceId)
            .ToList();
    }

    private IReadOnlyList<ManagerThemePackage> BuildThemePackages(PackageCatalog catalog)
    {
        return catalog.Packages.Values
            .OrderBy(package => package.DisplayName)
            .Select(package =>
            {
                var packageDefault = _host.GetPackageDefaultTheme(package.Id);
                var themes = catalog.GetThemesForPackage(package.Id)
                    .Select(theme => new ManagerPackageTheme(
                        theme.Id,
                        string.IsNullOrWhiteSpace(theme.DisplayName) ? ManagerPresentation.GetThemeName(theme.Id) : theme.DisplayName,
                        string.IsNullOrWhiteSpace(theme.Description) ? "Package theme" : theme.Description,
                        string.IsNullOrWhiteSpace(theme.Accent) ? ManagerPresentation.GetThemeAccent(theme.Id) : theme.Accent,
                        theme.Id.Equals(_host.CurrentThemeId, StringComparison.OrdinalIgnoreCase),
                        theme.Id.Equals(packageDefault, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                return new ManagerThemePackage(
                    package.Id,
                    GetPackageName(package.Id, catalog),
                    string.IsNullOrWhiteSpace(package.Author) ? "Widget package." : $"By {package.Author} · {package.Version}",
                    themes,
                    package.WidgetDefinitionIds.Count);
            })
            .ToList();
    }

    private static string GetPackageId(
        string widgetType,
        IReadOnlyDictionary<string, WidgetDefinition> definitions,
        PackageCatalog catalog)
    {
        if (definitions.TryGetValue(widgetType, out var definition) && !string.IsNullOrWhiteSpace(definition.PackageId))
        {
            return definition.PackageId;
        }

        return catalog.GetPackageForWidget(widgetType)?.Id ?? ManagerPresentation.BuiltInPackageId;
    }

    private static string GetPackageName(string packageId, PackageCatalog catalog)
    {
        return catalog.Packages.TryGetValue(packageId, out var package) && !string.IsNullOrWhiteSpace(package.DisplayName)
            ? package.DisplayName
            : packageId;
    }

    private static string GetCategoryName(WidgetDefinition definition, PackageCatalog catalog)
    {
        if (catalog.Packages.TryGetValue(definition.PackageId, out var package))
        {
            var category = package.Categories.FirstOrDefault(candidate =>
                candidate.Id.Equals(definition.CategoryId, StringComparison.OrdinalIgnoreCase));
            if (category is not null && !string.IsNullOrWhiteSpace(category.DisplayName))
            {
                return category.DisplayName;
            }
        }

        return string.IsNullOrWhiteSpace(definition.CategoryId)
            ? ManagerPresentation.GetGroupName(definition)
            : ToTitle(definition.CategoryId.Replace('-', ' '));
    }

    private static string ResolveWidgetDefaultTheme(WidgetDefinition definition, PackageCatalog catalog)
    {
        if (!string.IsNullOrWhiteSpace(definition.DefaultThemeId))
        {
            return definition.DefaultThemeId;
        }

        return catalog.GetDefaultThemeForWidget(definition.Id);
    }

    private static IReadOnlyList<ManagerSizePreset> BuildSizePresets(WidgetDefinition definition)
    {
        if (definition.SizePresets.Count > 0)
        {
            return definition.SizePresets
                .Select(preset => new ManagerSizePreset(preset.Id, preset.DisplayName, preset.Width, preset.Height, preset.Description))
                .ToList();
        }

        return ManagerPresentation.BuildSizePresets(definition.DefaultSize);
    }

    private static string ToTitle(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Widget";
        }

        return char.ToUpperInvariant(value[0]) + value[1..];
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

    private static string FormatImplementationType(string renderer)
    {
        return renderer.Equals("webview2", StringComparison.OrdinalIgnoreCase)
            ? "WebView2"
            : "Native";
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

        await _host.SwitchWidgetSizePresetAsync(instanceId, preset.Id);
    }

    private async Task UpdatePlacementAsync(JsonObject? parameters)
    {
        var instanceId = RequireString(parameters, "instanceId");
        var placement = RequireObject(parameters, "placement");
        var item = _host.GetLayoutItems().FirstOrDefault(widget => widget.InstanceId.Equals(instanceId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Unknown widget instance '{instanceId}'.");

        await _host.UpdateWidgetPlacementAsync(
            instanceId,
            new WidgetPlacement
            {
                Anchor = OptionalString(placement, "anchor", "TopLeft"),
                OffsetX = RequireDouble(placement, "offsetX"),
                OffsetY = RequireDouble(placement, "offsetY")
            });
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
        if (!definitions.TryGetValue(item.WidgetType, out var definition))
        {
            return ManagerPresentation.BuildSizePresets(new System.Windows.Size(item.Bounds.Width, item.Bounds.Height));
        }

        return BuildSizePresets(definition);
    }

    private static string SelectSizePresetId(LayoutWidgetItem item, IReadOnlyDictionary<string, WidgetDefinition> definitions)
    {
        var presets = GetSizePresets(item, definitions);
        if (!string.IsNullOrWhiteSpace(item.SelectedSizePresetId) &&
            presets.Any(preset => preset.Id.Equals(item.SelectedSizePresetId, StringComparison.OrdinalIgnoreCase)))
        {
            return item.SelectedSizePresetId;
        }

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

    private static WidgetPlacement ResolvePlacement(LayoutWidgetItem item)
    {
        return item.Placement ?? new WidgetPlacement
        {
            Anchor = "TopLeft",
            OffsetX = item.Bounds.X,
            OffsetY = item.Bounds.Y
        };
    }

    private static string ToId(string value)
    {
        return value.Trim().ToLowerInvariant().Replace(" ", "-");
    }
}

internal static class NativeMethods
{
    public const int WM_NCHITTEST = 0x84;
    public const int WM_NCLBUTTONDOWN = 0xA1;
    public const int WM_SYSCOMMAND = 0x112;
    public const int SC_SIZE = 0xF000;
    public const int HTLEFT = 10;
    public const int HTRIGHT = 11;
    public const int HTTOP = 12;
    public const int HTTOPLEFT = 13;
    public const int HTTOPRIGHT = 14;
    public const int HTBOTTOM = 15;
    public const int HTBOTTOMLEFT = 16;
    public const int HTBOTTOMRIGHT = 17;
    public const int HTCAPTION = 0x2;
    public const int WMSZ_LEFT = 1;
    public const int WMSZ_RIGHT = 2;
    public const int WMSZ_TOP = 3;
    public const int WMSZ_TOPLEFT = 4;
    public const int WMSZ_TOPRIGHT = 5;
    public const int WMSZ_BOTTOM = 6;
    public const int WMSZ_BOTTOMLEFT = 7;
    public const int WMSZ_BOTTOMRIGHT = 8;

    public enum DwmWindowAttribute
    {
        WindowCornerPreference = 33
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

    public static int GetXLParam(IntPtr lParam) => unchecked((short)((long)lParam & 0xFFFF));

    public static int GetYLParam(IntPtr lParam) => unchecked((short)(((long)lParam >> 16) & 0xFFFF));
}
