# WidgetDesk Context

WidgetDesk is a desktop-widget runtime context. Its language centers on desktop widget instances, native windows, renderers, shared data, themes, configuration, plugins, and actions.

## Product Shape

**WidgetDesk**:
The product and runtime that manages desktop widget instances on Windows.
_Avoid_: desktop app, web app shell, dashboard

**Widget Runtime**:
The long-running system that creates, displays, updates, and disposes widget instances.
_Avoid_: page runtime, app shell

**Widget**:
A user-facing desktop unit such as a clock, calendar, weather card, performance monitor, or launcher.
_Avoid_: card, page, panel

**Widget Definition**:
The reusable type definition for a widget, including its default renderer, author-provided size presets, default package theme, required data, permissions, and settings shape.
_Avoid_: template, component class

**Size Preset**:
An author-provided named size for a Widget, such as Compact, Regular, or Wide. Users choose presets instead of entering arbitrary width and height.
_Avoid_: free resize, custom width and height

**Widget Instance**:
A concrete widget placed on the desktop, with its own position, selected size preset, anchor and offset placement, renderer choice, theme overrides, lock state, interaction mode, and settings reference.
_Avoid_: widget config, card instance

**Built-in Widget**:
A widget shipped with WidgetDesk and registered through the same plugin model as future extensions.
_Avoid_: hardcoded widget, native widget

**Manager**:
The product-facing control center for browsing widgets, managing Desktop Widgets, switching themes, editing settings, and inspecting diagnostics.
_Avoid_: runtime debug panel, admin console

**Manager UI Shell**:
The WebView2-hosted React interface used to render the Manager's product UI. WPF owns the native window shell; React owns Manager page layout and interaction surfaces.
_Avoid_: WPF control page, Electron runtime

**Manager Bridge**:
The controlled message channel between the React Manager UI and C# runtime services such as AppHost, ConfigStore, WidgetRuntime, PackageCatalog, and ThemeEngine.
_Avoid_: direct runtime access, unrestricted JavaScript API

**Widget Package**:
A distribution unit that can contain widget definitions, Web Widget assets, themes, data providers, actions, icons, previews, layouts, and documentation.
_Avoid_: widget instance, plugin registry

**Package Catalog**:
The product-facing registry of installed Widget Packages and their widgets, groups, themes, assets, data providers, and actions.
_Avoid_: widget registry, theme registry

**Package Theme**:
A theme distributed by and applied within a Widget Package. Themes do not exist as global cross-package skins.
_Avoid_: global theme, cross-package theme

**Package Default Theme**:
The theme a Widget Package uses for newly created Widget Instances when the user does not choose a different package theme before adding.
_Avoid_: global current theme, app theme

**Instance Theme**:
The Package Theme selected for one Widget Instance. It must come from the same Widget Package as the instance's Widget Definition.
_Avoid_: global theme override, cross-package skin

**Manager UI Theme**:
The light or dark appearance of the Manager UI Shell. It is separate from desktop Widget Package Themes and does not change widget instances.
_Avoid_: desktop widget theme, package theme

**Widget Group**:
A user-facing category inside a Widget Package, such as Time And Date, System Status, Information Services, or Quick Actions.
_Avoid_: namespace, runtime type group

**Widget Library**:
The Manager area where users browse available Widgets through a Widget Package tree and inspect Widget Definition details before adding them to the desktop.
_Avoid_: widget type picker, renderer picker

**Widget Package Tree**:
The Widget Library navigation structure: package -> optional category/group -> widget definition.
_Avoid_: flat widget grid, running instance list

**Widget Definition Details**:
The Widget Library details panel for a selected Widget Definition, showing author metadata, previews, size presets, permissions, settings schema, and add action.
_Avoid_: instance configuration panel

**Desktop Widget**:
The user-facing name for a Widget Instance already placed on the desktop.
_Avoid_: config row, layout item

**Running Widgets**:
The Manager area for managing active Widget Instances and their instance-level configuration.
_Avoid_: widget library, package tree

**Desktop Layout**:
The lightweight Manager area for layout-level actions such as lock, restore defaults, and reset positions.
_Avoid_: layout profile manager, complex layout schemes

**Anchor Offset Placement**:
A placement model that stores a Widget Instance position as an anchor plus offset so desktop widgets adapt to different resolutions.
_Avoid_: absolute-only bounds, freeform layout profile

## Windowing

**Widget Window**:
The real WPF window that hosts one widget instance and owns its desktop behavior.
_Avoid_: popup, overlay, view

**Window Manager**:
The module that creates, finds, moves, resizes, locks, hides, and destroys widget windows.
_Avoid_: window service, shell controller

**Edit Mode**:
The global mode where widget windows expose borders, handles, grids, context menus, and layout controls.
_Avoid_: design mode, admin mode

**Display Mode**:
The global mode where widget windows behave like part of the desktop and hide editing controls.
_Avoid_: normal mode, runtime mode

**Interaction Mode**:
The per-widget policy for whether a widget receives pointer input in display mode.
_Avoid_: click mode, active state

**Passive Widget**:
A widget that is click-through in display mode.
_Avoid_: read-only widget

**Interactive Widget**:
A widget that can receive pointer input in display mode.
_Avoid_: clickable widget

## Rendering

**Renderer**:
The module that creates and updates the visual content inside a widget window.
_Avoid_: view, component, frontend

**WPF Renderer**:
A renderer that uses WPF controls and is preferred for stable, lightweight, or high-frequency widgets.
_Avoid_: native component

**WebView2 Renderer**:
A renderer that hosts local web content through WebView2 and is preferred for visually rich or web-based widgets.
_Avoid_: browser shell, Electron mode

**Web Widget**:
A widget package rendered by WebView2 and allowed to use runtime capabilities only through WebBridge.
_Avoid_: website, web app

**WebBridge**:
The controlled message channel between WebView2 widget JavaScript and WidgetDesk runtime capabilities.
_Avoid_: raw webview API, JS interop

## Data And Actions

**DataHub**:
The shared read-data runtime that validates subscriptions, starts providers, caches snapshots, merges duplicate subscriptions, and pushes updates.
_Avoid_: data bus, store, API client

**Data Provider**:
An adapter that produces one or more named data keys for DataHub.
_Avoid_: fetcher, collector, measure

**Data Key**:
The stable namespace identifier for a readable data stream, such as `time.now` or `weather.current`.
_Avoid_: endpoint, topic

**Data Snapshot**:
The value envelope delivered by DataHub, including value, freshness, timestamp, source, and error state.
_Avoid_: payload, response

**Action Service**:
The runtime for side-effecting operations such as opening a launcher item, closing a widget, switching a theme, or opening a URL.
_Avoid_: command bus, write data hub

**Action**:
A named side-effecting capability executed through ActionService.
_Avoid_: bang, command

## Configuration And Extension

**Config Store**:
The module that loads, validates, migrates, watches, and writes application configuration.
_Avoid_: settings service

**Layout**:
The persisted list of widget instances and their desktop placement and window behavior.
_Avoid_: dashboard, scene

**Theme Engine**:
The module that resolves design tokens and emits both WPF resources and Web CSS variables.
_Avoid_: color manager, skin engine

**Design Token**:
A named visual value used by themes and renderers, such as `color.background.card` or `radius.card`.
_Avoid_: style variable

**Plugin Host**:
The module that discovers plugins and registers widget definitions, renderers, data providers, actions, and themes.
_Avoid_: extension manager, module loader

**Web Widget Package**:
A local package containing a manifest and built web assets for a WebView2-rendered widget.
_Avoid_: website bundle
