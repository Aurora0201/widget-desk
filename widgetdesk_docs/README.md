# WidgetDesk Documentation

WidgetDesk is a Windows native multi-window widget runtime. Each widget is a real WPF window; WPF and Win32 interop own window behavior; WPF or WebView2 render the widget content; DataHub, ThemeEngine, ConfigStore, PluginHost, and ActionService provide the shared runtime.

This folder is the normalized planning set. The original discussion notes are preserved once under `archive/original-discussion/`.

## Current Focus

The runtime architecture slices and MVP runtime package have initial implementations. The current milestone is MVP validation and polish:

- publish with `scripts/publish-mvp.ps1` into `artifacts/widgetdesk-mvp/`
- run user-writable configuration from `%AppData%/WidgetDesk`, or `--user-data-dir` during smoke tests
- keep packaged defaults read-only under `defaults/`
- validate daily-use flows from the published package before adding new widget features

## Start Here

- [CONTEXT.md](./CONTEXT.md) defines the project language. Use these terms in issues, code, and future docs.
- [docs/product-boundaries.md](./docs/product-boundaries.md) records product scope, MVP boundaries, and explicit non-goals.
- [docs/system-design.md](./docs/system-design.md) explains the runtime modules and their interfaces.
- [docs/manager-ui-ux.md](./docs/manager-ui-ux.md) defines the Manager product information architecture.
- [docs/implementation/implementation-plan.md](./docs/implementation/implementation-plan.md) is the staged build plan.
- [docs/implementation/issues.md](./docs/implementation/issues.md) breaks the plan into tracer-bullet implementation slices.
- [docs/implementation/codex-opencode-workflow.md](./docs/implementation/codex-opencode-workflow.md) defines the Codex planning/review and OpenCode execution loop.
- [docs/implementation/opencode-task-template.md](./docs/implementation/opencode-task-template.md) is the strict prompt template for delegated OpenCode tasks.
- [docs/implementation/native-dll-package-plan.md](./docs/implementation/native-dll-package-plan.md) plans the path from built-in native implementations to trusted `native/*.dll` package loading.
- [docs/adr/](./docs/adr/) records architecture decisions that would be surprising without context.

## Reading By Task

- Building window behavior: read `CONTEXT.md`, `docs/windowing-and-interaction.md`, then ADR 0001, 0002, 0003, and 0012.
- Building WPF or WebView2 widgets: read `docs/rendering-and-webbridge.md`, `docs/datahub.md`, then ADR 0004, 0005, 0007, and 0014.
- Building config, theme, plugins, or actions: read `docs/config-theme-plugin-action.md`, then ADR 0008, 0009, 0010, 0011, and 0013.
- Building Manager UI: read `docs/manager-ui-ux.md`, `CONTEXT.md`, and `docs/system-design.md`.
- Planning implementation: read `docs/implementation/implementation-plan.md` and `docs/implementation/issues.md`.
- Delegating implementation to OpenCode: read `docs/implementation/codex-opencode-workflow.md`, then fill `docs/implementation/opencode-task-template.md`.
- Planning native package loading: read `docs/implementation/native-dll-package-plan.md` and ADR 0020.
- MVP runtime package: read `docs/implementation/mvp-runtime-package.md`.

## Documentation Rules

- Keep `CONTEXT.md` as glossary only. Do not put implementation plans there.
- Add ADRs only for decisions that are hard to reverse, surprising without context, and based on a real trade-off.
- Prefer vertical slices in implementation docs: each slice should be demoable or verifiable on its own.
- Preserve the product boundary: first prove the multi-window runtime, then expand renderer, data, theme, and plugin capability.
- Keep only one copy of historical raw discussion notes under `archive/original-discussion/`.
