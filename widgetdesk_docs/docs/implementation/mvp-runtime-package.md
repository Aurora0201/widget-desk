# MVP Runtime Package

WidgetDesk can be published as a standalone Windows runtime package. This document is the source of truth for building, running, resetting, and smoke-testing the MVP package.

## Current State

- Package output: `artifacts/widgetdesk-mvp/`
- Main executable: `artifacts/widgetdesk-mvp/WidgetDesk.App.exe`
- Bundled defaults: `artifacts/widgetdesk-mvp/defaults/`
- Default user state: `%AppData%/WidgetDesk`
- Temporary user state for tests: pass `--user-data-dir <path>`

The published package must not contain editable top-level `config/`, `themes/`, `widgets/`, or `packages/` directories. Runtime user state and installed package copies are seeded from `defaults/` into the user data directory on first launch.

## Build

Preferred:

```powershell
.\scripts\publish-mvp.ps1
```

Equivalent direct command:

```powershell
dotnet publish src\WidgetDesk.App\WidgetDesk.App.csproj -c Release -o artifacts\widgetdesk-mvp
```

Expected package contents:

- `WidgetDesk.App.exe`: main runtime executable
- `defaults/`: read-only default config, themes, widget settings, and web widget assets
- runtime `.dll`, `.json`, and WebView2 dependency files

## Run

```powershell
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe
```

On first launch, WidgetDesk seeds missing files into:

```text
%AppData%/WidgetDesk/
  config/
    app.toml
    layout.json
    plugins.json
    widgets/
      clock-main.json
      performance-main.json
      launcher-main.json
      weather-main.json
      calendar-main.json
  packages/
    widgetdesk-core/
      package.json
      widgets/
        clock.json
        performance.json
        launcher.json
        weather.json
        calendar.json
      themes/
        macos-glass.json
        minimal-solid.json
      web/
        weather-card/
          index.html
```

Current compatibility note: the runtime now loads package manifests from `packages/widgetdesk-core` first. Legacy top-level `themes/` and `widgets/` directories may still be seeded for older ThemeEngine/Web Widget compatibility, but new runtime and Manager work should use the package catalog and package-local `web/**` assets.

Existing user files are not overwritten during normal startup.

## Commands

| Argument | Description |
|---|---|
| `--user-data-dir <path>` | Override the user state directory. Use this for smoke tests. |
| `--reset-user-config` | Delete and re-seed the target user state directory. |
| `--smoke-reload-layout` | Start, reload layout, write validation report, and exit. |
| `--smoke-manager-crud` | Run manager add, enable, layout update, remove, reload, and exit. |
| `--smoke-mvp-package` | Verify package/user-state structure and CRUD flow, then exit. |

Reset safety: `--reset-user-config` only deletes a target whose final directory name contains `WidgetDesk` or that is under the system temp directory.

## Smoke Test

Use a temporary user directory so real `%AppData%/WidgetDesk` is not touched:

```powershell
$dataDir = Join-Path $env:TEMP "WidgetDesk-Smoke-Package"
Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
$exe = Resolve-Path artifacts\widgetdesk-mvp\WidgetDesk.App.exe
$p = Start-Process -FilePath $exe -ArgumentList @("--user-data-dir", $dataDir, "--smoke-mvp-package") -Wait -PassThru
$p.ExitCode
```

Exit code `0` means the package smoke passed. Because `WidgetDesk.App.exe` is a Windows GUI executable, prefer `Start-Process -Wait -PassThru` when scripting package checks.

## Reset

Default user config reset:

```powershell
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe --reset-user-config
```

Test reset with a temporary directory:

```powershell
$dataDir = Join-Path $env:TEMP "WidgetDesk-Reset-Test"
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe --user-data-dir $dataDir --reset-user-config
```

## Current Data Sources

- Time: real system time through `TimeProvider`
- Performance: mock CPU/RAM/network values through `MockPerformanceProvider`
- Weather: mock values through `MockWeatherProvider`
- Calendar: local current-month grid
- Launcher: static app list such as notepad, calc, and explorer

No external API calls are made in the MVP.

## Verified Checklist

- [x] `scripts/publish-mvp.ps1` creates `artifacts/widgetdesk-mvp/WidgetDesk.App.exe`
- [x] Published app starts without source-tree config dependencies
- [x] Published package contains `defaults/`
- [x] Published package does not contain editable top-level `config/`, `themes/`, `widgets/`, or `packages/`
- [x] First launch seeds user state into `%AppData%/WidgetDesk` or the supplied `--user-data-dir`
- [x] Existing smoke commands pass: `--smoke-reload-layout`, `--smoke-manager-crud`
- [x] Package smoke passes: `--smoke-mvp-package`
- [x] Reset safely deletes and re-seeds the target user state directory

## Non-Goals

- No installer; a zip-style folder is enough for MVP
- No auto-start UI
- No WorkerW or Progman desktop-layer binding
- No real weather API
- No cloud sync, accounts, or marketplace
- No theme editor
