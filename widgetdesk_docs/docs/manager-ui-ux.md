# Manager UI And Information Architecture

The Manager is the product-facing control center for WidgetDesk. It should no longer read as a runtime debug panel, even though it must keep diagnostic capability available for development and support.

## Core Direction

The Manager should organize the product around user concepts:

```text
Widget Package
  -> Widget Group
  -> Widget
  -> Desktop Widget
```

The current runtime concepts remain important, but they belong in advanced details or developer diagnostics:

```text
widgetType
renderer
instanceId
bounds
settings JSON
DataHub state
PluginHost registry
WebBridge messages
```

## Concept Model

**Widget Package**:
The distribution and installation unit. A package can contain widget definitions, Web Widget assets, themes, icons, previews, data providers, actions, default layouts, and documentation.

Examples:

- `WidgetDesk Core`, shown as `System Widgets`
- `macOS Glass Suite`
- `Minimal System Monitor`
- `Developer Dashboard Pack`

Package-level actions:

- import
- enable or disable
- remove, when not a protected built-in package
- view package contents
- view included widgets and themes
- view permissions, author, and version

Packages should not represent concrete widgets already placed on the desktop. That is the job of Desktop Widgets.

Packages are not a cosmetic grouping. The Manager should treat packages as the primary organization model, similar to how Rainmeter users understand installed skin suites. The built-in package is only the first package, not a hardcoded label.

The Manager should eventually read package information from a real package catalog:

```text
PackageCatalog
  -> Package
      -> Groups
      -> Widgets
      -> Themes
      -> Assets
      -> Data Providers
      -> Actions
      -> Default Layouts
```

Until package import exists, `WidgetDesk Core` should still be represented as a first-class package in this catalog.

**Widget Group**:
A display category inside a package. Groups help users browse and filter widgets.

The built-in package should start with these groups:

- Time And Date: clock, calendar
- System Status: performance monitor
- Information Services: weather
- Quick Actions: launcher

**Widget**:
A user-facing widget type that can be added to the desktop. It maps to `WidgetDefinition`, but the UI should call it a widget, not a definition.

Widget cards should show:

- name
- short description
- preview
- package
- group
- recommended size
- interaction capability
- permission needs
- add action

Advanced details can show `widgetType`, default renderer, required data keys, permissions, settings schema, and raw manifest data.

**Desktop Widget**:
A concrete `WidgetInstance` already placed on the desktop. Desktop Widgets are what users move, lock, hide, configure, and remove.

Desktop Widget rows or cards should show:

- display name
- source widget
- package and group
- enabled or hidden state
- locked state
- interaction behavior
- simplified position and size
- runtime health
- quick actions

Advanced details can show instance id, widget type, renderer, raw bounds, and settings JSON.

## Runtime Mapping

| Runtime concept | Manager UI concept |
|---|---|
| `PluginHost` | Widget Package catalog |
| `WidgetDefinition` | Widget in the widget library |
| `WidgetInstance` | Desktop Widget |
| `Renderer` | Advanced implementation detail |
| `DataProvider` | Data source and permission detail |
| `Action` | Widget capability |
| `layout.json` | Desktop layout |
| `widgets/*.json` | Widget settings |
| `ThemeEngine` | Themes page |
| `ManagerWindow` | Manager |

The runtime architecture does not need to be replaced for this shift. The Manager needs a product-facing model layered over the existing runtime model.

## Recommended Navigation

The Manager should use task-focused navigation:

```text
Overview
Desktop Widgets
Widget Library
Widget Packages
Themes
Settings
Developer
```

## Overview

Purpose: show the current runtime state and common actions without exposing internal identifiers.

Recommended content:

- edit mode state
- current theme
- number of Desktop Widgets
- Web Widget count
- data health
- quick actions:
  - enter or exit edit mode
  - add widget
  - open config folder
  - reload layout

Do not show `core.clock`, `webview2`, `instanceId`, raw settings JSON, or DataHub internals on the default Overview page.

## Desktop Widgets Page

Purpose: manage concrete widgets already placed on the desktop.

Default rows or cards should prioritize user-friendly labels:

```text
Clock
System Widgets / Time And Date
Position: 80, 80
Size: Medium
State: Visible
Interaction: Click-through
[Configure] [Locate] [Lock] [Remove]
```

Recommended fields:

- widget name
- package
- group
- visible or hidden state
- locked state
- interaction behavior
- simplified position and size
- quick actions

Advanced details:

- `instanceId`
- `widgetType`
- `renderer`
- raw bounds
- settings JSON

## Widget Library Page

Purpose: the primary way to add widgets.

Users should browse and add widgets from the library, not choose raw `widgetType` and `renderer` values.

Recommended structure:

```text
Widget Library
  System Widgets
    Time And Date
      Clock
      Calendar
    System Status
      Performance
    Information Services
      Weather
    Quick Actions
      Launcher
```

Widget cards should include preview, name, description, recommended size, permission indicator, and Add button.

Renderer choice should be hidden by default. For example, Weather can use WebView2 internally while the library simply presents it as Weather.

## Widget Packages Page

Purpose: manage installed packages.

Package cards should show:

- package name
- author
- version
- enabled state
- count of widgets, themes, and data sources
- view contents action

Built-in packages can be protected from removal. Imported packages can later support disable and delete flows.

## Themes And Packages

Themes have a source package, but their application scope is separate from their source.

```text
Theme
  -> originPackageId
  -> scope: global | package | widget
  -> targetPackageIds
  -> targetWidgetTypes
  -> tokens
```

This means:

- a theme belongs to the package that provides it
- a theme can be global if it uses common ThemeEngine tokens
- a theme can be package-scoped when it is designed for a specific package suite
- a theme can be widget-scoped when it only applies to a specific widget type

The Themes page should not flatten all themes into one undifferentiated list. It should show where a theme comes from and what it is intended to affect.

Examples:

- `macos-glass`: provided by `WidgetDesk Core`, scope `global`
- `minimal-solid`: provided by `WidgetDesk Core`, scope `global`
- `glass-weather-compact`: provided by a weather package, scope `widget`, target `core.weather`

Package-specific themes can be shown inside both the Widget Packages page and the Themes page. The same theme should not be duplicated as separate concepts; it is one theme with source and scope metadata.

## Widget Configuration Panel

When a Desktop Widget is selected, its configuration should be grouped by user tasks:

```text
Basics
  Visible
  Locked
  Interaction behavior

Layout
  X
  Y
  Width
  Height
  Size preset

Content
  Widget-specific settings

Appearance
  Use global theme
  Per-widget theme override

Advanced
  widgetType
  renderer
  instanceId
  settings JSON
```

Settings JSON remains useful but should be an advanced escape hatch, not the main configuration experience.

## Themes Page

Purpose: choose appearance through ThemeEngine, not by editing each widget.

Recommended content:

- current theme
- theme list
- optional light/dark/system mode
- global visual controls that map to design tokens over time

The MVP does not need a full theme editor.

## Settings Page

Purpose: configure global behavior.

Recommended groups:

- Startup: tray icon, future autostart
- Window behavior: default click-through policy, edit-mode shortcut, lock behavior
- Layout: grid snapping, grid size, snap threshold
- WebView2: max Web Widgets, developer tools, external navigation policy
- Data: refresh intervals and low-power mode

Only settings backed by runtime behavior should be editable. Future settings can be documented as planned but should not appear as fake controls.

## Developer Page

Purpose: preserve the current ManagerWindow diagnostic value without making it the default user experience.

Recommended content:

- running widget list
- `widgetType`
- renderer
- `instanceId`
- raw bounds
- raw settings JSON
- layout JSON
- DataHub subscriptions
- WebBridge logs
- PluginHost registry
- theme tokens
- crash log path

Developer capability should not be removed; it should be isolated from the default user flow.

## Product Principles

**Default to user concepts**:
Show Clock, Weather, System Widgets, visible, locked, and click-through before showing `core.clock`, `weather-main`, `Passive`, `Interactive`, or `webview2`.

**Add widgets from the library**:
The normal flow is Widget Library -> Widget -> Add To Desktop, not widget type + renderer + Add.

**Separate package, widget, and instance responsibilities**:
Packages are installed sets. Widgets are types that can be added. Desktop Widgets are concrete objects already placed.

**Keep advanced information available**:
Do not delete runtime fields. Move them into Advanced or Developer areas.

**Manager is a product control center**:
It should help users answer: what do I have, what can I add, what is on my desktop, how do I configure it, how do I change appearance, and where do I inspect problems?

## Implementation Phases

### Phase 1: Information Architecture

Keep existing Manager functions, but reorganize them into pages or tabs:

```text
Overview
Desktop Widgets
Widget Library
Themes
Developer
```

Move raw grid, JSON editor, and runtime status into Developer or Advanced sections.

### Phase 2: Widget Library Cards

Create a Widget Library page grouped by package and group. Add widgets through cards instead of raw `widgetType` and renderer selectors.

### Phase 3: Desktop Widgets Product View

Replace the default developer table with a user-friendly Desktop Widget list. Keep advanced technical fields expandable.

### Phase 4: Widget Package Catalog

Expose package metadata from PluginHost or a package catalog so the Manager can show built-in and imported packages.

The package catalog must become real before Manager UI polish goes further. Hardcoded package names such as `System Widgets` are acceptable only as a temporary compatibility layer.

### Phase 5: Manager Visual Alignment

Apply ThemeEngine tokens to the Manager itself so it feels like part of WidgetDesk.

## Next Implementation Target

The next Manager slice should be a vertical tracer bullet:

```text
PackageCatalog
  -> WidgetDesk Core package metadata
  -> Widget Library grouped by package and group
  -> Themes grouped by source package and scope
  -> Desktop Widgets showing source package
```

It should not implement package import, marketplace behavior, full theme editing, or a new plugin system. It should make the built-in package model real and remove Manager hardcoding around package names and groups.
