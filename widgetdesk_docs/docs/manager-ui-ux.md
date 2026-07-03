# Manager UI And Information Architecture

The Manager is the product-facing control center for WidgetDesk. It should no longer read as a runtime debug panel, even though it must keep diagnostic capability available for development and support.

The Manager should be rendered by a React UI hosted in WebView2. WPF remains the native shell for the Manager window and owns desktop/runtime integration; React owns the Manager's visual layout, page composition, and product interactions.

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
- available size presets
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
- simplified anchor, offset, and selected size preset
- runtime health
- quick actions

Advanced details can show instance id, widget type, renderer, raw bounds, and settings JSON.

**Size Preset**:
Each widget author defines the supported sizes for that widget. Users switch between those presets in instance configuration; they do not type arbitrary width and height values.

**Anchor + Offset Placement**:
Widget position is stored as an anchor plus offset, not as absolute-only coordinates. This allows a user's desktop arrangement to survive common resolution changes.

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

## Rendering Architecture

The Manager uses a hybrid desktop architecture:

```text
WPF ManagerWindow
  -> WebView2
      -> React Manager UI
          -> ManagerBridge messages
              -> AppHost / PackageCatalog / WidgetRuntime / ConfigStore / ThemeEngine
          <- Manager state snapshots and command results
```

Rules:

- React renders Manager pages: Overview, Widget Packages, Running Widgets, Desktop Layout, Widget Library, Themes, Settings, and Developer.
- WPF owns the native window, tray integration, lifetime, and process-level concerns.
- The React UI must not read or write local files directly.
- The React UI must not manipulate WidgetRuntime, ConfigStore, or ThemeEngine directly.
- All local capability calls go through ManagerBridge commands with typed request and response payloads.
- ManagerBridge is separate from WebBridge. WebBridge is for Web Widgets; ManagerBridge is for the trusted first-party Manager UI.
- This does not turn the whole application into an Electron-style browser shell. Widget windows and desktop behavior remain WPF/Win32-owned.

Frontend stack:

- `React` renders the Manager UI.
- `Vite` builds the Manager UI as local static assets.
- `TypeScript` is required for ManagerBridge request and state shapes.
- `Tailwind CSS v4` is the styling system and is wired through `@tailwindcss/vite`.
- `lucide-react` is the icon system for navigation, actions, status chips, and tool controls.
- Prefer Tailwind utility classes in React components. Keep `src/WidgetDesk.ManagerUi/src/styles.css` limited to Tailwind import, theme variables, and minimal global base styles.
- Do not add a traditional `tailwind.config.js` unless Tailwind v4 project needs outgrow CSS `@theme` tokens.

Recommended frontend project shape:

```text
src/WidgetDesk.ManagerUi/
  package.json
  vite.config.ts
  index.html
  src/
    main.tsx
    bridge.ts
    styles.css
    types.ts
    pages/
    components/
  dist/
```

The published React build should be loaded by ManagerWindow through WebView2 from bundled local assets. `dist/` is committed for now so the desktop app can run without requiring a frontend build step first.

## Manager State Contract

ManagerBridge should return a product-facing state snapshot. React should render from this state and should not reconstruct package trees or runtime relationships from raw ids.

```ts
type ManagerState = {
  overview: ManagerOverview;
  packageTree: PackageTreeNode[];
  runningWidgets: RunningWidgetRow[];
  desktopLayout: DesktopLayoutState;
  packageThemes: PackageThemeGroup[];
  developer: DeveloperState;
};
```

```ts
type PackageTreeNode = {
  packageId: string;
  packageName: string;
  author?: string;
  version?: string;
  categories: CategoryNode[];
};

type CategoryNode = {
  categoryId: string;
  categoryName: string;
  widgets: WidgetDefinitionSummary[];
};

type WidgetDefinitionSummary = {
  widgetType: string;
  displayName: string;
  description: string;
  previewAssetRef?: string;
  defaultSizePresetId: string;
  sizePresets: SizePresetView[];
  requiredDataKeys: string[];
  permissions: string[];
};
```

```ts
type SizePresetView = {
  id: string;
  displayName: string;
  width: number;
  height: number;
  description?: string;
};

type PlacementView = {
  anchor: "TopLeft" | "TopRight" | "BottomLeft" | "BottomRight" | "Center";
  offsetX: number;
  offsetY: number;
};
```

```ts
type RunningWidgetRow = {
  instanceId: string;
  widgetType: string;
  displayName: string;
  packageId: string;
  packageName: string;
  categoryName: string;
  enabled: boolean;
  locked: boolean;
  interactionLabel: string;
  selectedSizePresetId: string;
  selectedSizePresetName: string;
  availableSizePresets: SizePresetView[];
  placement: PlacementView;
  runtimeHealth: "Running" | "Disabled" | "MissingDefinition" | "Error";
};
```

```ts
type DesktopLayoutState = {
  editMode: boolean;
  layoutLocked: boolean;
  autoSaveState: "Idle" | "Pending" | "Saving" | "Error";
  lastSavedAt?: string;
};
```

Developer state may include raw `bounds`, `renderer`, `settingsJson`, validation reports, and bridge logs. Those fields should not leak into the default Overview, Widget Library, Running Widgets, or Desktop Layout pages.

## ManagerBridge Payloads

Normal Manager operations should be task-specific:

```ts
manager.addWidget({
  widgetType: string;
  sizePresetId?: string;
})

manager.switchSizePreset({
  instanceId: string;
  sizePresetId: string;
})

manager.updatePlacement({
  instanceId: string;
  placement: PlacementView;
})

manager.setWidgetEnabled({
  instanceId: string;
  enabled: boolean;
})

manager.setLayoutLocked({
  locked: boolean;
})

manager.resetDesktopPositions()
manager.restoreDefaultLayout()
manager.reloadLayout()
```

`manager.updateDesktopWidget` should not be the primary UI command once this model is implemented. If retained, it is a compatibility or Developer command only.

## Manager Data Flow

Widget Library flow:

```text
PackageCatalog + WidgetRegistry
  -> ManagerPresentation.packageTree
  -> React Widget Library tree
  -> user selects WidgetDefinitionSummary
  -> details panel renders definition information
  -> Add to desktop calls manager.addWidget
```

Running Widgets flow:

```text
ConfigStore layout items
  -> WidgetRuntime resolved instances
  -> PackageCatalog + WidgetDefinition metadata
  -> ManagerPresentation.runningWidgets
  -> React Running Widgets
  -> instance commands update ConfigStore through ManagerBridge
```

Desktop Layout flow:

```text
WindowManager edit state + ConfigStore auto-save state
  -> ManagerPresentation.desktopLayout
  -> React Desktop Layout
  -> lock/reset/restore commands through ManagerBridge
```

React may keep local UI state such as selected package node, selected widget definition, expanded tree nodes, and active filter text. Source-of-truth state remains in C# runtime modules and returns through `manager.getState`.

## Recommended Navigation

The Manager should use task-focused navigation:

```text
Overview
Running Widgets
Desktop Layout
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
- number of Running Widgets
- Web Widget count
- data health
- quick actions:
  - enter or exit edit mode
  - add widget
  - open config folder
  - reload layout

Do not show `core.clock`, `webview2`, `instanceId`, raw settings JSON, or DataHub internals on the default Overview page.

## Running Widgets Page

Purpose: manage concrete widgets already placed on the desktop. This page replaces the old Desktop Widgets management page in the product UI.

Default rows or cards should prioritize user-friendly labels:

```text
Clock
System Widgets / Time And Date
Anchor: Top Left + 80, 80
Size preset: Medium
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
- anchor and offset
- selected size preset
- quick actions

Advanced details:

- `instanceId`
- `widgetType`
- `renderer`
- raw bounds
- settings JSON

Instance configuration rules:

- Users cannot freely enter widget width and height.
- Each Widget Definition exposes one or more author-provided size presets.
- Instance configuration lets users switch the selected size preset.
- A size preset maps to actual runtime dimensions and may include widget-specific layout behavior.
- Position is shown as anchor plus offset. Raw bounds are developer-only.
- Changing size calls `manager.switchSizePreset`, not a generic bounds update.
- Changing placement calls `manager.updatePlacement`, or is produced by desktop dragging through WindowManager.

## Widget Library Page

Purpose: the primary way to inspect Widget Definitions and add widgets.

Users should browse and add widgets from the library, not choose raw `widgetType` and `renderer` values.

Recommended structure:

```text
Widget Library
  Package tree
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
  Widget definition details
    Preview
    Name and description
    Package and category
    Size presets
    Data and action permissions
    Settings schema
    Add to desktop
```

The Widget Library should use a package tree plus details layout. Expanding a package reveals optional categories or groups; expanding a category reveals Widget Definitions. Clicking a Widget Definition shows definition information. It must not open or replace a running instance configuration panel.

Widget details should include preview, name, description, available size presets, permission indicator, and Add button.

Widget details should render from `WidgetDefinitionSummary`. It should not require an `instanceId`, `settingsRef`, or runtime bounds.

Renderer choice should be hidden by default. For example, Weather can use WebView2 internally while the library simply presents it as Weather.

## Desktop Layout Page

Purpose: provide lightweight desktop-level layout operations without introducing complex layout scheme management.

Desktop Layout actions:

- lock or unlock desktop layout editing
- restore default layout
- reset positions
- optionally reload layout from disk for diagnostics

The default behavior is automatic saving after users place widgets. Do not introduce manual layout profile management, named layout schemes, or advanced multi-layout workflows at this stage.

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

Themes are package-owned assets. There should not be a separate global theme concept that skins unrelated packages.

```text
Package
  -> Themes
      -> tokens
      -> package widget style rules
      -> optional widget variants
```

This means:

- a theme belongs to exactly one package
- a package theme affects widgets from that package
- widget-specific appearances are variants inside the package theme, not independent global themes
- ThemeEngine may still resolve shared token names, but the product model stays package-owned

The Themes page should not flatten all themes into one undifferentiated list. It should group themes by owning package so users understand which widgets will change.

Examples:

- `WidgetDesk Core / macos-glass`
- `WidgetDesk Core / minimal-solid`
- `Weather Pack / glass-weather-compact`

Package themes can be shown inside both the Widget Packages page and the Themes page. The same theme should not be duplicated as separate concepts; it is one package-owned theme exposed through two navigation paths.

## Widget Configuration Panel

When a Desktop Widget is selected, its configuration should be grouped by user tasks:

```text
Basics
  Visible
  Locked
  Interaction behavior

Layout
  Size preset
  Anchor
  Offset X
  Offset Y

Content
  Widget-specific settings

Appearance
  Use package theme
  Widget variant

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
- Layout: edit lock, restore defaults, reset positions, optional grid snapping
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

**Separate library browsing, running instances, and desktop layout**:
The Widget Library shows package tree and Widget Definition details. Running Widgets manages Widget Instances. Desktop Layout only handles lightweight layout-level actions.

**Keep advanced information available**:
Do not delete runtime fields. Move them into Advanced or Developer areas.

**Manager is a product control center**:
It should help users answer: what do I have, what can I add, what is on my desktop, how do I configure it, how do I change appearance, and where do I inspect problems?

## Implementation Phases

### Phase 1: Information Architecture

Keep existing Manager functions, but reorganize them into pages or tabs:

```text
Overview
Running Widgets
Desktop Layout
Widget Library
Widget Packages
Themes
Developer
```

Move raw grid, JSON editor, and runtime status into Developer or Advanced sections.

### Phase 2: Widget Library Package Tree

Create a Widget Library page with package tree navigation and Widget Definition details. Add widgets from details instead of raw `widgetType` and renderer selectors.

### Phase 3: Running Widgets Product View

Replace the default developer table with a user-friendly Running Widgets list. Show selected size preset, anchor, offset, state, and instance actions. Keep advanced technical fields expandable.

### Phase 4: Desktop Layout Controls

Add lightweight layout actions: lock/unlock editing, restore defaults, reset positions, and automatic save confirmation. Do not build layout profile management.

### Phase 5: Widget Package Catalog

Expose package metadata from PluginHost or a package catalog so the Manager can show built-in and imported packages.

The package catalog must become real before Manager UI polish goes further. Hardcoded package names such as `System Widgets` are acceptable only as a temporary compatibility layer.

### Phase 6: Manager Visual Alignment

Move Manager visual rendering to the React Manager UI hosted in WebView2. Apply ThemeEngine-derived CSS variables to the React app so it feels like part of WidgetDesk.

### Phase 7: ManagerBridge

Replace direct WPF page handlers with explicit ManagerBridge commands:

```text
manager.getState
manager.switchPackageTheme
manager.reloadLayout
manager.openConfigFolder
manager.addWidget
manager.updateDesktopWidget
manager.switchSizePreset
manager.updatePlacement
manager.resetDesktopPositions
manager.restoreDefaultLayout
manager.removeDesktopWidget
```

The bridge should return structured results and errors so React can render loading, success, and failure states without inspecting runtime internals.

## Next Implementation Target

The next Manager slice should be a vertical tracer bullet:

```text
PackageCatalog
  -> WidgetDesk Core package metadata
  -> Widget Library package tree and definition details
  -> Themes grouped by package
  -> Running Widgets showing source package, selected size preset, anchor, and offset
  -> Desktop Layout lightweight actions
```

It should not implement package import, marketplace behavior, full theme editing, or a new plugin system. It should make the built-in package model real and remove Manager hardcoding around package names and groups.
