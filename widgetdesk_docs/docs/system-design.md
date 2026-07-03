# System Design

WidgetDesk is shaped around deep runtime modules with small interfaces and clear seams. The purpose is to keep window behavior, rendering, data, theme, config, plugins, and actions independently testable and replaceable.

## Runtime Modules

```text
WidgetDesk.App
  -> AppHost
  -> ConfigStore
  -> PluginHost
  -> WidgetRuntime
  -> WindowManager
  -> RendererRegistry
  -> DataHub
  -> ThemeEngine
  -> ActionService
```

## Module Responsibilities

**AppHost** owns process-level concerns: startup, shutdown, single instance, tray, autostart, logging, command-line smoke/reset modes, and global exception handling.

**RuntimePaths** resolves the read-only bundled defaults directory and the user-writable data directory. The default user directory is `%AppData%/WidgetDesk`; tests and smoke commands can override it with `--user-data-dir`.

**ConfigStore** owns configuration seeding, loading, validation, migration, watching, semantic diffs, hot reload events, debounced writes, backups, and atomic writes. It also provides layout management commands: `ResetDesktopPositions` repositions instances by matching `WidgetType` to default layout positions, and `RestoreDefaultLayout` replaces the full layout document with default widgets. Lock state belongs to each widget instance, not to the whole layout document.

**PluginHost** owns capability discovery and registration. It feeds specific registries instead of becoming one giant registry. Built-in widgets may still use C# renderers, data providers, and actions, but their package, category, widget, size preset, and theme metadata should come from an installed built-in package manifest instead of hardcoded `RegisterWidget` calls.

**WidgetRuntime** turns layout and settings into running widget instances. It resolves widget definitions, creates renderers, connects instances to windows, and handles renderer rebuilds.

**WindowManager** owns real WPF widget windows and their desktop behavior: position, size, click-through, edit overlay, lock state, z-order strategy, drag, resize, and destruction.

**RendererRegistry** creates the selected renderer for a widget instance. Supported package implementation types are native and WebView2. Native renderers may be built into WidgetDesk or loaded from trusted compiled package assemblies. Web package renderers are local WebView2 entries resolved through `implementationRef`.

**DataHub** owns read data. It validates data keys, merges subscriptions, starts providers only when needed, caches snapshots, controls refresh, and broadcasts updates.

**ThemeEngine** owns visual token resolution and emits WPF resources and Web CSS variables from the same theme.

**ActionService** owns side effects. It executes controlled actions such as opening a launcher item, closing a widget, refreshing a widget, switching a theme, or opening a URL.

**Manager UI Shell** is a WebView2-hosted React application inside a WPF ManagerWindow. React owns the Manager's product UI, page layout, filtering, package/theme browsing, and interaction surfaces. WPF remains the native window host. The Manager UI is built with Vite, TypeScript, Tailwind CSS v4 through `@tailwindcss/vite`, and `lucide-react` icons.

**ManagerBridge** is the controlled command/state channel between the React Manager UI and C# runtime modules. It exposes typed Manager operations and state snapshots instead of giving JavaScript direct access to runtime objects or local files.

## Canonical Runtime Data Model

The runtime model separates package author intent, user-created instances, and desktop placement. Do not collapse these concepts into one `bounds` record.

```text
WidgetPackage
  id
  displayName
  author
  version
  categories[]
  widgetDefinitionIds[]
  themeIds[]
  defaultThemeId
  assetRefs[]
  dataProviderIds[]
  actionIds[]
```

Installed packages are local folders. The built-in package should be represented by a real package folder such as `packages/widgetdesk-core` or `packages/system`, not by Manager hardcoded labels.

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

`widgetdesk-core` is preferred over `default` because it describes ownership. `default` is ambiguous with default layout, default theme, and default settings.

```text
WidgetCategory
  id
  packageId
  displayName
  sortOrder
```

```text
WidgetDefinition
  widgetType
  packageId
  categoryId
  displayName
  description
  renderer: native | webview2
  implementationRef
  defaultSizePresetId
  defaultThemeId
  sizePresets[]
  requiredDataKeys[]
  permissions[]
  settingsSchema
  previewAssetRef
```

```text
SizePreset
  id
  displayName
  width
  height
  description
```

```text
WidgetInstance
  instanceId
  widgetType
  renderer
  enabled
  locked
  interactionMode
  selectedSizePresetId
  themeId
  placement
  settingsRef
```

```text
Placement
  anchor: TopLeft | TopRight | BottomLeft | BottomRight | Center
  offsetX
  offsetY
```

Rules:

- `WidgetPackage`, `WidgetCategory`, `WidgetDefinition`, `SizePreset`, package themes, package default theme, data providers, and actions are package-owned author data.
- `WidgetInstance.selectedSizePresetId`, `WidgetInstance.themeId`, `WidgetInstance.placement`, `enabled`, `locked`, and `settingsRef` are user state.
- The five built-in system widgets are package-owned author data. The current C# `PluginHost.RegisterBuiltIns` registration is a compatibility layer, not the desired source of truth.
- C# can still own trusted implementations such as built-in native renderers, data providers, and action handlers. It should not be the only place that defines package identity, categories, user-facing widget names, size presets, or package themes.
- Widget implementations are either native package implementations (`native/*.dll` or built-in native references) or local WebView2 assets. WidgetDesk does not treat package manifests as a universal drawing DSL.
- `WidgetInstance.themeId` must reference a Package Theme from the same Widget Package as its Widget Definition.
- `WidgetDefinition.defaultThemeId` can override the package default theme for that widget type.
- `WidgetPackage.defaultThemeId` affects only future instances created after the default changes.
- Runtime window `Rect` is derived from `WidgetDefinition.sizePresets[selectedSizePresetId]` plus `Placement` and the current work area.
- Raw absolute bounds may exist as a transient windowing value and Developer diagnostic, but not as the product persistence model.
- The Manager's normal UI must not expose free width and height entry.
- Manager UI light/dark mode is a separate Manager UI Theme and must not mutate desktop Widget Package Themes.

## Product Presentation Data Model

The Manager should receive product-shaped state, not raw runtime objects.

```text
ManagerState
  overview
  packageTree[]
  runningWidgets[]
  desktopLayout
  packageThemes[]
  developer
```

```text
PackageTreeNode
  packageId
  packageName
  categories[]
```

```text
CategoryNode
  categoryId
  categoryName
  widgets[]
```

```text
WidgetDefinitionSummary
  widgetType
  displayName
  description
  previewAssetRef
  sizePresets[]
  requiredDataKeys[]
  permissions[]
```

```text
RunningWidgetRow
  instanceId
  displayName
  packageName
  categoryName
  enabled
  locked
  interactionLabel
  selectedSizePreset
  selectedTheme
  availableThemes[]
  placement
  runtimeHealth
```

`PackageTreeNode` is used by the Widget Library. `RunningWidgetRow` is used by Running Widgets. Desktop Layout receives only lightweight desktop state such as edit mode, auto-save status, and last reset/default-restore result. It must not expose a global layout lock as if it overrides instance locks.

## Dependency Direction

```text
App
  -> Runtime / Windowing / Managers
  -> Core abstractions
```

Rules:

- Core abstractions do not depend on WPF.
- DataHub does not depend on WindowManager.
- ThemeEngine does not depend on concrete widgets.
- WidgetWindow does not depend on concrete business widgets.
- Renderer depends on a runtime context but does not own global lifecycle.

## Primary Creation Flow

```text
AppHost starts
  -> RuntimePaths resolves bundled defaults and user data
  -> ConfigStore seeds missing user files
  -> ConfigStore loads app.toml
  -> PackageCatalog discovers installed package folders
  -> PackageCatalog loads package.json, widgets/*.json, and themes/*.json
  -> ThemeEngine initializes
  -> DataHub initializes
  -> PluginHost registers trusted implementations and package-backed capabilities
  -> ConfigStore loads layout.json and widgets/*.json
  -> WidgetRuntime resolves WidgetInstance records
  -> RendererRegistry creates renderers
  -> WindowManager creates WidgetWindow instances
  -> Widget windows show and subscribe to data
```

## Widget Add And Placement Flow

```text
React Widget Library
  -> user selects package/category/widget definition
  -> user optionally chooses one Package Theme from the owning package
  -> ManagerBridge manager.addWidget(widgetType, optional sizePresetId, optional themeId)
  -> AppHost validates WidgetDefinition, SizePreset, and Package Theme ownership
  -> ConfigStore creates WidgetInstance user state
  -> themeId is selected by user, WidgetDefinition default theme, or Package default theme
  -> default Placement is assigned
  -> WidgetRuntime creates or reloads the instance
  -> WindowManager derives Rect from Placement + SizePreset
  -> RendererRegistry creates renderer
```

Widget Library clicks change the selected `WidgetDefinitionSummary` only. They must not open or mutate an existing `WidgetInstance`.

## Running Instance Update Flow

```text
React Running Widgets
  -> manager.switchSizePreset(instanceId, sizePresetId)
  -> ConfigStore updates selectedSizePresetId
  -> WidgetRuntime computes semantic diff
  -> WindowManager applies new derived Rect
  -> ConfigStore debounced atomic write
```

```text
React Running Widgets
  -> manager.switchInstanceTheme(instanceId, themeId)
  -> ConfigStore validates theme belongs to the instance's package
  -> ConfigStore updates WidgetInstance.themeId
  -> WidgetRuntime reloads or reapplies that instance's ResolvedTheme
  -> ConfigStore debounced atomic write
```

```text
React Widget Packages
  -> manager.setPackageDefaultTheme(packageId, themeId)
  -> ConfigStore validates theme belongs to package
  -> AppSettings.PackageDefaultThemes[packageId] is updated
  -> app.toml [package_defaults] is written atomically
  -> package default theme changes for future instances only
  -> existing WidgetInstance.themeId values are not rewritten
```

```text
WidgetWindow moved in edit mode
  -> WindowManager calculates Placement from current Rect and work area
  -> ConfigStore updates WidgetInstance.placement
  -> ConfigStore debounced atomic write
  -> ManagerBridge next state exposes anchor + offset
```

Size changes are preset switches. Position changes are placement updates. Normal user flows should not write arbitrary width and height.

## ManagerBridge Command Surface

ManagerBridge should expose commands that match product tasks:

```text
manager.getState
manager.addWidget
manager.setWidgetEnabled
manager.removeDesktopWidget
manager.switchSizePreset
manager.updatePlacement
manager.switchInstanceTheme
manager.setPackageDefaultTheme
manager.setWidgetLocked
manager.setAllWidgetsLocked
manager.resetDesktopPositions
manager.restoreDefaultLayout
manager.reloadLayout
manager.openConfigFolder
manager.switchPackageTheme
manager.updateWidgetSettings
```

`manager.updateDesktopWidget` may remain temporarily for compatibility, but new UI should call task-specific commands. If it accepts raw bounds, that path belongs in Developer diagnostics only.

`manager.setAllWidgetsLocked` is a batch convenience command that rewrites each `WidgetInstance.locked`. It is not a separate global lock state. New UI should prefer per-instance lock controls in Running Widgets and should avoid presenting a global "layout locked" state.

## Recommended Solution Shape

```text
WidgetDesk.sln
  src/
    WidgetDesk.App/
    WidgetDesk.Core/
    WidgetDesk.Config/
    WidgetDesk.Windowing/
    WidgetDesk.Runtime/
    WidgetDesk.Rendering/
    WidgetDesk.WebBridge/
    WidgetDesk.DataHub/
    WidgetDesk.Theming/
    WidgetDesk.Plugins/
    WidgetDesk.Actions/
    WidgetDesk.ManagerUi/
    WidgetDesk.Widgets.Builtin/
    WidgetDesk.Manager/
  widgets/
  themes/
  docs/
  samples/
  tests/
```

This is a planning baseline, not a command to create every project on day one. Create modules when the corresponding interface earns its keep.

## Deep Module Targets

The first deep-module targets are:

- `WindowManager`: one interface for many Win32 and WPF window behaviors.
- `DataHub`: one subscription interface for provider lifecycle, caching, refresh, and fan-out.
- `ConfigStore`: one semantic config interface for files, validation, hot reload, and writes.
- `RuntimePaths`: one path policy for packaged defaults and user-writable state.
- `ThemeEngine`: one theme interface for WPF and Web outputs.
- `WebBridge`: one controlled message interface between Web Widget JS and runtime capabilities.
- `ManagerBridge`: one controlled message interface between React Manager UI and AppHost/runtime capabilities.

Avoid shallow pass-through wrappers around every class. A seam becomes useful when there are real adapters or meaningful complexity behind it.
