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
  themes/
    macos-glass.json
    minimal-solid.json
  widgets/
    weather-card/
      widget.json
      dist/index.html
```

Published builds seed this user directory from read-only bundled defaults in `artifacts/widgetdesk-mvp/defaults/`. Development and smoke tests can override the user directory with `--user-data-dir <path>`.

## File Roles

`app.toml` stores application-level settings such as language, tray, startup behavior, global windowing defaults, layout grid, theme, data refresh policy, WebView2 limits, and plugin toggles.

`layout.json` stores which widget instances exist and their placement and window behavior.

`widgets/*.json` stores per-instance business settings and theme overrides.

`plugins.json` stores plugin enablement and plugin-specific state.

Packaged output should not contain editable top-level `config/`, `themes/`, or `widgets/` directories. Those are user state and belong under `%AppData%/WidgetDesk`; packaged defaults belong under `defaults/`.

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

Config hot reload must be semantic. A layout bounds change should move a window, not rebuild the whole runtime.

All writes must be debounced, atomic, backed up when useful, and protected against internal write loops.

## ThemeEngine

ThemeEngine resolves design tokens into both WPF and Web outputs.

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

Theme override order:

```text
global theme
  -> package-scoped theme
  -> widget type override
  -> widget instance override
```

MVP themes:

- macOS glass light/dark
- minimal solid

Do not build a full theme editor in MVP.

### Theme Source And Scope

Themes are distributed by packages, but they are not always limited to their source package.

```text
ThemeManifest
  id
  displayName
  originPackageId
  scope: global | package | widget
  targetPackageIds[]
  targetWidgetTypes[]
  tokens
```

Rules:

- Every theme has one source package.
- Global themes can apply across packages when they use shared ThemeEngine tokens.
- Package-scoped themes are intended for one or more packages.
- Widget-scoped themes are intended for one or more widget types.
- The Manager should show both source package and scope so users understand what a theme changes.

## PluginHost

The first plugin goal is internal extensibility, not a public marketplace.

Built-in widgets should register through the plugin model so the runtime is not hardcoded around specific widget types.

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

`PackageCatalog` is the product-facing registry for installed packages. It should connect widgets, themes, data providers, actions, and assets back to their package of origin. `WidgetRegistry` and `ThemeRegistry` remain runtime registries; they should not be the Manager's only source of organization.

## Web Widget Packages

Web Widget packages are the earliest external extension shape:

```text
widgets/
  nice-weather/
    widget.json
    dist/
      index.html
      widget.js
      style.css
```

They use WebBridge for data and actions.

## .NET Plugin Strategy

Same-process .NET plugins are trusted code, not a security sandbox.

Suggested progression:

- `v0.1`: built-in plugin model only
- `v0.2`: Web Widget packages
- `v0.3`: provider and action extension points
- `v0.5`: trusted .NET plugin experiment
- `v1.0+`: consider out-of-process isolation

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
