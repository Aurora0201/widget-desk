# Codex And OpenCode Workflow

This workflow makes Codex the workspace owner and reviewer, while OpenCode executes bounded implementation tasks with the `deepseek v4 flash` model.

## Roles

**Codex owns planning and acceptance.**

- read the current source, docs, and git state before writing a task
- choose the next vertical slice from `implementation-plan.md` and `issues.md`
- write the OpenCode task prompt with exact scope, files, constraints, commands, and acceptance criteria
- keep project documents synchronized after acceptance
- run independent verification after OpenCode finishes
- make final corrections when needed
- stage and commit only after acceptance passes

**OpenCode executes one task package.**

- follow the task prompt exactly
- keep changes inside the declared scope
- prefer existing project patterns over new architecture
- run the required verification commands
- report changed files, commands run, failures, and any deviations
- do not commit unless Codex explicitly asks for a commit in that task
- do not rewrite planning documents unless the task explicitly includes documentation updates

## Standard Loop

1. Codex inspects current state.
2. Codex writes a strict OpenCode task prompt from the template.
3. The user runs OpenCode with `deepseek v4 flash`.
4. OpenCode completes the task and reports results.
5. Codex reviews the diff, source behavior, docs, and verification output.
6. Codex fixes gaps directly if they are small and in scope.
7. Codex updates docs when the accepted behavior changes project truth.
8. Codex stages and commits the accepted result.
9. Codex writes the next task only after the workspace is clean or the remaining changes are intentionally carried forward.

## Workspace Rules

- Treat `widgetdesk_docs/` as the planning source of truth.
- Treat `src/WidgetDesk.App/defaults/` as packaged defaults.
- Do not add top-level runtime folders such as `config/`, `themes/`, `widgets/`, or `packages/` under `src/WidgetDesk.App`.
- Keep generated output out of git: `artifacts/`, `bin/`, `obj/`, `node_modules/`, and local tool directories.
- Keep Manager UI source in `src/WidgetDesk.ManagerUi`; commit `dist/` only because the WPF app loads bundled Manager assets without a frontend dev server.
- Preserve the product boundary: prove the desktop widget runtime before adding marketplace, account, installer, sync, or WorkerW behavior.

## Required Verification

OpenCode must run the task-specific checks that Codex lists in the prompt. For normal runtime or Manager changes, the default verification set is:

```powershell
dotnet build WidgetDesk.slnx
dotnet test tests\WidgetDesk.Tests\WidgetDesk.Tests.csproj
cd src\WidgetDesk.ManagerUi
npm run build
cd ..\..
.\scripts\publish-mvp.ps1
.\artifacts\widgetdesk-mvp\WidgetDesk.App.exe --smoke-mvp-package --user-data-dir .\artifacts\smoke-user-data
```

Codex may reduce this list only for docs-only or narrowly scoped non-runtime work, and must say why.

## Codex Acceptance Checklist

Codex accepts OpenCode work only when all applicable checks are true:

- `git status --short` contains only expected source or doc changes
- no generated junk or duplicate package/default folders were introduced
- implementation matches the task scope and does not add surprise features
- user-facing Manager pages avoid raw runtime fields unless the task is Developer diagnostics
- packaged defaults remain read-only source defaults
- user-writable state remains outside the publish directory
- tests and smoke checks pass, or failures are understood and documented before continuing
- docs match the accepted source behavior

## Failure Handling

If OpenCode fails or drifts:

- Codex records the exact mismatch against the task prompt
- Codex either patches the gap directly or writes a smaller corrective OpenCode task
- Codex does not commit partially accepted work
- Codex keeps unrelated user changes intact

