# Config, Theme, Plugin, And Action

These support systems keep WidgetDesk maintainable after the first prototype becomes a daily-use tool.

## ConfigStore

Use multiple configuration files by responsibility instead of one large `config.json`.

```text
%AppData%/WidgetDesk/
  config/
    app.toml
    layout.json
    plugins.json
    widgets/
      clock-main.json
      weather-main.json
      performance-main.json
  packages/
    widgetdesk-core/
      package.json
      widgets/
        clock.json
        performance.json
        launcher.json
        weather.json
        calendar.json
      themes/
        macos-glass.json
        minimal-solid.json
      assets/
        previews/
```

Published builds seed this user directory from read-only bundled defaults in `artifacts/widgetdesk-mvp/defaults/`. Development and smoke tests can override the user directory with `--user-data-dir <path>`.

## File Roles

`app.toml` stores application-level settings such as language, tray, startup behavior, global windowing defaults, layout grid, Manager UI theme, data refresh policy, WebView2 limits, and plugin toggles.

`layout.json` stores which widget instances exist and their placement, selected package theme, and window behavior.

`widgets/*.json` stores per-instance business settings and theme overrides.

`plugins.json` stores plugin enablement and plugin-specific state.

`packages/<packageId>/` stores installed package author data: package metadata, widget definitions, package-owned themes, assets, and web widget files. The built-in system widgets should live in a protected package folder such as `widgetdesk-core` or `system`.

Packaged output should not contain editable top-level `config/`, `themes/`, `widgets/`, or `packages/` directories. User-writable state and installed package copies belong under `%AppData%/WidgetDesk`; packaged defaults belong under `defaults/`.

## Layout Data Shape

`layout.json` is user state. It should persist widget existence, selected author size preset, placement, and lightweight window behavior.

```json
{
  "widgets": [
    {
      "instanceId": "clock-main",
      "widgetType": "core.clock",
      "renderer": "wpf",
      "enabled": true,
      "locked": false,
      "interactionMode": "Passive",
      "selectedSizePresetId": "medium",
      "themeId": "macos-glass",
      "placement": {
        "anchor": "TopLeft",
        "offsetX": 80,
        "offsetY": 80
      },
      "settingsRef": "widgets/clock-main.json"
    }
  ]
}
```

Rules:

- `selectedSizePresetId` must reference a preset on the corresponding `WidgetDefinition`.
- `themeId` must reference a Package Theme owned by the same Widget Package as the corresponding `WidgetDefinition`.
- `locked` is per widget instance. There is no persistent global layout lock.
- `placement` is the persisted position model.
- Width and height are not stored as normal user layout state.
- Existing `bounds` data may be read during migration and shown in Developer diagnostics, but new writes should prefer `selectedSizePresetId` and `placement`.
- Layout writes are automatic and debounced after user placement changes.

## Widget Definition Data Shape

Widget definitions are package-owned author data, not user state.

The five built-in system widgets should follow the same package file model as imported widgets. Their WPF renderers and trusted data/action providers can still be implemented in C#, but their package identity, category, display name, description, size presets, default theme, permissions, and preview metadata should be read from package manifests.

Recommended built-in package layout:

```text
packages/
  widgetdesk-core/
    package.json
    widgets/
      clock.json
      performance.json
      launcher.json
      weather.json
      calendar.json
    themes/
      macos-glass.json
      minimal-solid.json
    assets/
      previews/
```

`widgetdesk-core` is preferred over `default` because the latter is overloaded with default layout, default theme, and default settings.

```json
{
  "widgetType": "core.clock",
  "packageId": "widgetdesk-core",
  "categoryId": "time-date",
  "displayName": "Clock",
  "description": "Desktop time and date widget.",
  "renderer": "native",
  "implementationRef": "native:WidgetDesk.ClockRenderer",
  "defaultSizePresetId": "medium",
  "defaultThemeId": "macos-glass",
  "sizePresets": [
    {
      "id": "small",
      "displayName": "Small",
      "width": 240,
      "height": 112,
      "description": "Compact time display."
    },
    {
      "id": "medium",
      "displayName": "Medium",
      "width": 320,
      "height": 150,
      "description": "Default clock layout."
    }
  ],
  "requiredDataKeys": ["time.now"],
  "permissions": ["data.time.read"],
  "settingsSchema": {}
}
```

Rules:

- Every widget definition has at least one size preset.
- `defaultSizePresetId` must point to one of `sizePresets`.
- `defaultThemeId`, when present, must point to a theme owned by the same package as the widget definition.
- `renderer` must be `native` or `webview2` for supported package implementations.
- `implementationRef` resolves to either a built-in/native renderer type or a local web entry point.
- The Manager displays size presets as author choices.
- The runtime derives actual window dimensions from the selected preset.

## Package Catalog Data Shape

`PackageCatalog` is the product-facing read model for installed package contents.

```json
{
  "packages": [
    {
      "id": "widgetdesk-core",
      "displayName": "System Widgets",
      "author": "WidgetDesk",
      "version": "0.1.0",
      "categories": [
        { "id": "time-date", "displayName": "Time And Date", "sortOrder": 10 },
        { "id": "system-status", "displayName": "System Status", "sortOrder": 20 }
      ],
      "widgetDefinitionIds": ["core.clock", "core.calendar", "core.performance"],
      "themeIds": ["macos-glass", "minimal-solid"],
      "defaultThemeId": "macos-glass"
    }
  ]
}
```

The Manager's Widget Library should render this as package -> category -> widget. Runtime registries can stay optimized for lookup by id, but the Manager should not reconstruct package structure from hardcoded strings.

## Package Discovery

Package discovery scans installed package folders:

```text
%AppData%/WidgetDesk/packages/*/package.json
  -> package metadata
  -> widgets/*.json as WidgetDefinition author data
  -> themes/*.json as package-owned ThemeManifest author data
  -> assets/* as package assets
```

The current C# `PluginHost.RegisterBuiltIns` path is only a compatibility layer. The desired source of truth is a package catalog loaded from package manifests, including the protected built-in `widgetdesk-core` package.

## Hot Reload

```text
FileWatcher
  -> debounce
  -> read
  -> validate
  -> calculate semantic diff
  -> emit config change event
  -> affected module updates locally
```

Config hot reload must be semantic. A placement or size preset change should move or resize a window, not rebuild the whole runtime.

All writes must be debounced, atomic, backed up when useful, and protected against internal write loops.

## ThemeEngine

ThemeEngine resolves desktop widget design tokens into both WPF and Web outputs.

```text
theme.json
  -> Design Tokens
  -> ResolvedTheme
      -> WPF ResourceDictionary
      -> Web CSS Variables
```

Token groups:

- `color.*`
- `radius.*`
- `shadow.*`
- `blur.*`
- `font.*`
- `spacing.*`
- `animation.*`
- `edit.*`

Desktop widget theme selection order:

```text
user-selected instance theme
  -> WidgetDefinition default theme
  -> WidgetPackage default theme
  -> package fallback theme
```

Token override order inside a selected Package Theme:

```text
package theme tokens
  -> widget type variant
  -> widget instance token overrides
```

MVP themes:

- macOS glass light/dark
- minimal solid

Do not build a full theme editor in MVP.

### Package Themes

Themes are distributed by packages and apply within their owning package. There is no separate global theme layer for unrelated packages.

```text
ThemeManifest
  id
  displayName
  packageId
  tokens
  widgetVariants[]
```

Rules:

- Every theme has exactly one owning package.
- A package theme changes widgets from that package.
- A widget instance can only select themes from the package that owns its widget definition.
- A package can expose multiple themes.
- A package default theme affects only future instances.
- A Widget Definition can specify its own default theme.
- Manager UI light/dark mode is not a Package Theme and must be stored separately from desktop widget theme state.
- Widget-specific appearances are represented as variants inside the package theme.
- The Manager should group themes by owning package so users understand what a theme changes.

Theme data flow:

```text
PackageCatalog
  -> package theme list and package default theme
  -> Widget Library add panel offers only themes from the selected widget's package
  -> manager.addWidget writes WidgetInstance.themeId
  -> WidgetRuntime loads ResolvedTheme for that instance
  -> Renderer receives theme tokens
```

Instance theme switch flow:

```text
Running Widgets instance details
  -> manager.switchInstanceTheme(instanceId, themeId)
  -> ConfigStore validates same package ownership
  -> WidgetInstance.themeId is updated
  -> WidgetRuntime reapplies that instance's ResolvedTheme
```

## PluginHost

The first plugin goal is internal extensibility, not a public marketplace.

Built-in widgets should register through the plugin/package model so the runtime is not hardcoded around specific widget types.

C# remains the place for trusted implementations such as WPF renderers, built-in data providers, and built-in actions. It should not be the only source of product metadata for the five system widgets.

Registries:

- PackageCatalog
- WidgetRegistry
- RendererRegistry
- DataProviderRegistry
- ActionRegistry
- ThemeRegistry

Plugin types:

- WidgetPlugin
- DataProviderPlugin
- ActionPlugin
- ThemePlugin
- RendererPlugin

A plugin registers capabilities. It does not create windows.

`PackageCatalog` is the product-facing registry for installed packages. It should connect widgets, package themes, data providers, actions, and assets back to their owning package. `WidgetRegistry` and `ThemeRegistry` remain runtime registries; they should not be the Manager's only source of organization.

Package registration flow:

```text
Plugin registers package metadata
  -> PackageCatalog stores package, categories, widgets, themes, assets, providers, actions
  -> WidgetRegistry stores WidgetDefinition by widgetType
  -> ThemeRegistry stores ThemeManifest by theme id
  -> ManagerBridge.BuildState builds package tree and details from PackageCatalog + runtime definitions
```

Do not make the React Manager infer package trees from display names or widget groups.

Current implementation note: as of commit `54733e2`, `ManagerPresentation` no longer owns package grouping as the source of truth. It remains a formatting and compatibility helper; package tree, theme packages, widget library, and running widget package ownership are built from `PackageCatalog`.

## Widget Package Implementation Types

WidgetDesk supports two package implementation types for extension work: Native Widget Packages and Web Widget Packages. The package manifest is metadata and wiring; it is not a full drawing DSL.

### Native Widget Packages

Native packages ship compiled .NET assemblies or reference built-in trusted renderers.

```text
packages/
  system-monitor-pro/
    package.json
    widgets/
      cpu-monitor.json
    themes/
      default.json
    native/
      SystemMonitorPro.dll
```

Native widget manifests use `renderer: "native"` and an implementation reference:

```json
{
  "widgetType": "system-monitor-pro.cpu",
  "packageId": "system-monitor-pro",
  "renderer": "native",
  "implementationRef": "native:SystemMonitorPro.CpuMonitorWidget"
}
```

Do not compile C# source files from package folders on the user's machine. Native packages should be built with a WidgetDesk SDK and distributed as compiled assemblies. Public third-party native loading is trusted-code behavior and must wait for versioning, diagnostics, and signing policy.

### Web Widget Packages

Web packages ship local WebView2 assets:

```text
packages/
  nice-weather/
    package.json
    widgets/
      weather.json
    web/
      weather-card/
        index.html
        widget.js
        style.css
```

Web widget manifests use `renderer: "webview2"` and a local web entry:

```json
{
  "widgetType": "nice-weather.card",
  "packageId": "nice-weather",
  "renderer": "webview2",
  "implementationRef": "web/weather-card/index.html"
}
```

They use WebBridge for data and actions.

## Native Plugin Strategy

Native packages are trusted code, not a security sandbox.

Suggested progression:

- `v0.1`: built-in native package model through package manifests
- `v0.2`: Web Widget packages using WebBridge
- `v0.3`: stable WidgetDesk SDK interfaces for native renderer/provider/action modules
- `v0.5`: trusted native package loading from `native/*.dll`
- `v1.0+`: package signing, compatibility policy, and possible out-of-process isolation

There is no MVP requirement to build a marketplace, sandbox, or runtime source-code compiler.

## ActionService

ActionService executes side effects.

Initial actions:

- `launcher.open`
- `system.openUrl`
- `widget.close`
- `widget.refresh`
- `widget.toggleLock`
- `widget.toggleClickThrough`
- `theme.switch`
- `layout.save`

Web Widget action calls flow through:

```text
JS SDK
  -> WebBridge
  -> PermissionService
  -> ActionService
  -> ActionHandler
```

Permissions:

- `action.launcher.open`
- `action.system.openUrl`
- `action.widget.close`
- `action.theme.switch`
