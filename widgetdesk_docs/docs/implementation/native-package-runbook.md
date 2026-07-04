# Native Package Runbook

Native packages are trusted in-process .NET code. They are not sandboxed.

## Trust Policy

- WidgetDesk loads native DLLs only when the package manifest has both `protected: true` and `nativeTrust: "trusted"`.
- Packages without `nativeTrust: "trusted"` are skipped by the native loader.
- Non-protected packages are skipped even if they declare `nativeTrust: "trusted"`.
- Package SDK compatibility is declared with `sdkVersion`.
- Minimum app compatibility is declared with `minimumWidgetDeskVersion`.

## Install

1. Place the package under `%AppData%\WidgetDesk\packages\<package-id>`.
2. Include `package.json`, `widgets/*.json`, and package assets.
3. Put native assemblies under `native/`.
4. Set `nativeTrust: "trusted"` only for packages you fully trust.
5. Restart WidgetDesk.

## Disable

Remove `nativeTrust` from `package.json`, set it to an unsupported value, or move the package folder out of `packages/`.

## Roll Back

1. Exit WidgetDesk.
2. Restore the previous package folder or remove the package folder.
3. Start WidgetDesk again.

## Diagnose

- Open Manager -> Developer.
- Check Native Package Diagnostics for missing DLLs, missing entrypoints, SDK version mismatch, load exceptions, duplicate registrations, and successful loads.
- Package load failures should not crash startup; they should appear as diagnostics.

## Publish And First Run

- `scripts/publish-mvp.ps1` publishes app defaults, including package-local `native/**` files when present under `src/WidgetDesk.App/defaults/packages/<package-id>/native/`.
- On first run, WidgetDesk copies bundled package directories recursively into the user package directory, preserving `native/**`.
