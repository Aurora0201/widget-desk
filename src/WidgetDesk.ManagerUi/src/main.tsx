import { StrictMode, useEffect, useMemo, useState } from "react";
import { createRoot } from "react-dom/client";
import {
  Activity,
  Boxes,
  Bug,
  Check,
  ChevronRight,
  Eye,
  FolderOpen,
  Grid3X3,
  Layers3,
  Lock,
  Monitor,
  Paintbrush,
  Plus,
  RefreshCw,
  Settings,
  Sparkles,
  Trash2,
  Unlock,
  Wrench
} from "lucide-react";
import { invokeManager } from "./bridge";
import type { DesktopWidget, ManagerState, WidgetCard } from "./types";
import "./styles.css";

const pages = ["Overview", "Desktop Widgets", "Widget Library", "Themes", "Developer"] as const;
type Page = (typeof pages)[number];

const pageIcons = {
  Overview: Activity,
  "Desktop Widgets": Monitor,
  "Widget Library": Grid3X3,
  Themes: Paintbrush,
  Developer: Bug
};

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
    return (
      <main className="flex min-h-screen items-center justify-center bg-desk-bg text-sm font-semibold text-desk-muted">
        Loading WidgetDesk Manager...
      </main>
    );
  }

  return (
    <main className="min-h-screen bg-desk-bg px-8 py-7 text-desk-ink">
      <header className="mb-6 flex flex-wrap items-start justify-between gap-5">
        <div className="max-w-2xl">
          <div className="mb-3 flex h-11 w-11 items-center justify-center rounded-xl border border-desk-line bg-white text-desk-accent">
            <Sparkles size={22} strokeWidth={2.2} />
          </div>
          <h1 className="text-3xl font-bold tracking-normal">WidgetDesk Manager</h1>
          <p className="mt-2 text-sm leading-6 text-desk-muted">
            Manage skin packages, desktop widgets, package themes, and diagnostics.
          </p>
        </div>
        <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap sm:justify-end">
          <ActionButton icon={Wrench} onClick={() => run(() => invokeManager("manager.toggleEditMode"), "Edit mode toggled.")}>
            Toggle edit mode
          </ActionButton>
          <ActionButton icon={RefreshCw} onClick={() => run(() => invokeManager("manager.reloadLayout"), "Desktop widgets reloaded.")}>
            Reload layout
          </ActionButton>
          <ActionButton icon={FolderOpen} onClick={() => run(() => invokeManager("manager.openConfigFolder"), "Config folder opened.")}>
            Open config
          </ActionButton>
          <ActionButton icon={RefreshCw} onClick={() => refresh("Manager refreshed.")}>
            Refresh
          </ActionButton>
        </div>
      </header>

      <nav className="mb-5 flex flex-wrap gap-2">
        {pages.map((item) => {
          const Icon = pageIcons[item];
          return (
            <button
              className={`inline-flex h-10 items-center gap-2 rounded-lg border px-3 text-sm font-semibold transition ${
                item === page
                  ? "border-desk-line bg-white text-desk-ink"
                  : "border-transparent bg-transparent text-slate-600 hover:border-desk-line hover:bg-white/70"
              }`}
              key={item}
              onClick={() => setPage(item)}
            >
              <Icon size={16} />
              {item}
            </button>
          );
        })}
      </nav>

      {status && <div className="mb-3 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm font-semibold text-amber-900">{status}</div>}
      {error && <div className="mb-3 rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm font-semibold text-red-900">{error}</div>}

      {page === "Overview" && <Overview state={state} run={run} />}
      {page === "Desktop Widgets" && <DesktopWidgets state={state} selected={selected} setSelectedId={setSelectedId} run={run} />}
      {page === "Widget Library" && <WidgetLibrary state={state} run={run} />}
      {page === "Themes" && <Themes state={state} run={run} />}
      {page === "Developer" && <Developer state={state} />}
    </main>
  );
}

function Overview({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <section className="grid grid-cols-1 gap-4 xl:grid-cols-[minmax(0,1fr)_300px]">
      <div className="xl:col-span-2">
        <PageTitle title="Installed Skin Packages" subtitle="Packages own their themes. Choose a skin inside its package first; widget and layout operations stay secondary." />
        <ThemePackageList state={state} run={run} />
      </div>
      <RuntimePanel state={state} />
      <QuickActions run={run} />
    </section>
  );
}

function Themes({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <section>
      <PageTitle title="Package Themes" subtitle="Themes are grouped by owning package. There is no global theme list." />
      <ThemePackageList state={state} run={run} />
    </section>
  );
}

function ThemePackageList({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <div className="grid gap-4">
      {state.themePackages.map((pkg) => (
        <article className="overflow-hidden rounded-xl border border-desk-line bg-white" key={pkg.packageId}>
          <header className="flex flex-wrap items-center justify-between gap-3 border-b border-desk-line bg-gradient-to-b from-white to-slate-50 px-5 py-4">
            <div>
              <div className="mb-2 inline-flex items-center gap-2 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-700">
                <Boxes size={14} />
                Skin package
              </div>
              <h2 className="text-xl font-bold">{pkg.packageName}</h2>
              <p className="mt-1 text-sm leading-6 text-desk-muted">
                {pkg.widgetCount} widgets / {pkg.description}
              </p>
            </div>
            <span className="rounded-full bg-slate-100 px-3 py-2 text-xs font-bold text-slate-700">{pkg.themes.length} skins</span>
          </header>
          <div className="grid gap-3 p-4 md:grid-cols-2">
            {pkg.themes.map((theme) => (
              <section
                className={`grid min-h-36 grid-rows-[auto_auto_1fr_auto] gap-2 rounded-xl border p-4 ${
                  theme.isCurrent ? "border-desk-accent bg-teal-50" : "border-desk-line bg-slate-50"
                }`}
                key={theme.themeId}
              >
                <div className="flex items-center justify-between gap-3">
                  <i className="block h-5 w-10 rounded-md border border-black/10" style={{ background: theme.accent }} />
                  {theme.isCurrent && <span className="inline-flex items-center gap-1 rounded-full bg-white px-2 py-1 text-xs font-bold text-desk-accent"><Check size={13} /> Active</span>}
                </div>
                <h3 className="text-base font-bold">{theme.name}</h3>
                <p className="text-sm leading-6 text-desk-muted">{theme.description}</p>
                <ActionButton
                  disabled={theme.isCurrent}
                  icon={theme.isCurrent ? Check : Paintbrush}
                  onClick={() => run(() => invokeManager("manager.switchPackageTheme", { themeId: theme.themeId }), `Applied ${theme.name}.`)}
                >
                  {theme.isCurrent ? "In use" : "Apply"}
                </ActionButton>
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
    ["Edit mode", state.runtime.editMode ? "On" : "Off", state.runtime.editMode ? Unlock : Lock],
    ["Current theme", state.runtime.currentThemeName, Paintbrush],
    ["Desktop widgets", state.runtime.desktopWidgetCount, Monitor],
    ["Web widgets", state.runtime.webWidgetCount, Layers3],
    ["Available widgets", state.runtime.availableWidgetCount, Grid3X3],
    ["Data status", state.runtime.dataStatus, Activity]
  ] as const;

  return (
    <section className="rounded-xl border border-desk-line bg-white p-5">
      <SectionHeader icon={Activity} title="Runtime Status" subtitle="Check what is running before changing layout or entering edit mode." />
      <div className="mt-4 grid grid-cols-2 gap-3 lg:grid-cols-3">
        {metrics.map(([label, value, Icon]) => (
          <div className="rounded-lg border border-desk-line bg-slate-50 p-3" key={label}>
            <Icon className="mb-3 text-desk-accent" size={17} />
            <strong className="block text-lg leading-5">{value}</strong>
            <span className="mt-1 block text-xs font-bold text-desk-muted">{label}</span>
          </div>
        ))}
      </div>
    </section>
  );
}

function QuickActions({ run }: { run: RunFn }) {
  return (
    <section className="rounded-xl border border-desk-line bg-white p-5">
      <SectionHeader icon={Settings} title="Common Actions" subtitle="Shortcuts for the running desktop." />
      <div className="mt-4 grid gap-2">
        <ActionButton icon={Wrench} onClick={() => run(() => invokeManager("manager.toggleEditMode"), "Edit mode toggled.")}>Toggle edit mode</ActionButton>
        <ActionButton icon={RefreshCw} onClick={() => run(() => invokeManager("manager.reloadLayout"), "Desktop widgets reloaded.")}>Reload desktop widgets</ActionButton>
        <ActionButton icon={FolderOpen} onClick={() => run(() => invokeManager("manager.openConfigFolder"), "Config folder opened.")}>Open config folder</ActionButton>
      </div>
    </section>
  );
}

function DesktopWidgets({ state, selected, setSelectedId, run }: {
  state: ManagerState;
  selected: DesktopWidget | null;
  setSelectedId: (id: string) => void;
  run: RunFn;
}) {
  return (
    <section className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_380px]">
      <div>
        <PageTitle title="Desktop Widgets" subtitle="Manage concrete widget instances already placed on the desktop." />
        <div className="grid gap-3">
          {state.desktopWidgets.map((widget) => (
            <article
              className={`cursor-pointer rounded-xl border bg-white p-4 transition ${
                selected?.instanceId === widget.instanceId ? "border-desk-accent bg-teal-50" : "border-desk-line hover:border-slate-300"
              }`}
              key={widget.instanceId}
              onClick={() => setSelectedId(widget.instanceId)}
            >
              <div className="flex items-start justify-between gap-4">
                <div>
                  <h3 className="text-base font-bold">{widget.name}</h3>
                  <p className="mt-1 text-sm text-desk-muted">{widget.packageName} / {widget.groupName}</p>
                </div>
                <ChevronRight className="text-slate-400" size={18} />
              </div>
              <div className="mt-3 flex flex-wrap gap-2">
                <Chip icon={Eye}>{widget.stateLabel}</Chip>
                <Chip icon={widget.locked ? Lock : Unlock}>{widget.lockLabel}</Chip>
                <Chip icon={Activity}>{widget.interactionLabel}</Chip>
              </div>
              <small className="mt-3 block text-desk-muted">{widget.positionLabel} / {widget.sizeLabel}</small>
            </article>
          ))}
        </div>
      </div>
      <WidgetEditor widget={selected} run={run} />
    </section>
  );
}

function WidgetEditor({ widget, run }: { widget: DesktopWidget | null; run: RunFn }) {
  const [draft, setDraft] = useState<DesktopWidget | null>(widget);
  const [settings, setSettings] = useState("{}");

  useEffect(() => {
    setDraft(widget);
    setSettings(JSON.stringify(widget?.settings ?? {}, null, 2));
  }, [widget]);

  if (!draft) {
    return <aside className="rounded-xl border border-desk-line bg-white p-5 text-sm font-semibold text-desk-muted">Select a desktop widget.</aside>;
  }

  function setBound(name: keyof DesktopWidget["bounds"], value: string) {
    setDraft((current) => current ? { ...current, bounds: { ...current.bounds, [name]: Number(value) } } : current);
  }

  return (
    <aside className="grid gap-3 rounded-xl border border-desk-line bg-white p-5">
      <SectionHeader icon={Settings} title="Configure Desktop Widget" subtitle={draft.name} />
      <label className="flex items-center gap-2 text-sm font-bold text-slate-700">
        <input type="checkbox" checked={draft.enabled} onChange={(event) => setDraft({ ...draft, enabled: event.target.checked })} />
        Visible
      </label>
      <div className="grid grid-cols-2 gap-2">
        <Field label="X" value={draft.bounds.x} onChange={(value) => setBound("x", value)} />
        <Field label="Y" value={draft.bounds.y} onChange={(value) => setBound("y", value)} />
        <Field label="Width" value={draft.bounds.width} onChange={(value) => setBound("width", value)} />
        <Field label="Height" value={draft.bounds.height} onChange={(value) => setBound("height", value)} />
      </div>
      <label className="grid gap-1 text-sm font-bold text-slate-700">
        Interaction
        <select className="h-10 rounded-lg border border-slate-300 bg-white px-3 font-normal" value={draft.interactionMode} onChange={(event) => setDraft({ ...draft, interactionMode: event.target.value })}>
          <option>Passive</option>
          <option>Interactive</option>
        </select>
      </label>
      <label className="flex items-center gap-2 text-sm font-bold text-slate-700">
        <input type="checkbox" checked={draft.locked} onChange={(event) => setDraft({ ...draft, locked: event.target.checked })} />
        Locked
      </label>
      <ActionButton icon={Check} onClick={() => run(() => invokeManager("manager.updateDesktopWidget", {
        instanceId: draft.instanceId,
        enabled: draft.enabled,
        locked: draft.locked,
        interactionMode: draft.interactionMode,
        bounds: draft.bounds
      }), "Desktop widget updated.")}>Apply layout</ActionButton>
      <label className="grid gap-1 text-sm font-bold text-slate-700">
        Advanced settings JSON
        <textarea className="min-h-32 resize-y rounded-lg border border-slate-300 bg-white p-3 font-mono text-xs font-normal" value={settings} onChange={(event) => setSettings(event.target.value)} />
      </label>
      <ActionButton icon={Check} onClick={() => run(() => invokeManager("manager.updateWidgetSettings", {
        instanceId: draft.instanceId,
        settings: JSON.parse(settings) as Record<string, unknown>
      }), "Advanced settings applied.")}>Apply advanced settings</ActionButton>
      <ActionButton danger icon={Trash2} onClick={() => run(() => invokeManager("manager.removeDesktopWidget", { instanceId: draft.instanceId }), "Desktop widget removed.")}>Remove</ActionButton>
    </aside>
  );
}

function WidgetLibrary({ state, run }: { state: ManagerState; run: RunFn }) {
  const groups = useMemo(() => groupBy(state.widgetLibrary, (card) => card.groupName), [state.widgetLibrary]);
  return (
    <section>
      <PageTitle title="Widget Library" subtitle="Add widgets without choosing renderer internals." />
      {Object.entries(groups).map(([group, cards]) => (
        <section className="mt-5" key={group}>
          <h2 className="mb-3 text-lg font-bold">{group}</h2>
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {cards.map((card) => <WidgetCardView key={card.widgetType} card={card} run={run} />)}
          </div>
        </section>
      ))}
    </section>
  );
}

function WidgetCardView({ card, run }: { card: WidgetCard; run: RunFn }) {
  return (
    <article className="grid min-h-48 gap-3 rounded-xl border border-desk-line bg-white p-4">
      <div className="flex items-start justify-between gap-3">
        <div>
          <h3 className="text-base font-bold">{card.name}</h3>
          <p className="mt-1 text-sm text-desk-muted">{card.packageName}</p>
        </div>
        <Plus className="text-desk-accent" size={18} />
      </div>
      <p className="text-sm leading-6 text-desk-muted">{card.description}</p>
      <small className="text-desk-muted">{card.recommendedSize} / {card.interactionLabel}</small>
      <ActionButton icon={Plus} onClick={() => run(() => invokeManager("manager.addWidget", { widgetType: card.widgetType, renderer: card.defaultRenderer }), `Added ${card.name}.`)}>
        Add to desktop
      </ActionButton>
    </article>
  );
}

function Developer({ state }: { state: ManagerState }) {
  return (
    <section>
      <PageTitle title="Developer Diagnostics" subtitle="Raw runtime details are preserved here, away from the default user flow." />
      <div className="rounded-xl border border-desk-line bg-white p-5">
        <div className="flex items-center gap-2 text-sm font-bold"><FolderOpen size={16} /> Config</div>
        <code className="mt-2 block break-all rounded-lg bg-slate-50 p-3 text-xs text-slate-700">{state.developer.configDirectory}</code>
      </div>
      <div className="mt-4 overflow-hidden rounded-xl border border-desk-line bg-white">
        <table className="w-full border-collapse text-left text-sm">
          <thead className="bg-slate-50 text-slate-700">
            <tr><th className="p-3">InstanceId</th><th className="p-3">Type</th><th className="p-3">Renderer</th><th className="p-3">Enabled</th><th className="p-3">Interaction</th><th className="p-3">Bounds</th></tr>
          </thead>
          <tbody>
            {state.developer.runningWidgets.map((widget) => (
              <tr className="border-t border-desk-line" key={widget.instanceId}>
                <td className="p-3">{widget.instanceId}</td>
                <td className="p-3">{widget.widgetType}</td>
                <td className="p-3">{widget.renderer}</td>
                <td className="p-3">{widget.enabled ? "Yes" : "No"}</td>
                <td className="p-3">{widget.interactionMode}</td>
                <td className="p-3">{widget.bounds.x}, {widget.bounds.y} {widget.bounds.width}x{widget.bounds.height}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function PageTitle({ title, subtitle }: { title: string; subtitle: string }) {
  return (
    <div className="mb-3">
      <h2 className="text-2xl font-bold tracking-normal">{title}</h2>
      <p className="mt-1 text-sm leading-6 text-desk-muted">{subtitle}</p>
    </div>
  );
}

function SectionHeader({ icon: Icon, title, subtitle }: { icon: IconType; title: string; subtitle: string }) {
  return (
    <div>
      <div className="mb-2 flex h-9 w-9 items-center justify-center rounded-lg bg-slate-100 text-desk-accent">
        <Icon size={18} />
      </div>
      <h2 className="text-lg font-bold">{title}</h2>
      <p className="mt-1 text-sm leading-6 text-desk-muted">{subtitle}</p>
    </div>
  );
}

function ActionButton({ children, disabled, danger, icon: Icon, onClick }: {
  children: React.ReactNode;
  disabled?: boolean;
  danger?: boolean;
  icon: IconType;
  onClick: () => void;
}) {
  return (
    <button
      className={`inline-flex min-h-9 items-center justify-center gap-2 rounded-lg border px-3 text-sm font-bold transition disabled:cursor-default disabled:border-slate-200 disabled:bg-slate-50 disabled:text-slate-400 ${
        danger
          ? "border-red-700 bg-red-700 text-white hover:bg-red-800"
          : "border-slate-300 bg-white text-desk-ink hover:border-slate-400 hover:bg-slate-50"
      }`}
      disabled={disabled}
      onClick={onClick}
    >
      <Icon size={16} />
      {children}
    </button>
  );
}

function Field({ label, value, onChange }: { label: string; value: number; onChange: (value: string) => void }) {
  return (
    <label className="grid gap-1 text-sm font-bold text-slate-700">
      {label}
      <input className="h-10 rounded-lg border border-slate-300 bg-white px-3 font-normal" value={value} type="number" onChange={(event) => onChange(event.target.value)} />
    </label>
  );
}

function Chip({ children, icon: Icon }: { children: React.ReactNode; icon: IconType }) {
  return (
    <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-700">
      <Icon size={13} />
      {children}
    </span>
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

type RunFn = <T>(action: () => Promise<T>, message: string) => Promise<void>;
type IconType = React.ComponentType<{ size?: number; className?: string; strokeWidth?: number }>;

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>
);
