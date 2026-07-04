# Support Native And Web Widget Packages

WidgetDesk will focus its extensibility model on two package implementation types:

- Native Widget Packages
- Web Widget Packages

WidgetDesk will not pursue a Rainmeter-style universal drawing DSL as an MVP direction. Rainmeter's declarative Measure/Meter model is powerful for low-code skins, but WidgetDesk is choosing higher implementation freedom through native .NET code and WebView2 assets.

## Decision

Every installed Widget Package is described by package manifests, but the widget implementation is provided by either a native assembly or local web assets.

```text
Widget Package
  -> package.json
  -> widgets/*.json
  -> themes/*.json
  -> native/*.dll       optional for native packages
  -> web/**             optional for web packages
  -> assets/**
```

`widgets/*.json` is not a full UI drawing language. It describes metadata, ownership, renderer type, implementation reference, size presets, theme choices, permissions, data dependencies, and settings schema.

## Native Widget Package

Native packages ship compiled .NET assemblies, not C# source files that WidgetDesk compiles on the user's machine.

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

Example widget manifest:

```json
{
  "widgetType": "system-monitor-pro.cpu",
  "packageId": "system-monitor-pro",
  "displayName": "CPU Monitor",
  "renderer": "native",
  "implementationRef": "native:SystemMonitorPro.CpuMonitorWidget",
  "defaultSizePresetId": "medium",
  "sizePresets": [
    { "id": "medium", "displayName": "Medium", "width": 320, "height": 180 }
  ],
  "requiredDataKeys": ["system.performance"],
  "permissions": ["data.system.cpu.read"]
}
```

Native package loading requires a stable WidgetDesk SDK:

```text
WidgetDesk SDK interfaces
  -> package DLL implements widget module or renderer factory
  -> runtime loads trusted assembly
  -> package registers renderers, providers, and actions
```

Native packages are trusted code. MVP can support built-in native packages first and defer public third-party native loading until versioning, signing, diagnostics, and crash behavior are ready.

The migration from built-in native implementations to package DLL loading is planned in `docs/implementation/native-dll-package-plan.md`. The key sequence is: first resolve built-in native renderers by `implementationRef`, then define a narrow WidgetDesk SDK contract, then load trusted `native/*.dll` assemblies, and only then add trust and compatibility policy.

## Web Widget Package

Web packages ship local WebView2 assets.

```text
packages/
  weather-pack/
    package.json
    widgets/
      weather-card.json
    themes/
      default.json
    web/
      weather-card/
        index.html
        assets/
          widget.js
          style.css
```

Example widget manifest:

```json
{
  "widgetType": "weather-pack.card",
  "packageId": "weather-pack",
  "displayName": "Weather Card",
  "renderer": "webview2",
  "implementationRef": "web/weather-card/index.html",
  "defaultSizePresetId": "medium",
  "sizePresets": [
    { "id": "medium", "displayName": "Medium", "width": 360, "height": 220 }
  ],
  "requiredDataKeys": ["weather.current"],
  "permissions": ["data.weather.read"]
}
```

Web widgets use WebBridge for DataHub reads and ActionService calls. They must not access local files, processes, or external navigation directly.

## Consequences

- Package manifests become the source of product metadata.
- Native C# implementation is allowed, but as compiled package assemblies or built-in trusted assemblies, not as source files compiled at runtime.
- Web widgets remain the best path for rich HTML/CSS/Canvas/SVG interfaces.
- WidgetDesk avoids building a separate generic drawing DSL in MVP.
- Package import and marketplace behavior remain separate product problems.
- The Manager should show implementation type as an advanced detail, not as the primary user concept.

## Current Implementation

As of commit `54733e2`, built-in widgets are described by `src/WidgetDesk.App/defaults/packages/widgetdesk-core/widgets/*.json`. Native built-ins use package metadata plus trusted built-in C# renderers. The built-in weather widget uses `renderer: "webview2"` with `implementationRef: "web/weather-card/index.html"`, and `ConfigStore.ResolveWebWidgetEntry` resolves package-local `web/**` entries from the package catalog. Public native package loading remains future SDK work.
