import { StrictMode, useEffect, useMemo, useState } from "react";
import { createRoot } from "react-dom/client";
import { invokeManager } from "./bridge";
import type { DesktopWidget, ManagerState, WidgetCard } from "./types";
import "./styles.css";

const pages = ["Overview", "Desktop Widgets", "Widget Library", "Themes", "Developer"] as const;
type Page = (typeof pages)[number];

function App() {
  const [page, setPage] = useState<Page>("Overview");
  const [state, setState] = useState<ManagerState | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [status, setStatus] = useState("");
  const [error, setError] = useState("");

  const selected = state?.desktopWidgets.find((widget) => widget.instanceId === selectedId) ?? state?.desktopWidgets[0] ?? null;

  async function refresh(message = "") {
    try {
      setError("");
      const next = await invokeManager<ManagerState>("manager.getState");
      setState(next);
      if (message) setStatus(message);
      if (!selectedId && next.desktopWidgets[0]) setSelectedId(next.desktopWidgets[0].instanceId);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    }
  }

  async function run<T>(action: () => Promise<T>, message: string) {
    try {
      setError("");
      await action();
      await refresh(message);
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    }
  }

  useEffect(() => {
    void refresh();
  }, []);

  if (!state) {
    return <main className="boot">Loading WidgetDesk Manager...</main>;
  }

  return (
    <main className="app">
      <header className="topbar">
        <div>
          <h1>WidgetDesk Manager</h1>
          <p>Manage skin packages, desktop widgets, package themes, and diagnostics.</p>
        </div>
        <div className="top-actions">
          <button onClick={() => run(() => invokeManager("manager.toggleEditMode"), "Edit mode toggled.")}>Toggle edit mode</button>
          <button onClick={() => run(() => invokeManager("manager.reloadLayout"), "Desktop widgets reloaded.")}>Reload layout</button>
          <button onClick={() => run(() => invokeManager("manager.openConfigFolder"), "Config folder opened.")}>Open config</button>
          <button onClick={() => refresh("Manager refreshed.")}>Refresh</button>
        </div>
      </header>

      <nav className="tabs">
        {pages.map((item) => (
          <button className={item === page ? "active" : ""} key={item} onClick={() => setPage(item)}>
            {item}
          </button>
        ))}
      </nav>

      {status && <div className="status">{status}</div>}
      {error && <div className="error">{error}</div>}

      {page === "Overview" && <Overview state={state} run={run} />}
      {page === "Desktop Widgets" && <DesktopWidgets state={state} selected={selected} setSelectedId={setSelectedId} run={run} />}
      {page === "Widget Library" && <WidgetLibrary state={state} run={run} />}
      {page === "Themes" && <Themes state={state} run={run} />}
      {page === "Developer" && <Developer state={state} />}
    </main>
  );
}

function Overview({ state, run }: { state: ManagerState; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  return (
    <section className="page-grid">
      <div className="span-2">
        <PageTitle title="Installed Skin Packages" subtitle="Packages own their themes. Choose a skin inside its package first; widget and layout operations stay secondary." />
        <ThemePackageList state={state} run={run} />
      </div>
      <RuntimePanel state={state} />
      <QuickActions run={run} />
    </section>
  );
}

function Themes({ state, run }: { state: ManagerState; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  return (
    <section>
      <PageTitle title="Package Themes" subtitle="Themes are grouped by owning package. There is no global theme list." />
      <ThemePackageList state={state} run={run} />
    </section>
  );
}

function ThemePackageList({ state, run }: { state: ManagerState; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  return (
    <div className="package-stack">
      {state.themePackages.map((pkg) => (
        <article className="package" key={pkg.packageId}>
          <header>
            <div>
              <h2>{pkg.packageName}</h2>
              <p>{pkg.widgetCount} widgets · {pkg.description}</p>
            </div>
            <span>{pkg.themes.length} skins</span>
          </header>
          <div className="theme-grid">
            {pkg.themes.map((theme) => (
              <section className={theme.isCurrent ? "theme-card current" : "theme-card"} key={theme.themeId}>
                <i style={{ background: theme.accent }} />
                <h3>{theme.name}</h3>
                <p>{theme.description}</p>
                <button disabled={theme.isCurrent} onClick={() => run(() => invokeManager("manager.switchPackageTheme", { themeId: theme.themeId }), `Applied ${theme.name}.`)}>
                  {theme.isCurrent ? "In use" : "Apply"}
                </button>
              </section>
            ))}
          </div>
        </article>
      ))}
    </div>
  );
}

function RuntimePanel({ state }: { state: ManagerState }) {
  const metrics = [
    ["Edit mode", state.runtime.editMode ? "On" : "Off"],
    ["Current theme", state.runtime.currentThemeName],
    ["Desktop widgets", state.runtime.desktopWidgetCount],
    ["Web widgets", state.runtime.webWidgetCount],
    ["Available widgets", state.runtime.availableWidgetCount],
    ["Data status", state.runtime.dataStatus]
  ];

  return (
    <section className="panel">
      <h2>Runtime Status</h2>
      <p>Check what is running before changing layout or entering edit mode.</p>
      <div className="metrics">
        {metrics.map(([label, value]) => (
          <div className="metric" key={label}>
            <strong>{value}</strong>
            <span>{label}</span>
          </div>
        ))}
      </div>
    </section>
  );
}

function QuickActions({ run }: { run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  return (
    <section className="panel">
      <h2>Common Actions</h2>
      <div className="button-stack">
        <button onClick={() => run(() => invokeManager("manager.toggleEditMode"), "Edit mode toggled.")}>Toggle edit mode</button>
        <button onClick={() => run(() => invokeManager("manager.reloadLayout"), "Desktop widgets reloaded.")}>Reload desktop widgets</button>
        <button onClick={() => run(() => invokeManager("manager.openConfigFolder"), "Config folder opened.")}>Open config folder</button>
      </div>
    </section>
  );
}

function DesktopWidgets({ state, selected, setSelectedId, run }: {
  state: ManagerState;
  selected: DesktopWidget | null;
  setSelectedId: (id: string) => void;
  run: <T>(action: () => Promise<T>, message: string) => Promise<void>;
}) {
  return (
    <section className="split">
      <div>
        <PageTitle title="Desktop Widgets" subtitle="Manage concrete widget instances already placed on the desktop." />
        <div className="list">
          {state.desktopWidgets.map((widget) => (
            <article className={selected?.instanceId === widget.instanceId ? "row-card selected" : "row-card"} key={widget.instanceId} onClick={() => setSelectedId(widget.instanceId)}>
              <h3>{widget.name}</h3>
              <p>{widget.packageName} / {widget.groupName}</p>
              <div className="chips">
                <span>{widget.stateLabel}</span>
                <span>{widget.interactionLabel}</span>
                <span>{widget.lockLabel}</span>
              </div>
              <small>{widget.positionLabel} · {widget.sizeLabel}</small>
            </article>
          ))}
        </div>
      </div>
      <WidgetEditor widget={selected} run={run} />
    </section>
  );
}

function WidgetEditor({ widget, run }: { widget: DesktopWidget | null; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  const [draft, setDraft] = useState<DesktopWidget | null>(widget);
  const [settings, setSettings] = useState("{}");

  useEffect(() => {
    setDraft(widget);
    setSettings(JSON.stringify(widget?.settings ?? {}, null, 2));
  }, [widget]);

  if (!draft) {
    return <aside className="panel">Select a desktop widget.</aside>;
  }

  function setBound(name: keyof DesktopWidget["bounds"], value: string) {
    setDraft((current) => current ? { ...current, bounds: { ...current.bounds, [name]: Number(value) } } : current);
  }

  return (
    <aside className="panel editor">
      <h2>Configure Desktop Widget</h2>
      <label><input type="checkbox" checked={draft.enabled} onChange={(event) => setDraft({ ...draft, enabled: event.target.checked })} /> Visible</label>
      <div className="form-grid">
        <label>X<input value={draft.bounds.x} type="number" onChange={(e) => setBound("x", e.target.value)} /></label>
        <label>Y<input value={draft.bounds.y} type="number" onChange={(e) => setBound("y", e.target.value)} /></label>
        <label>Width<input value={draft.bounds.width} type="number" onChange={(e) => setBound("width", e.target.value)} /></label>
        <label>Height<input value={draft.bounds.height} type="number" onChange={(e) => setBound("height", e.target.value)} /></label>
      </div>
      <label>Interaction
        <select value={draft.interactionMode} onChange={(event) => setDraft({ ...draft, interactionMode: event.target.value })}>
          <option>Passive</option>
          <option>Interactive</option>
        </select>
      </label>
      <label><input type="checkbox" checked={draft.locked} onChange={(event) => setDraft({ ...draft, locked: event.target.checked })} /> Locked</label>
      <button onClick={() => run(() => invokeManager("manager.updateDesktopWidget", {
        instanceId: draft.instanceId,
        enabled: draft.enabled,
        locked: draft.locked,
        interactionMode: draft.interactionMode,
        bounds: draft.bounds
      }), "Desktop widget updated.")}>Apply layout</button>
      <label>Advanced settings JSON
        <textarea value={settings} onChange={(event) => setSettings(event.target.value)} />
      </label>
      <button onClick={() => run(() => invokeManager("manager.updateWidgetSettings", {
        instanceId: draft.instanceId,
        settings: JSON.parse(settings) as Record<string, unknown>
      }), "Advanced settings applied.")}>Apply advanced settings</button>
      <button className="danger" onClick={() => run(() => invokeManager("manager.removeDesktopWidget", { instanceId: draft.instanceId }), "Desktop widget removed.")}>Remove</button>
    </aside>
  );
}

function WidgetLibrary({ state, run }: { state: ManagerState; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  const groups = useMemo(() => groupBy(state.widgetLibrary, (card) => card.groupName), [state.widgetLibrary]);
  return (
    <section>
      <PageTitle title="Widget Library" subtitle="Add widgets without choosing renderer internals." />
      {Object.entries(groups).map(([group, cards]) => (
        <section className="library-group" key={group}>
          <h2>{group}</h2>
          <div className="library-grid">
            {cards.map((card) => <WidgetCardView key={card.widgetType} card={card} run={run} />)}
          </div>
        </section>
      ))}
    </section>
  );
}

function WidgetCardView({ card, run }: { card: WidgetCard; run: <T>(action: () => Promise<T>, message: string) => Promise<void> }) {
  return (
    <article className="widget-card">
      <h3>{card.name}</h3>
      <p>{card.packageName}</p>
      <div>{card.description}</div>
      <small>{card.recommendedSize} · {card.interactionLabel}</small>
      <button onClick={() => run(() => invokeManager("manager.addWidget", { widgetType: card.widgetType, renderer: card.defaultRenderer }), `Added ${card.name}.`)}>
        Add to desktop
      </button>
    </article>
  );
}

function Developer({ state }: { state: ManagerState }) {
  return (
    <section>
      <PageTitle title="Developer Diagnostics" subtitle="Raw runtime details are preserved here, away from the default user flow." />
      <div className="panel">
        <strong>Config</strong>
        <code>{state.developer.configDirectory}</code>
      </div>
      <table>
        <thead><tr><th>InstanceId</th><th>Type</th><th>Renderer</th><th>Enabled</th><th>Interaction</th><th>Bounds</th></tr></thead>
        <tbody>
          {state.developer.runningWidgets.map((widget) => (
            <tr key={widget.instanceId}>
              <td>{widget.instanceId}</td>
              <td>{widget.widgetType}</td>
              <td>{widget.renderer}</td>
              <td>{widget.enabled ? "Yes" : "No"}</td>
              <td>{widget.interactionMode}</td>
              <td>{widget.bounds.x}, {widget.bounds.y} {widget.bounds.width}x{widget.bounds.height}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}

function PageTitle({ title, subtitle }: { title: string; subtitle: string }) {
  return (
    <div className="page-title">
      <h2>{title}</h2>
      <p>{subtitle}</p>
    </div>
  );
}

function groupBy<T>(items: T[], key: (item: T) => string): Record<string, T[]> {
  return items.reduce<Record<string, T[]>>((groups, item) => {
    const name = key(item);
    groups[name] ??= [];
    groups[name].push(item);
    return groups;
  }, {});
}

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>
);
