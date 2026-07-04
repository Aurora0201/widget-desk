# Implementation Plan

The implementation plan is ordered around runtime proof, then useful widgets, then controlled extensibility. Each stage should end with a demoable result.

## Stage 0: Window Runtime Spike

Goal: prove that real transparent multi-window widgets are viable.

Build:

- WPF app shell
- 3 to 5 transparent borderless widget windows
- edit mode and display mode toggle
- drag in edit mode
- window-level click-through in display mode for passive widgets
- layout save and restore through `layout.json`
- tray entry for edit/display toggle and exit

Acceptance:

- several widget windows run at once
- windows are hidden from the taskbar where feasible
- dragging updates layout after a debounce
- restart restores positions
- passive widgets click through in display mode
- idle CPU is close to zero

## Stage 1: WidgetRuntime And WPF Renderer

Goal: replace ad hoc windows with the WidgetDefinition -> WidgetInstance -> WidgetWindow -> Renderer chain.

Build:

- WidgetDefinition model
- WidgetInstance model
- WidgetRuntime
- RendererRegistry
- WPF renderer interface
- Clock widget
- mock performance widget
- TimeProvider and basic DataHub subscription

Acceptance:

- `layout.json` can declare `clock-main`
- startup resolves `core.clock`
- WindowManager creates a widget window
- ClockRenderer subscribes to `time.now`
- the clock updates without each widget owning its own timer

## Stage 2: WebView2 Renderer And WebBridge

Goal: prove WebView2 as an optional renderer inside the same runtime.

Build:

- WebView2WidgetRenderer
- WebWidgetHost
- WebWidgetSession
- JSON message router
- `data.subscribe` mock
- `settings.get` mock
- `theme.get` mock
- local weather web widget placeholder

Acceptance:

- `layout.json` can declare `weather-main` with `renderer=webview2`
- the widget window loads local HTML
- JS sends ready
- runtime pushes mock weather data
- web content updates through WebBridge

## Stage 3: ThemeEngine

Goal: apply one token-based theme to WPF and WebView2 renderers.

Build:

- `theme.json` loading
- ResolvedTheme model
- WPF ResourceDictionary adapter
- Web CSS variables adapter
- `theme.changed` WebBridge event
- macOS glass light/dark
- minimal solid

Acceptance:

- editing a theme file updates WPF clock styles
- WebView2 weather receives CSS variables
- invalid theme changes keep the previous valid theme

## Stage 4: Built-In Widget Set

Goal: make the app useful as a daily desktop widget tool.

Build:

- Clock widget
- Performance widget
- Launcher widget
- Weather widget
- Calendar widget
- per-widget settings files
- basic settings surface or context menu entries

Acceptance:

- a user can run WidgetDesk as a daily desktop widget set
- all built-in widgets are registered through PluginHost
- WPF widgets and WebView2 widgets share theme and layout behavior

## Stage 5: Config And Hot Reload Hardening

Goal: make local configuration reliable enough for long-term use.

Build:

- `app.toml`
- `layout.json`
- `widgets/*.json`
- `plugins.json`
- schema validation
- semantic hot reload diffs
- debounced and atomic writes
- backup on risky writes
- error reporting that preserves last valid state

Acceptance:

- manual layout changes update affected windows
- manual widget settings changes update affected renderers
- runtime writes do not cause reload loops
- invalid config does not crash the app or delete user state

## Stage 6: Internal Plugin Model

Goal: remove hardcoded built-in capability registration.

Build:

- BuiltinWidgetsPlugin
- WidgetRegistry
- RendererRegistry
- DataProviderRegistry
- ActionRegistry
- ThemeRegistry

Acceptance:

- built-in widgets, providers, actions, renderers, and themes register through plugins
- WidgetRuntime depends on registries, not concrete widget types
- disabling a plugin prevents new instances and shows a controlled missing-widget state for existing layout entries

## Stage 7: Web Widget Packages

Goal: allow local Web Widget Packages using package manifests and WebView2 assets.

This is the Web side of the extension model. Native Widget Packages are tracked separately so WebView2 does not become the only extensibility path.

Build:

- `packages/*/package.json`
- `packages/*/widgets/*.json`
- `packages/*/web/**`
- manifest validation
- local asset loading
- initial JS SDK
- WebBridge permission checks
- web widget hot reload

Acceptance:

- a local package can add a web-rendered widget
- the widget can read allowed data through WebBridge
- denied capabilities return structured errors

## Stage 8: MVP Runtime Package

Goal: turn the developer-runnable runtime into a clean MVP artifact that can be launched and verified outside the source tree.

Status: initial implementation complete. The package is produced by `scripts/publish-mvp.ps1`, contains read-only `defaults/`, and writes user state to `%AppData%/WidgetDesk` unless `--user-data-dir` is provided.

Build:

- `dotnet publish` output under `artifacts/widgetdesk-mvp/`
- user-writable config root outside the publish directory, preferably `%AppData%/WidgetDesk`
- first-run config seeding from bundled defaults
- reset-to-defaults path for corrupted or unwanted local config
- `README` or runbook for MVP operation
- packaged-app smoke command or manual checklist that runs against the publish output

Acceptance:

- a clean publish can be launched without reading config from `src/WidgetDesk.App`
- user layout and widget settings survive app restart
- deleting the user config root recreates default config on next launch
- manager add, remove, enable, layout, and settings flows work in the published app
- invalid `layout.json` does not crash the packaged app and preserves the last valid running state
- the MVP docs clearly state current mock data and non-goals

## Stage 9: MVP Validation And Polish

Goal: validate the published package as a daily-use MVP before expanding product scope.

Build:

- manual packaged-app checklist for tray, manager, edit/display, drag persistence, reset, and exit
- crash-log and validation-report review after package smoke tests
- visual pass for default widget placement and manager usability
- known-limits list for mock weather/performance, no installer, no WorkerW, no auto-start UI

Acceptance:

- the published package can be used for a full day without writing into the publish directory
- reset and first-run seeding are understandable from docs
- the manager can safely add, remove, disable, edit layout, and edit settings
- package smoke and manual checklist results are recorded before any new feature work

## Stage 10: Manager Product Information Architecture

Goal: upgrade Manager from a runtime debug panel into a product-facing control center while preserving developer diagnostics.

Status: initial implementation complete. Manager now has a tab shell, user-facing Desktop Widgets and Widget Library pages, Theme controls, and a Developer diagnostics page that preserves raw runtime fields.

Build:

- Manager page or tab shell
- Overview page with user-facing runtime status and common actions
- Desktop Widgets page that presents `WidgetInstance` records as user-facing Desktop Widgets
- Widget Library page grouped by Widget Package and Widget Group
- Themes page backed by ThemeEngine
- Developer page containing the current raw runtime grid, settings JSON, and diagnostics

Acceptance:

- [x] the default Manager view does not expose `widgetType`, `renderer`, `instanceId`, or raw settings JSON
- [x] users can add built-in widgets from the Widget Library without choosing renderer manually
- [x] users can manage existing Desktop Widgets with user-facing names and actions
- [x] current diagnostic capability remains available under Developer or Advanced sections
- [x] the implementation does not add marketplace, package import, or full theme editor behavior

## Stage 11: Package Catalog And Package Themes

Goal: make Widget Packages a real model instead of a hardcoded Manager display label.

Build:

- PackageCatalog model and built-in `WidgetDesk Core` package metadata
- package-owned widget groups for Clock, Calendar, Performance, Weather, and Launcher
- package-owned theme metadata
- Manager Widget Library grouped by package and group from PackageCatalog
- Manager Themes page grouped by package

Acceptance:

- Manager no longer hardcodes `System Widgets` as the package source
- each built-in widget resolves to a source package and group
- each built-in theme belongs to `WidgetDesk Core`
- Manager does not present themes as global cross-package skins
- package themes can provide widget variants for widgets in the same package
- package import, marketplace behavior, and full theme editing remain out of scope

Current implementation status:

- Implemented in commit `54733e2`.
- `src/WidgetDesk.App/defaults/packages/widgetdesk-core/` is the built-in package source of truth.
- `PackageCatalog` loads `package.json`, `widgets/*.json`, and `themes/*.json`.
- `PluginHost` registers built-in widgets from package manifests when `widgetdesk-core` is present, with C# fallback kept only as compatibility.
- Manager state now builds package tree, widget library, desktop widgets, running widgets, and theme packages from `PackageCatalog` plus runtime definitions.
- Package default theme is stored per package in `AppSettings.PackageDefaultThemes` and serialized under `[package_defaults]` in `app.toml`.

## Stage 12: React Manager UI

Goal: move Manager page rendering from WPF controls to a React UI hosted in WebView2 while preserving the WPF native shell and C# runtime ownership.

Build:

- `src/WidgetDesk.ManagerUi` React + Vite + TypeScript project
- Tailwind CSS v4 wired through `@tailwindcss/vite`
- `lucide-react` icons for Manager navigation, actions, states, and controls
- local bundled React build loaded by `ManagerWindow` through WebView2
- `ManagerBridge` message protocol for state snapshots and commands
- React Overview page showing installed packages and package-owned themes
- React pages for Widget Packages, Running Widgets, Desktop Layout, Widget Library, Themes, Settings, and Developer can migrate incrementally

Acceptance:

- ManagerWindow remains a WPF native window and does not become an Electron-style app shell
- React UI renders Manager product pages instead of WPF control trees
- Manager UI styles use Tailwind utility classes with minimal global CSS
- Manager UI uses lucide icons instead of text-only tool buttons where an icon exists
- React calls C# through ManagerBridge only
- package/theme state comes from PackageCatalog and ThemeEngine-facing Manager presentation models
- existing smoke commands and tests still pass
- Web Widget WebBridge remains separate from ManagerBridge

Build commands:

```powershell
cd src\WidgetDesk.ManagerUi
npm install
npm run build
cd ..\..
dotnet build WidgetDesk.slnx
dotnet test tests\WidgetDesk.Tests\WidgetDesk.Tests.csproj
```

## Stage 13: Size Presets, Package Tree, And Lightweight Layout

Goal: align Manager and runtime models with package-tree browsing, author-defined size presets, anchor + offset placement, and lightweight desktop layout actions.

Status: implementation and UI audit complete. `layout.json` persists `selectedSizePresetId` and `placement`, legacy bounds-only layouts are normalized on load, ManagerBridge writes size preset and placement through task-specific commands, and runtime bounds are derived from the selected size preset plus placement for compatibility with the current WPF window pipeline. Normal Manager pages show placement as anchor + offset and use size preset selection instead of arbitrary width and height input. Manager UI light/dark mode is a separate concern from desktop widget package themes — the Manager uses a fixed light theme and has no theme toggle that could affect widget instances. Raw bounds are visible only in the Developer diagnostics page.

Build:

- WidgetDefinition size preset metadata
- WidgetInstance selected size preset
- Anchor + offset placement model for layout persistence
- ConfigStore layout shape with `selectedSizePresetId` and `placement`
- Manager presentation state with `packageTree`, `runningWidgets`, and `desktopLayout`
- migration from existing absolute bounds to anchor + offset plus selected preset
- Widget Library React page using package tree + Widget Definition details
- Running Widgets React page for active instance management
- Desktop Layout React page for restore default, reset positions, auto-save visibility, and reload diagnostics
- ManagerBridge methods for adding widgets, selecting size preset, updating placement, instance lock actions, and layout actions

Acceptance:

- users cannot enter arbitrary widget width and height in normal Manager UI
- each widget exposes author-defined size presets
- running widget instances can switch size preset
- `layout.json` persists `selectedSizePresetId` and `placement`
- layout saves automatically after user placement
- layout persistence stores anchor + offset
- Widget Library click shows definition details, not running instance config
- Running Widgets manages concrete instances
- Desktop Layout contains only lightweight layout-level actions
- Developer diagnostics may show raw bounds, but normal Manager pages do not depend on them

## Stage 14: Native And Web Package Implementation Model

Goal: align runtime extensibility around the two supported implementation paths: Native Widget Packages and Web Widget Packages. Do not introduce a Rainmeter-style universal drawing DSL.

Build:

- `renderer` field supports `native` and `webview2`.
- `implementationRef` links a widget definition to either a native implementation or a local web entry.
- built-in widgets use package manifests plus built-in native implementation references.
- Web widgets use local `web/**` assets through WebBridge.
- Native public packages are planned as compiled `native/*.dll` assemblies built against a WidgetDesk SDK, not C# source compiled at runtime.

Acceptance:

- package manifests are product metadata and implementation wiring, not full UI drawing instructions.
- Manager can show implementation type as an advanced detail.
- existing built-in widgets continue running through trusted native renderers.
- Web widgets continue using WebBridge for data and actions.
- docs clearly state that public third-party native loading is trusted-code work and remains separate from marketplace/sandbox concerns.

Current implementation status:

- Implemented for the built-in package in commit `54733e2`.
- Widget manifests include `renderer` and `implementationRef`.
- Native built-ins use package metadata plus trusted built-in C# renderers.
- `core.weather` uses `renderer: "webview2"` and `implementationRef: "web/weather-card/index.html"`.
- `ConfigStore.ResolveWebWidgetEntry` resolves package-local `web/**` entries from the package catalog; legacy `widgets/*/widget.json` discovery has been removed from the default runtime path.
- Manager Developer page shows the readable implementation type plus `renderer` and `implementationRef` for each running widget, keeping implementation details out of normal user flows.

## Stage 16: Harden ActionService Runtime Contract

Goal: make ActionService a testable action registry instead of a silent best-effort dispatcher. Unknown actions must fail clearly, registered actions must be queryable, and Register must validate inputs.

Build:

- `ActionService.RegisteredActions` exposes a queryable read-only collection of registered action ids.
- `ActionService.IsRegistered(string id)` answers whether an action is registered.
- `Register` validates that id is non-empty and handler is non-null, throwing clear exceptions.
- `ExecuteAsync` throws `InvalidOperationException` for unknown action ids instead of silently returning success.
- WebBridge `action.execute` preserves its existing permission check (`action.<action-id>`); unknown and unauthorized actions flow into the existing structured bridge error path.
- Existing launcher button behavior (`launcher.open`) remains unchanged through PluginHost action registrars.
- Focused tests cover registered action execution, unknown action failure, queryable actions, PluginHost MVP action registration, Register validation, parameter passing, and permission-aware action flow.

Acceptance:

- [x] ActionService no longer silently ignores unknown actions.
- [x] Built-in actions registered: `launcher.open`, `system.openUrl`, `widget.refresh`, `widget.close`, `theme.switch`, `layout.save`.
- [x] Existing runtime tests still pass.
- [x] No public plugin SDK or native package loading is introduced.

## Stage 17: Resolve Native Built-Ins By Implementation Reference

Goal: move built-in native widget routing from a `widgetType` switch toward the same `implementationRef` resolution model that external native packages will use.

Build:

- native implementation registry keyed by `implementationRef`
- built-in renderer registrations for ids such as `builtin:WidgetDesk.ClockRenderer`
- native renderer creation through package manifest `implementationRef`
- controlled missing-implementation diagnostics when a native implementation id is unknown
- compatibility fallback only as an explicit recovery path

Current implementation status:

- Implemented as the built-in native `implementationRef` routing layer.
- `PluginHost.NativeImplementationRegistry` maps `builtin:*` implementationRefs to renderer factories.
- `RendererRegistry["wpf"]` and `RendererRegistry["native"]` both resolve through `ResolveNativeRenderer`, which uses the definition's `ImplementationRef` as the primary path, with the legacy `widgetType` switch as a named compatibility fallback.
- Unknown `implementationRef` values produce `MissingWidgetRenderer` instead of a crash.
- WebView2 widgets continue using `RendererRegistry["webview2"]` unchanged.
- Five focused tests cover manifest implementationRef values, registry registration, renderer resolution, unknown implementationRef behavior, and WebView2 registration.

Acceptance:

- built-in native widgets still run
- an unknown built-in native `implementationRef` produces a missing-widget state, not a crash
- WebView2 widgets still resolve package-local `web/**` entries
- tests cover native implementationRef resolution and missing implementation behavior

## Stage 18: Define The WidgetDesk Native SDK Contract

Goal: create a narrow, versioned contract that trusted native DLL packages can compile against.

Current implementation status:

- Implemented as a separate SDK contract project.
- `src/WidgetDesk.Sdk/WidgetDesk.Sdk.csproj` targets `net10.0` with no WPF dependency and no reference to `WidgetDesk.App`.
- Contracts defined: `INativeWidgetPackage` (entrypoint), `INativePackageRegistrationContext` (capability registration), `IWidgetRendererFactory` (renderer factory), `IWidgetRenderer` (renderer lifecycle), `IWidgetContext` (minimal widget info).
- Diagnostics: `PackageLoadDiagnostic` record with `PackageLoadOutcome` enum (Success, MissingEntrypoint, SdkVersionMismatch, LoadException, DuplicateRegistration), `SdkVersionMismatchDiagnostic` record with `SdkVersionMismatchKind` (PackageTooNew, PackageTooOld, UnknownPackageVersion).
- Version metadata: `WidgetDeskSdkInfo` with `Version` (1.0.0), `MinimumSupportedVersion`, and `SdkName`.
- XML comments throughout the SDK state that native packages are trusted code and must use the SDK registration context instead of app internals or raw package filesystem access.
- `SdkContractTests` proves a sample native package (`SampleNativePackage`) implements `INativeWidgetPackage`, registers renderer, data provider, and action capabilities through `FakeRegistrationContext`, and that the SDK project does not reference app internals.

Build:

- `WidgetDesk.Sdk` or equivalent SDK contract assembly
- package entrypoint contract
- package registration context
- renderer factory contract
- diagnostics and SDK version metadata
- documentation for what native package DLLs may and may not access

Acceptance:

- an in-repo sample or test package can compile against the SDK contract
- app internals are not required to register a renderer
- SDK version mismatch has a clear diagnostic shape
- docs state native packages are trusted code, not a sandbox

## Stage 19: Load Trusted Native Package DLLs

Goal: load package-local `native/*.dll` assemblies and let trusted packages register runtime capabilities.

Current implementation status:

- Implemented as a first-pass trusted native loader for protected packages only.
- `src/WidgetDesk.App/NativePackageLoader.cs` scans `native/*.dll` under each protected package in the package catalog.
- Uses a collectible `AssemblyLoadContext` per DLL and `AssemblyDependencyResolver` for package dependency resolution.
- Discovers types implementing `WidgetDesk.Sdk.INativeWidgetPackage` from loaded assemblies.
- Validates: `PackageId` matches package manifest, `SdkVersion` is within `[MinimumSupportedVersion, Version]`.
- `SdkRegistrationContext` bridges `INativePackageRegistrationContext` into PluginHost registries:
  - `RegisterRenderer` to `PluginHost.NativeImplementationRegistry` via `SdkWidgetRendererAdapter`
  - `RegisterAction` to `PluginHost.ActionRegistrars` via adapter
  - `RegisterDataProvider` to `PluginHost.DataProviders` via `SdkRegisteredDataProvider`
- Records `PackageLoadDiagnostic` for Success, missing DLL, MissingEntrypoint, SdkVersionMismatch, LoadException, and DuplicateRegistration.
- `PluginHost` and `AppHost` expose native package diagnostics.
- Manager Developer diagnostics now include a native package diagnostics table.
- `AppHost.StartAsync` wires the loader after `RegisterBuiltIns`, before `_runtime.StartAsync`.
- Loader does not throw from the normal startup path; errors are captured as diagnostics.
- Tests cover protected package gating, missing native directory, missing entrypoint, duplicate renderer registration, action bridge, data provider bridge into `DataHub`, SDK context bridge, startup non-throw behavior, and a real temporary native DLL registering a renderer.
- `SdkWidgetRendererAdapter` wraps `Sdk.IWidgetRenderer` into the app's `IWidgetRenderer` with a placeholder WPF `Border` + `TextBlock` view.
- `SdkWidgetContext` adapts `WidgetRuntimeContext` to `Sdk.IWidgetContext`.
- `SdkRegisteredDataProvider` exposes SDK-declared data keys through `DataHub`; because SDK v1 only declares provider metadata and has no read callback yet, reads return a provider-scoped `NativeProviderReadNotImplemented` error instead of `ProviderUnavailable`.

Not yet implemented (remaining Stage 19 gaps):
- A real protected package with a `native/*.dll` entrypoint in the built-in distribution.

Build:

- `NativePackageLoader`
- `AssemblyLoadContext` based package assembly loading
- declared native entrypoint discovery
- renderer/provider/action registration through SDK context
- diagnostics for missing DLL, missing entrypoint, version mismatch, load exception, and duplicate registration

Acceptance:

- [x] a local package with `native/*.dll` can register a renderer
- [x] failed native loading does not crash startup
- [x] Developer diagnostics show native package load results
- [x] untrusted or unknown native packages are disabled or restricted until trust policy exists
- [x] native data provider bridge is implemented beyond diagnostics

## Stage 20: Package Trust, Compatibility, And Publish Behavior

Goal: make native package loading operationally safe enough for controlled use.

Current implementation status:

- Package manifests include native trust and compatibility fields: `nativeTrust`, `sdkVersion`, and `minimumWidgetDeskVersion`.
- Native loading requires both `protected: true` and `nativeTrust: "trusted"`.
- `NativePackageLoader` skips packages without native trust and skips non-protected packages even if they declare native trust.
- Loader validates manifest `sdkVersion` against `WidgetDeskSdkInfo` and `minimumWidgetDeskVersion` against `WidgetDeskRuntimeInfo.Version`.
- `widgetdesk-core/package.json` declares the current trusted built-in compatibility fields.
- First-run seeding copies package directories recursively; tests prove package `native/**` files are preserved when bundled defaults contain them.
- `scripts/publish-mvp.ps1` publishes app defaults through the app project, so package `native/**` files under defaults are preserved in the MVP package.
- `native-package-runbook.md` documents install, disable, rollback, trust, compatibility, crash risk, and diagnostics.

Build:

- explicit trust policy for native packages
- compatibility fields such as SDK version and minimum WidgetDesk version
- publish and first-run seeding support for package `native/**` files
- native package install, disable, rollback, and diagnostics runbook

Acceptance:

- [x] packages without native trust are not loaded by default
- [x] protected built-in packages can load trusted built-in native implementations
- [x] published MVP package preserves native package files
- [x] docs explain trust, compatibility, crash risk, and rollback

## Later

- Provider and Action extension points
- package signing and compatibility policy
- WorkerW / Progman desktop-layer experiment
- advanced partial click-through
- multi-monitor behavior based on anchor + offset placement
- advanced named layout profiles only if the product need becomes real later
- theme editor
