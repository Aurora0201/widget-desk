# Product Boundaries

WidgetDesk is a Windows desktop widget runtime, not a traditional desktop app, not a WebView shell, and not a first-version plugin marketplace.

## Positioning

WidgetDesk should feel like a native Windows answer to macOS/iOS-style widgets while keeping the free placement and customization spirit of Rainmeter.

WidgetDesk borrows Rainmeter's package-oriented customization spirit, not its exact implementation model. The MVP does not build a universal Measure/Meter-style drawing DSL. Extensible widgets should be implemented as either Native Widget Packages or Web Widget Packages.

The core product promise is:

```text
Windows native multi-window Widget Runtime
  -> each widget is a real WPF Window
  -> windows can be placed, locked, snapped, hidden from task surfaces, and made click-through
  -> content can be rendered by WPF or WebView2
  -> data, theme, config, plugins, and actions flow through shared runtime modules
```

## First Users

The first users are the developer and personal Windows users who want desktop beautification and lightweight productivity widgets.

The first version optimizes for:

- stable daily use on one machine
- a polished built-in widget set
- a Manager that presents user concepts before runtime internals
- package-based organization for built-in widgets and themes
- local configuration and hot reload
- a runtime shape that can grow later

It does not optimize for enterprise collaboration, cloud sync, accounts, marketplaces, or multi-device management.

## MVP Must Include

- multiple real transparent WPF widget windows
- edit mode and display mode
- drag, lock, click-through, and layout persistence
- WPF renderer for clock and performance-monitor style widgets
- WebView2 renderer for at least one local web widget
- package manifests that describe native and web widget entry points
- DataHub subscription path with time, mock performance, and mock weather data
- ThemeEngine path that reaches WPF resources and Web CSS variables
- ConfigStore path for `app.toml`, `layout.json`, and `widgets/*.json`
- tray entry and application lifecycle
- Manager flows for browsing widgets, managing Running Widgets, changing themes, using lightweight Desktop Layout actions, and inspecting advanced diagnostics
- package and theme metadata that can explain where a widget or theme comes from

## First Version Non-Goals

- plugin marketplace
- third-party .NET plugin sandbox
- Rainmeter-style universal drawing DSL
- runtime compilation of package C# source files
- full multi-monitor layout system
- named layout profile management
- arbitrary per-instance width and height editing
- hard dependency on WorkerW or Progman desktop binding
- Google Calendar, Outlook, or other complex account integrations
- full theme editor
- cloud sync
- mobile companion app
- local web widgets making arbitrary direct system calls

## Product Principles

**Desktop first**:
Widgets in display mode should look like part of the desktop. They should avoid taskbar noise, avoid focus stealing, and support click-through when passive.

**Edit explicitly**:
Layout controls belong in edit mode. Display mode should stay visually clean.

**Native window behavior first**:
WPF and Win32 interop own window behavior. WebView2 is a renderer, not the application runtime.

**Close the runtime loop before expanding the ecosystem**:
The first milestone proves a stable multi-window runtime. Plugin SDKs, marketplaces, and advanced sandboxing come later.

**Native and Web packages are the extension paths**:
Native packages provide compiled .NET implementations for high-performance and system-integrated widgets. Web packages provide local WebView2 assets for rich visual interfaces. Package manifests describe metadata, permissions, themes, size presets, and implementation entry points; they are not expected to describe every pixel of the widget UI.

**Productize the Manager before adding ecosystem scope**:
The Manager should first become a clear control center for built-in packages, the Widget Library, Running Widgets, lightweight Desktop Layout actions, themes, settings, and developer diagnostics. Package import, marketplace behavior, and public plugin management come later.

**Themes belong to packages**:
Every theme is owned by one Widget Package and applies to widgets from that package. The Manager may show themes from all installed packages in one place, but it should not model or present themes as global cross-package skins.
