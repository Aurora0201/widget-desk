# Themes Are Owned By Packages

WidgetDesk themes are package-owned assets, not global skins. The Manager may show themes from all installed packages in one Themes page, but each theme belongs to one Widget Package and applies to widgets from that package so package authors can control visual intent without creating cross-package coupling.

## Consequences

- The desktop can run widget instances from multiple packages at the same time.
- Each widget instance can only select a theme from the package that owns its widget definition.
- A package can provide multiple themes.
- A widget definition can specify its default theme.
- Users can choose a theme before adding a widget.
- Users can switch a widget instance's theme after adding it.
- Package details can set the package default theme.
- Package default theme affects future instances only; existing instances keep their selected theme.
- Manager UI light/dark mode is a separate Manager UI theme and must not change desktop widget package themes.

## Current Implementation

As of commit `54733e2`, package default themes are stored per package in `AppSettings.PackageDefaultThemes` and serialized under `[package_defaults]` in `app.toml`. `manager.setPackageDefaultTheme` validates that the selected theme belongs to the package and affects future instances. Existing instances keep their explicit `ThemeId`.
