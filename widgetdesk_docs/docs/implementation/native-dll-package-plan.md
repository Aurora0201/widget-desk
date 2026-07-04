# Native DLL Package Plan

This plan moves WidgetDesk from the current built-in trusted C# implementation model toward trusted Native Widget Packages loaded from `native/*.dll`.

The goal is not to build a sandbox. Native DLL packages are trusted code. The first implementation must make the boundary explicit, diagnosable, and versioned before public third-party loading is treated as a product feature.

## Current State

WidgetDesk already has package-owned widget metadata:

- `PackageCatalog` loads `packages/*/package.json`, `widgets/*.json`, and `themes/*.json`.
- `widgetdesk-core` is the protected built-in package.
- built-in widget manifests declare `renderer` and `implementationRef`.
- Web widgets resolve package-local `web/**` assets through `implementationRef`.

The implementation side:

- `PluginHost.RegisterBuiltIns` registers trusted C# renderers, data providers, and actions.
- native built-in widgets use `implementationRef` as metadata, and renderer creation resolves through `NativeImplementationRegistry` via `implementationRef` (Stage 17).
- `FallbackDefinitions` provide compatibility widget definitions if the built-in package is missing.
- `WidgetDesk.Sdk` defines the native package entrypoint, registration context, renderer factory, renderer lifecycle, widget context, SDK version metadata, and native package load diagnostic shapes (Stage 18).
- `NativePackageLoader` loads `native/*.dll` from protected trusted packages using `AssemblyLoadContext`, discovers `INativeWidgetPackage` entrypoints, validates version compatibility, and registers renderer/action/data-provider capabilities through `SdkRegistrationContext` (Stages 19-20).
- Package load outcomes are captured as `PackageLoadDiagnostic` and exposed via `PluginHost.NativePackageDiagnostics`.
- Native loading requires both `protected: true` and `nativeTrust: "trusted"`; non-protected packages are skipped even if they declare native trust.

## Target Shape

A Native Widget Package is a local package folder with compiled assemblies:

```text
packages/
  system-monitor-pro/
    package.json
    widgets/
      cpu.json
    themes/
      default.json
    native/
      SystemMonitorPro.WidgetDesk.dll
      SystemMonitorPro.WidgetDesk.deps.json
      runtimes/
```

Widget manifests remain metadata and wiring:

```json
{
  "widgetType": "system-monitor-pro.cpu",
  "packageId": "system-monitor-pro",
  "renderer": "native",
  "implementationRef": "native:SystemMonitorPro.CpuWidgetModule",
  "defaultSizePresetId": "medium",
  "sizePresets": [
    { "id": "medium", "displayName": "Medium", "width": 320, "height": 180 }
  ],
  "requiredDataKeys": ["system.performance"],
  "permissions": ["data.system.cpu.read"]
}
```

The package DLL implements WidgetDesk SDK contracts and registers capabilities:

```text
WidgetDesk.Sdk
  -> INativeWidgetPackage
  -> INativeWidgetPackageContext
  -> IWidgetRendererFactory or native renderer registration
  -> data provider registration
  -> action registration
```

Runtime flow:

```text
PackageCatalog
  -> package manifest and widget manifests
  -> NativePackageLoader loads native/*.dll for trusted packages
  -> package entrypoint registers renderers/providers/actions
  -> RendererRegistry resolves implementationRef
  -> WidgetRuntime creates renderer
```

## Main Code Areas To Change

`src/WidgetDesk.Core`

- introduce a stable SDK-facing project or namespace boundary
- move shared contracts that native packages need out of app-only code where practical
- keep contracts narrow: no direct access to `ConfigStore`, `ManagerBridge`, WPF windows, or filesystem internals

`src/WidgetDesk.App/RuntimeModels.cs`

- separate app-internal runtime models from SDK-facing contracts where needed
- avoid leaking mutable internal models to package DLLs

`src/WidgetDesk.App/PluginHost.cs`

- split current `RegisterBuiltIns` into explicit built-in package registration and external native package loading
- replace renderer `widgetType` switch with registration keyed by `implementationRef` or a native implementation id
- keep built-in trusted renderers as built-in native registrations
- retain compatibility fallback only as an explicit recovery path with diagnostics

`src/WidgetDesk.App/PackageCatalog.cs`

- validate native package layout when `renderer: "native"` uses a package-local native implementation
- validate `implementationRef` forms:
  - `builtin:WidgetDesk.ClockRenderer`
  - `native:Namespace.TypeName`
  - `web/path/to/index.html`
- record package load eligibility and validation errors

`src/WidgetDesk.App/WidgetRuntime.cs`

- resolve native renderer factories through registered implementation references
- surface missing native implementation as a controlled missing-widget state

`src/WidgetDesk.App/ManagerWindow.cs` and Manager UI state

- expose package diagnostics in Developer views
- keep implementation type out of normal user flows
- show trusted/native load failures without crashing Manager

`tests/WidgetDesk.Tests`

- add tests for SDK contract loading, manifest validation, implementationRef resolution, missing DLL diagnostics, and built-in compatibility

`scripts/publish-mvp.ps1`

- ensure package `native/**` files are copied into the published defaults/user package copy when present
- keep generated output outside source control

## Staged Execution

### Stage 17: Resolve Native Built-Ins By Implementation Reference

Purpose: remove the current `widgetType` renderer switch as the main native routing mechanism.

Build:

- add a native implementation registry keyed by `implementationRef`
- register built-in renderers using ids such as `builtin:WidgetDesk.ClockRenderer`
- make package manifest `implementationRef` drive native renderer selection
- keep `widgetType` fallback only for controlled compatibility diagnostics

Acceptance:

- built-in native widgets still run
- changing a built-in widget manifest to an unknown `implementationRef` produces a missing implementation state, not a crash
- WebView2 widgets still resolve through package-local `web/**`
- tests cover native implementationRef resolution and missing implementation behavior

### Stage 18: Define The WidgetDesk Native SDK Contract

Purpose: create the stable minimum contract a native DLL can compile against.

Status: complete. `src/WidgetDesk.Sdk` is a separate `net10.0` SDK contract project with no WPF or `WidgetDesk.App` reference. `SdkContractTests` compile a sample package against the SDK and verify the SDK stays independent from app internals.

Build:

- add `WidgetDesk.Sdk` or a clearly named SDK contract assembly
- define package entrypoint contract, registration context, renderer factory contract, and diagnostics contract
- keep SDK contracts versioned and narrow
- document what package DLLs may and may not access

Acceptance:

- a sample in-repo test package can compile against the SDK contract
- app internals are not required for a package to register a renderer
- SDK version mismatch has a clear diagnostic shape
- docs state native packages are trusted code, not a sandbox

### Stage 19: Load Trusted Native Package DLLs

Purpose: load package-local `native/*.dll` assemblies and let them register capabilities.

Status: complete for the controlled local path. `NativePackageLoader` loads protected package DLLs from `native/*.dll` through `AssemblyLoadContext`, discovers `INativeWidgetPackage`, validates SDK version, bridges renderer factories into `PluginHost.NativeImplementationRegistry`, bridges actions into `ActionService` registration, bridges SDK-declared data providers into `PluginHost.DataProviders`, records load diagnostics, and exposes those diagnostics in Manager Developer diagnostics. SDK v1 data providers declare keys only; reads return `NativeProviderReadNotImplemented` until a read callback contract is added.

Build:

- implement `NativePackageLoader`
- use `AssemblyLoadContext` for package assembly loading
- discover a declared entrypoint type from package metadata or native package metadata
- invoke registration into PluginHost registries
- record diagnostics for missing DLL, missing entrypoint, version mismatch, load exception, and duplicate registration

Acceptance:

- a local package with `native/*.dll` can register a renderer
- failed native loading does not crash startup
- package diagnostics are visible to Developer diagnostics
- native package loading is disabled or restricted for untrusted/unknown packages until trust policy exists
- native data provider registration is visible through `DataHub`

### Stage 20: Package Trust, Compatibility, And Publish Behavior

Purpose: make native package loading operationally safe enough for controlled use.

Status: complete for the controlled local path. Native package loading now requires explicit `nativeTrust: "trusted"` on protected packages, package compatibility fields record `sdkVersion` and `minimumWidgetDeskVersion`, bundled package `native/**` files are preserved by publish and first-run seeding, and `native-package-runbook.md` documents trust, compatibility, diagnostics, disabling, and rollback.

Build:

- add explicit trust policy for native packages
- decide protected built-in package behavior versus user-installed packages
- include compatibility fields such as SDK version and minimum WidgetDesk version
- ensure publish and first-run seeding preserve `native/**`
- add runbook for installing, disabling, and diagnosing native packages

Acceptance:

- packages without native trust are not loaded by default
- protected built-in packages can load trusted built-in native implementations
- published MVP package preserves native package files
- docs explain trust, compatibility, crash risk, and rollback

## Decisions

- Native packages are trusted code, not a sandbox.
- Widget manifests remain metadata and wiring, not a drawing DSL.
- WidgetDesk will not compile C# source from package folders at runtime.
- First native DLL support should use a narrow SDK contract and controlled diagnostics before marketplace or public import.
- Built-in renderers should be migrated to the same implementationRef resolution path before external DLL loading.
- Public package signing and marketplace flows are out of scope until the trusted local loading path is stable.

## Open Questions

- Should `WidgetDesk.Sdk` live as a separate project immediately, or should the first pass use `WidgetDesk.Core` contracts and split later?
- Should native package entrypoints be declared in `package.json` or in a separate `native/package.json` file?
- Should native package unload be supported in the first implementation, or should package changes require app restart?
- How much WPF surface should the SDK expose to renderer authors?
- Should trusted native package loading be user-config gated, package-manifest gated, or both?
