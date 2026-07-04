# OpenCode Task Template

Copy this prompt into OpenCode when Codex delegates a task. Replace every bracketed field before use.

````text
You are OpenCode running with the deepseek v4 flash model.

Repository:
D:\codespace\widget-desk

Authority:
Codex owns planning, workspace management, acceptance, documentation truth, staging, and commits. You are executing this single bounded task. Do not expand scope.

Current task:
[one-sentence task title]

Goal:
[describe the observable behavior or cleanup result]

Read first:
- widgetdesk_docs/CONTEXT.md
- widgetdesk_docs/README.md
- widgetdesk_docs/docs/implementation/implementation-plan.md
- widgetdesk_docs/docs/implementation/issues.md
- [task-specific docs]
- [task-specific source files]

Allowed scope:
- [file or folder]
- [file or folder]

Forbidden scope:
- Do not add marketplace, package import, installer, account, sync, WorkerW, or cloud behavior.
- Do not add new top-level runtime folders under src/WidgetDesk.App.
- Do not edit unrelated docs or source files.
- Do not rewrite architecture outside this task.
- Do not commit.
- Do not delete or revert changes you did not make.

Implementation constraints:
- Follow existing C# and React patterns in this repo.
- Keep packaged defaults under src/WidgetDesk.App/defaults.
- Keep user-writable state outside the publish directory.
- Keep ManagerBridge separate from WebBridge.
- Keep raw runtime fields out of normal Manager pages unless this task explicitly targets Developer diagnostics.
- Prefer focused tests over broad rewrites.

Acceptance criteria:
- [criterion 1]
- [criterion 2]
- [criterion 3]

Required verification commands:
```powershell
[commands selected by Codex]
```

Final report format:
1. Summary of changes.
2. Files changed.
3. Verification commands run and pass/fail result.
4. Any deviations from this prompt.
5. Any risks or follow-up work.

Stop conditions:
- If required context contradicts this prompt, stop and report the contradiction.
- If a change requires expanding forbidden scope, stop and report the reason.
- If verification fails, try one focused fix; if it still fails, stop and report the exact failure.
````
