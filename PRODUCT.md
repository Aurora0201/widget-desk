# Product

## Register

product

## Users

WidgetDesk users manage desktop widgets as installed skin suites. They expect package-first organization similar to Rainmeter: installed packages contain widgets, skins/themes, assets, and package-level operations.

## Product Purpose

WidgetDesk is a native Windows desktop widget runtime and manager. The Manager exists to make installed packages, desktop widget instances, package themes, settings, and diagnostics understandable without exposing raw runtime fields first.

The Manager UI should be rendered by a React application hosted in WebView2. WPF remains responsible for the native shell, tray, desktop windows, and runtime integration.

## Brand Personality

Calm, precise, desktop-native.

## Anti-references

The Manager should not look like unstyled Win32/WPF default controls, a marketing page, or a generic SaaS dashboard. It should avoid global theme concepts that hide package ownership.

## Design Principles

- Package first: users should see installed skin packages before implementation types.
- Task first: common actions should sit near the state they affect.
- Native but intentional: use Windows-native technology with deliberate custom styling.
- React for Manager UI: use web UI tooling for package management, theme browsing, settings, and diagnostics surfaces.
- Progressive detail: keep raw ids and diagnostics out of the default Overview.
- Stable surfaces: management actions should not shift layout or hide important state.

## Accessibility & Inclusion

Aim for WCAG AA contrast, keyboard-focusable controls, readable system fonts, and reduced-motion-friendly interactions.
