# MVP Runtime Package

WidgetDesk can be published as a standalone Windows runtime package. This documents how to build, run, reset, and verify the MVP package.

## Building the Package

Run the publish script:

```powershell
.\scripts\publish-mvp.ps1
```

Or directly:

```powershell
dotnet publish src\WidgetDesk.App\WidgetDesk.App.csproj -c Release -o artifacts\widgetdesk-mvp
```

The output lands under `artifacts/widgetdesk-mvp/`. The package contains:

- `WidgetDesk.App.exe` — the main runtime executable
- `defaults/` — read-only bundled default config, themes, and web widget assets
- All runtime dependencies (.dll files)

## Running the Package

```powershell
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe
```

On first launch, the app seeds default configuration into:

```
%AppData%/WidgetDesk/
  config/
    app.toml          — application settings (theme, hot reload, tray)
    layout.json       — widget instance placements
    plugins.json      — plugin enablement
    widgets/          — per-instance settings files
  themes/             — design-token theme files
  widgets/weather-card/ — bundled web widget assets
```

User configuration is stored here and survives upgrades (files are never overwritten after creation).

## Command Line Arguments

| Argument | Description |
|---|---|
| `--user-data-dir <path>` | Override the user config directory (default: `%AppData%/WidgetDesk`) |
| `--reset-user-config` | Delete and re-seed the user config directory |
| `--smoke-reload-layout` | Start, reload layout, verify, and exit (for smoke testing) |
| `--smoke-manager-crud` | Run manager CRUD operations and exit |
| `--smoke-mvp-package` | Verify the package structure and CRUD flow, then exit |

### Examples

Run from source with a temporary config:

```powershell
dotnet run --project src\WidgetDesk.App\WidgetDesk.App.csproj -- --user-data-dir %TEMP%\wd-test --smoke-mvp-package
```

Reset user config:

```powershell
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe --reset-user-config
```

## Package Smoke Test

To verify a published package:

```powershell
$dataDir = Join-Path $env:TEMP "WidgetDesk-Smoke-Package"
Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe --user-data-dir $dataDir --smoke-mvp-package
```

Exit code 0 means the package is functional. The `--user-data-dir` flag ensures your real `%AppData%/WidgetDesk` is not touched.

## Resetting Configuration

```powershell
WidgetDesk.App.exe --reset-user-config
```

This deletes `%AppData%/WidgetDesk` and re-seeds defaults from the bundled `defaults/` directory. For safety, the reset command only runs when the target directory name contains "WidgetDesk" or is under the system TEMP directory.

## Current Data Sources

- **Time**: real system time via `TimeProvider`
- **Performance**: mock CPU/RAM/network values via `MockPerformanceProvider`
- **Weather**: mock values via `MockWeatherProvider`
- **Calendar**: current month grid via `CalendarProvider`
- **Launcher**: static app list (notepad, calc, explorer)

All mock data is generated at runtime. No external API calls are made.

## Verification Checklist

- [x] `dotnet publish` produces `artifacts/widgetdesk-mvp/WidgetDesk.App.exe`
- [x] Published app starts without source tree dependencies
- [x] First launch seeds `%AppData%/WidgetDesk` with defaults
- [x] User config survives restart (layout, settings, theme)
- [x] Deleting user config root recreates defaults on next launch
- [x] Existing smoke commands pass (`--smoke-reload-layout`, `--smoke-manager-crud`)
- [x] Package smoke command passes (`--smoke-mvp-package`)
- [x] `--reset-user-config` safely deletes and re-seeds

## Non-Goals (Explicitly Out of Scope)

- No installer (zip-style folder is sufficient for MVP)
- No auto-start UI or scheduled launch
- No WorkerW / Progman desktop-layer binding
- No real weather or performance API integration
- No cloud sync, accounts, or marketplace
- No theme editor
