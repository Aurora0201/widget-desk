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

**ConfigStore** owns configuration seeding, loading, validation, migration, watching, semantic diffs, hot reload events, debounced writes, backups, and atomic writes.

**PluginHost** owns capability discovery and registration. It feeds specific registries instead of becoming one giant registry.

**WidgetRuntime** turns layout and settings into running widget instances. It resolves widget definitions, creates renderers, connects instances to windows, and handles renderer rebuilds.

**WindowManager** owns real WPF widget windows and their desktop behavior: position, size, click-through, edit overlay, lock state, z-order strategy, drag, resize, and destruction.

**RendererRegistry** creates the selected renderer for a widget instance. Initial adapters are WPF and WebView2.

**DataHub** owns read data. It validates data keys, merges subscriptions, starts providers only when needed, caches snapshots, controls refresh, and broadcasts updates.

**ThemeEngine** owns visual token resolution and emits WPF resources and Web CSS variables from the same theme.

**ActionService** owns side effects. It executes controlled actions such as opening a launcher item, closing a widget, refreshing a widget, switching a theme, or opening a URL.

**Manager UI Shell** is a WebView2-hosted React application inside a WPF ManagerWindow. React owns the Manager's product UI, page layout, filtering, package/theme browsing, and interaction surfaces. WPF remains the native window host. The Manager UI is built with Vite, TypeScript, Tailwind CSS v4 through `@tailwindcss/vite`, and `lucide-react` icons.

**ManagerBridge** is the controlled command/state channel between the React Manager UI and C# runtime modules. It exposes typed Manager operations and state snapshots instead of giving JavaScript direct access to runtime objects or local files.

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
  -> ThemeEngine initializes
  -> DataHub initializes
  -> PluginHost registers built-in capabilities
  -> ConfigStore loads layout.json and widgets/*.json
  -> WidgetRuntime resolves WidgetInstance records
  -> RendererRegistry creates renderers
  -> WindowManager creates WidgetWindow instances
  -> Widget windows show and subscribe to data
```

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
