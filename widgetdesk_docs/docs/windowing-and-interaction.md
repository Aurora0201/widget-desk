# Windowing And Interaction

Windowing is the core difference between WidgetDesk and a normal desktop app or web shell.

## Core Decision

Every widget instance is a real WPF window.

```text
WidgetDesk.exe
  -> ClockWidgetWindow
  -> WeatherWidgetWindow
  -> PerformanceWidgetWindow
  -> CalendarWidgetWindow
  -> LauncherWidgetWindow
```

WidgetDesk does not use one huge transparent window to fake multiple widgets.

## WidgetWindow

WidgetWindow owns:

- transparent borderless window setup
- taskbar and Alt+Tab hiding strategy
- derived position and size
- edit overlay
- drag entry points
- click-through state
- lock state
- z-order strategy
- renderer host

WidgetWindow does not own:

- weather requests
- CPU sampling
- time updates
- WebView2 JavaScript business logic
- plugin discovery
- theme file parsing

## Edit Mode And Display Mode

Display mode is daily use:

- no edit border
- no resize handles
- no grid
- no drag or resize
- passive widgets click through
- interactive widgets receive pointer input
- windows avoid focus stealing

Edit mode is layout work:

- all widget windows become non-click-through
- borders, handles, grid, and selection state appear
- drag becomes available where supported
- size changes remain preset-based through instance configuration
- context menu exposes delete, copy, lock, settings, and refresh
- layout changes are saved through ConfigStore

## Interaction Mode

Each widget instance declares its display-mode interaction policy:

- `Passive`: the whole widget window is click-through in display mode.
- `Interactive`: the widget window can receive pointer input in display mode.

MVP uses window-level click-through only. Partial hit testing, especially with WebView2 content, is deferred.

## Drag And Size

MVP can use WPF `DragMove()` to prove the placement loop:

```text
edit mode
  -> mouse down
  -> drag
  -> mouse up
  -> anchor + offset update
  -> debounced layout save
```

The later implementation should replace this with a custom drag controller for anchor-aware placement, grid snapping, edge snapping, bounds constraints, multi-select movement, and live guides.

Widgets do not support freeform width and height entry. Widget authors provide named size presets through WidgetDefinition:

```text
SizePreset
  id
  displayName
  width
  height
  description
```

Size rules:

- every Widget Definition has at least one size preset
- users switch presets in instance configuration
- runtime dimensions come from the selected preset
- WindowManager applies preset dimensions to the WPF window
- raw width and height remain developer diagnostics, not normal user controls
- future responsive widgets may interpret presets internally, but the Manager still exposes presets rather than arbitrary dimensions

Placement uses anchor plus offset:

```text
Placement
  anchor: TopLeft | TopRight | BottomLeft | BottomRight | Center
  offsetX
  offsetY
```

Anchor + offset is the user layout persistence model so placements can adapt across resolution changes. Raw absolute bounds may still exist internally for WPF window movement and diagnostics.

## Placement Resolution

WindowManager resolves runtime bounds from placement and size preset:

```text
WidgetInstance.selectedSizePresetId
  -> WidgetDefinition.SizePresets
  -> width and height
WidgetInstance.Placement
  -> current monitor work area
  -> derived Rect
  -> WidgetWindow.Left / Top / Width / Height
```

Anchor behavior:

- `TopLeft`: `left = workArea.Left + offsetX`, `top = workArea.Top + offsetY`
- `TopRight`: `left = workArea.Right - width - offsetX`, `top = workArea.Top + offsetY`
- `BottomLeft`: `left = workArea.Left + offsetX`, `top = workArea.Bottom - height - offsetY`
- `BottomRight`: `left = workArea.Right - width - offsetX`, `top = workArea.Bottom - height - offsetY`
- `Center`: `left = workArea.CenterX - width / 2 + offsetX`, `top = workArea.CenterY - height / 2 + offsetY`

When a user drags a widget, WindowManager should derive the best placement from the final window rect and current work area. The simplest MVP rule can preserve the existing anchor and update offsets. A later rule can choose the nearest anchor after drag.

## Size Preset Change Flow

```text
Running Widgets instance config
  -> manager.switchSizePreset(instanceId, sizePresetId)
  -> ConfigStore validates preset against WidgetDefinition
  -> WidgetRuntime emits semantic size change
  -> WindowManager recalculates derived Rect
  -> WidgetWindow applies width and height
  -> ConfigStore debounced save
```

No normal user flow writes arbitrary width or height.

## Z-Order Strategy

MVP starts with normal transparent windows:

- borderless
- transparent background
- hidden from taskbar
- click-through in display mode when passive
- interactive in edit mode

First version should aim for desktop-friendly behavior:

- does not steal focus
- avoids Alt+Tab when feasible
- behaves visually like a desktop layer

True WorkerW or Progman desktop binding is an experiment, not an MVP dependency.

## Layout Persistence

Window movement, size preset changes, lock, and interaction changes update memory first.

```text
WindowManager or ManagerBridge updates runtime state
  -> ConfigStore marks layout dirty
  -> debounce
  -> atomic write to layout.json
```

Do not write `layout.json` on every mouse-move pixel.

## MVP Verification

The first windowing milestone is accepted when:

- five transparent WPF widget windows can run at once
- each window can be moved in edit mode
- display mode and edit mode can toggle globally
- passive widgets click through in display mode
- interactive widgets can receive clicks in display mode
- positions persist after restart
- idle CPU is close to zero
