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
  LayoutGrid,
  Lock,
  Monitor,
  Paintbrush,
  Plus,
  RefreshCw,
  RotateCcw,
  Settings,
  Sparkles,
  Trash2,
  Unlock,
  Wrench
} from "lucide-react";
import { invokeManager } from "./bridge";
import type { ManagerState, RunningWidget, WidgetDefinitionSummary } from "./types";
import "./styles.css";

const pages = ["Overview", "Running Widgets", "Desktop Layout", "Widget Library", "Themes", "Developer"] as const;
type Page = (typeof pages)[number];
type IconType = React.ComponentType<{ size?: number; className?: string; strokeWidth?: number }>;
type RunFn = <T>(action: () => Promise<T>, message: string) => Promise<void>;

const pageIcons: Record<Page, IconType> = {
  Overview: Activity,
  "Running Widgets": Monitor,
  "Desktop Layout": LayoutGrid,
  "Widget Library": Grid3X3,
  Themes: Paintbrush,
  Developer: Bug
};

function App() {
  const [page, setPage] = useState<Page>("Overview");
  const [state, setState] = useState<ManagerState | null>(null);
  const [selectedInstanceId, setSelectedInstanceId] = useState<string | null>(null);
  const [selectedWidgetType, setSelectedWidgetType] = useState<string | null>(null);
  const [status, setStatus] = useState("");
  const [error, setError] = useState("");

  const runningWidgets = state?.runningWidgets ?? state?.desktopWidgets ?? [];
  const selectedInstance = runningWidgets.find((widget) => widget.instanceId === selectedInstanceId) ?? runningWidgets[0] ?? null;
  const selectedDefinition = useMemo(() => {
    const all = state?.packageTree.flatMap((pkg) => pkg.categories.flatMap((category) => category.widgets)) ?? [];
    return all.find((widget) => widget.widgetType === selectedWidgetType) ?? all[0] ?? null;
  }, [selectedWidgetType, state]);

  async function refresh(message = "") {
    try {
      setError("");
      const next = await invokeManager<ManagerState>("manager.getState");
      setState(next);
      if (message) setStatus(message);
      const nextRunning = next.runningWidgets ?? next.desktopWidgets;
      if (!selectedInstanceId && nextRunning[0]) setSelectedInstanceId(nextRunning[0].instanceId);
      const firstDefinition = next.packageTree?.[0]?.categories?.[0]?.widgets?.[0];
      if (!selectedWidgetType && firstDefinition) setSelectedWidgetType(firstDefinition.widgetType);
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
    <main className="min-h-screen bg-desk-bg text-desk-ink">
      <div className="mx-auto grid min-h-screen max-w-[1440px] grid-cols-[236px_minmax(0,1fr)]">
        <aside className="border-r border-desk-line bg-desk-panel px-4 py-5">
          <div className="mb-6 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-desk-accent text-white">
              <Sparkles size={20} />
            </div>
            <div>
              <h1 className="text-base font-bold">WidgetDesk</h1>
              <p className="text-xs font-semibold text-desk-muted">Manager</p>
            </div>
          </div>
          <nav className="grid gap-1">
            {pages.map((item) => {
              const Icon = pageIcons[item];
              return (
                <button
                  className={`flex h-10 items-center gap-2 rounded-lg px-3 text-sm font-bold transition ${
                    item === page ? "bg-slate-900 text-white" : "text-slate-600 hover:bg-slate-100 hover:text-desk-ink"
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
        </aside>

        <section className="min-w-0 px-7 py-6">
          <header className="mb-5 flex flex-wrap items-center justify-between gap-3">
            <div>
              <h2 className="text-2xl font-bold tracking-normal">{page}</h2>
              <p className="mt-1 text-sm leading-6 text-desk-muted">Package-first widget management with instance and layout controls kept separate.</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <ActionButton icon={RefreshCw} onClick={() => refresh("Manager refreshed.")}>Refresh</ActionButton>
              <ActionButton icon={FolderOpen} onClick={() => run(() => invokeManager("manager.openConfigFolder"), "Config folder opened.")}>Config</ActionButton>
            </div>
          </header>

          {status && <Banner tone="success">{status}</Banner>}
          {error && <Banner tone="error">{error}</Banner>}

          {page === "Overview" && <Overview state={state} run={run} />}
          {page === "Running Widgets" && <RunningWidgets widgets={runningWidgets as RunningWidget[]} selected={selectedInstance as RunningWidget | null} setSelectedId={setSelectedInstanceId} run={run} />}
          {page === "Desktop Layout" && <DesktopLayout state={state} run={run} />}
          {page === "Widget Library" && <WidgetLibrary state={state} selected={selectedDefinition} setSelectedWidgetType={setSelectedWidgetType} run={run} />}
          {page === "Themes" && <Themes state={state} run={run} />}
          {page === "Developer" && <Developer state={state} />}
        </section>
      </div>
    </main>
  );
}

function Overview({ state, run }: { state: ManagerState; run: RunFn }) {
  const metrics = [
    ["Running", state.runningWidgets?.length ?? state.desktopWidgets.length, Monitor],
    ["Packages", state.packageTree?.length ?? state.themePackages.length, Boxes],
    ["Library", state.runtime.availableWidgetCount, Grid3X3],
    ["Data", state.runtime.dataStatus, Activity]
  ] as const;

  return (
    <div className="grid gap-4">
      <div className="grid gap-3 md:grid-cols-4">
        {metrics.map(([label, value, Icon]) => (
          <section className="rounded-lg border border-desk-line bg-white p-4" key={label}>
            <Icon className="mb-3 text-desk-accent" size={18} />
            <strong className="block text-xl leading-6">{value}</strong>
            <span className="text-xs font-bold text-desk-muted">{label}</span>
          </section>
        ))}
      </div>
      <section className="rounded-lg border border-desk-line bg-white p-5">
        <SectionHeader icon={Boxes} title="Installed Skin Packages" subtitle="Packages own their widgets and themes. Browse definitions in the library; manage concrete instances in Running Widgets." />
        <PackageSummary state={state} run={run} />
      </section>
    </div>
  );
}

function PackageSummary({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <div className="mt-4 grid gap-3">
      {state.themePackages.map((pkg) => (
        <article className="rounded-lg border border-desk-line bg-slate-50 p-4" key={pkg.packageId}>
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div>
              <h3 className="text-base font-bold">{pkg.packageName}</h3>
              <p className="mt-1 text-sm leading-6 text-desk-muted">{pkg.description}</p>
            </div>
            <Chip icon={Boxes}>{pkg.widgetCount} widgets</Chip>
          </div>
          <div className="mt-3 flex flex-wrap gap-2">
            {pkg.themes.map((theme) => (
              <button
                className={`inline-flex h-9 items-center gap-2 rounded-lg border px-3 text-sm font-bold transition ${
                  theme.isCurrent ? "border-desk-accent bg-teal-50 text-desk-accent" : "border-desk-line bg-white hover:border-slate-400"
                }`}
                key={theme.themeId}
                onClick={() => run(() => invokeManager("manager.setPackageDefaultTheme", { packageId: pkg.packageId, themeId: theme.themeId }), `${theme.name} will be used for new ${pkg.packageName} instances.`)}
              >
                <i className="h-3 w-5 rounded-sm border border-black/10" style={{ background: theme.accent }} />
                {theme.name}
                {theme.isPackageDefault && <span className="text-xs text-desk-accent">Default</span>}
              </button>
            ))}
          </div>
        </article>
      ))}
    </div>
  );
}

function RunningWidgets({ widgets, selected, setSelectedId, run }: { widgets: RunningWidget[]; selected: RunningWidget | null; setSelectedId: (id: string) => void; run: RunFn }) {
  return (
    <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_380px]">
      <div className="grid gap-3">
        {widgets.map((widget) => (
          <button
            className={`rounded-lg border bg-white p-4 text-left transition ${
              selected?.instanceId === widget.instanceId ? "border-desk-accent bg-teal-50" : "border-desk-line hover:border-slate-400"
            }`}
            key={widget.instanceId}
            onClick={() => setSelectedId(widget.instanceId)}
          >
            <div className="flex items-start justify-between gap-3">
              <div>
                <h3 className="text-base font-bold">{widget.name}</h3>
                <p className="mt-1 text-sm text-desk-muted">{widget.packageName} / {widget.groupName}</p>
              </div>
              <ChevronRight className="text-slate-400" size={18} />
            </div>
            <div className="mt-3 flex flex-wrap gap-2">
              <Chip icon={Eye}>{widget.enabled ? "Visible" : "Hidden"}</Chip>
              <Chip icon={widget.locked ? Lock : Unlock}>{widget.locked ? "Locked" : "Unlocked"}</Chip>
              <Chip icon={LayoutGrid}>{widget.placement.anchor} + {widget.placement.offsetX}, {widget.placement.offsetY}</Chip>
              <Chip icon={Settings}>{widget.selectedSizePresetName}</Chip>
            </div>
          </button>
        ))}
      </div>
      <InstancePanel widget={selected} run={run} />
    </div>
  );
}

function InstancePanel({ widget, run }: { widget: RunningWidget | null; run: RunFn }) {
  const [settings, setSettings] = useState("{}");

  useEffect(() => {
    setSettings(JSON.stringify(widget?.settings ?? {}, null, 2));
  }, [widget]);

  if (!widget) {
    return <aside className="rounded-lg border border-desk-line bg-white p-5 text-sm font-semibold text-desk-muted">Select a running widget.</aside>;
  }

  return (
    <aside className="grid gap-4 rounded-lg border border-desk-line bg-white p-5">
      <SectionHeader icon={Settings} title="Instance Configuration" subtitle={widget.name} />
      <label className="flex items-center gap-2 text-sm font-bold text-slate-700">
        <input type="checkbox" checked={widget.enabled} onChange={(event) => run(() => invokeManager("manager.setWidgetEnabled", { instanceId: widget.instanceId, enabled: event.target.checked }), "Visibility updated.")} />
        Visible on desktop
      </label>
      <label className="grid gap-1 text-sm font-bold text-slate-700">
        Size preset
        <select className="h-10 rounded-lg border border-slate-300 bg-white px-3 font-normal" value={widget.selectedSizePresetId} onChange={(event) => run(() => invokeManager("manager.switchSizePreset", { instanceId: widget.instanceId, sizePresetId: event.target.value }), "Size preset updated.")}>
          {widget.availableSizePresets.map((preset) => (
            <option key={preset.id} value={preset.id}>{preset.displayName} ({preset.width}x{preset.height})</option>
          ))}
        </select>
      </label>
      <label className="grid gap-1 text-sm font-bold text-slate-700">
        Package theme
        <select className="h-10 rounded-lg border border-slate-300 bg-white px-3 font-normal" value={widget.selectedThemeId} onChange={(event) => run(() => invokeManager("manager.switchInstanceTheme", { instanceId: widget.instanceId, themeId: event.target.value }), "Instance theme updated.")}>
          {widget.availableThemes.map((theme) => (
            <option key={theme.themeId} value={theme.themeId}>{theme.name}{theme.isPackageDefault ? " (package default)" : ""}</option>
          ))}
        </select>
      </label>
      <div className="rounded-lg border border-desk-line bg-slate-50 p-3 text-sm">
        <div className="font-bold text-slate-700">Placement</div>
        <div className="mt-1 text-desk-muted">{widget.placement.anchor} + {widget.placement.offsetX}, {widget.placement.offsetY}</div>
      </div>
      <label className="grid gap-1 text-sm font-bold text-slate-700">
        Advanced settings JSON
        <textarea className="min-h-32 resize-y rounded-lg border border-slate-300 bg-white p-3 font-mono text-xs font-normal" value={settings} onChange={(event) => setSettings(event.target.value)} />
      </label>
      <ActionButton icon={Check} onClick={() => run(() => invokeManager("manager.updateWidgetSettings", { instanceId: widget.instanceId, settings: JSON.parse(settings) as Record<string, unknown> }), "Advanced settings applied.")}>Apply settings</ActionButton>
      <ActionButton danger icon={Trash2} onClick={() => run(() => invokeManager("manager.removeDesktopWidget", { instanceId: widget.instanceId }), "Widget removed.")}>Remove instance</ActionButton>
    </aside>
  );
}

function DesktopLayout({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <div className="grid gap-4 lg:grid-cols-3">
      <section className="rounded-lg border border-desk-line bg-white p-5 lg:col-span-2">
        <SectionHeader icon={LayoutGrid} title="Layout State" subtitle="Desktop placement is auto-saved. This page keeps only lightweight layout operations." />
        <div className="mt-4 grid gap-3 sm:grid-cols-3">
          <StatusTile label="Edit mode" value={state.desktopLayout.editMode ? "On" : "Off"} icon={state.desktopLayout.editMode ? Unlock : Lock} />
          <StatusTile label="Layout lock" value={state.desktopLayout.layoutLocked ? "Locked" : "Unlocked"} icon={Lock} />
          <StatusTile label="Auto-save" value={state.desktopLayout.autoSaveState} icon={RefreshCw} />
        </div>
      </section>
      <section className="rounded-lg border border-desk-line bg-white p-5">
        <SectionHeader icon={Wrench} title="Layout Actions" subtitle="No named profiles or complex schemes." />
        <div className="mt-4 grid gap-2">
          <ActionButton icon={Wrench} onClick={() => run(() => invokeManager("manager.toggleEditMode"), "Edit mode toggled.")}>Toggle edit mode</ActionButton>
          <ActionButton icon={RotateCcw} onClick={() => run(() => invokeManager("manager.resetDesktopPositions"), "Desktop positions reset.")}>Reset positions</ActionButton>
          <ActionButton icon={RefreshCw} onClick={() => run(() => invokeManager("manager.restoreDefaultLayout"), "Default layout restored.")}>Restore default</ActionButton>
          <ActionButton icon={RefreshCw} onClick={() => run(() => invokeManager("manager.reloadLayout"), "Layout reloaded.")}>Reload layout</ActionButton>
        </div>
      </section>
    </div>
  );
}

function WidgetLibrary({ state, selected, setSelectedWidgetType, run }: { state: ManagerState; selected: WidgetDefinitionSummary | null; setSelectedWidgetType: (widgetType: string) => void; run: RunFn }) {
  return (
    <div className="grid gap-5 xl:grid-cols-[320px_minmax(0,1fr)]">
      <aside className="rounded-lg border border-desk-line bg-white p-4">
        <SectionHeader icon={Grid3X3} title="Package Tree" subtitle="Package -> category -> widget definition." />
        <div className="mt-4 grid gap-4">
          {state.packageTree.map((pkg) => (
            <div key={pkg.packageId}>
              <h3 className="mb-2 flex items-center gap-2 text-sm font-bold"><Boxes size={15} /> {pkg.packageName}</h3>
              {pkg.categories.map((category) => (
                <div className="mb-3 ml-2 border-l border-desk-line pl-3" key={category.categoryId}>
                  <div className="mb-1 text-xs font-bold text-desk-muted">{category.categoryName}</div>
                  <div className="grid gap-1">
                    {category.widgets.map((widget) => (
                      <button className={`rounded-md px-2 py-2 text-left text-sm font-bold ${selected?.widgetType === widget.widgetType ? "bg-teal-50 text-desk-accent" : "hover:bg-slate-100"}`} key={widget.widgetType} onClick={() => setSelectedWidgetType(widget.widgetType)}>
                        {widget.name}
                      </button>
                    ))}
                  </div>
                </div>
              ))}
            </div>
          ))}
        </div>
      </aside>
      <DefinitionDetails definition={selected} run={run} />
    </div>
  );
}

function DefinitionDetails({ definition, run }: { definition: WidgetDefinitionSummary | null; run: RunFn }) {
  const [themeId, setThemeId] = useState("");

  useEffect(() => {
    setThemeId(definition?.defaultThemeId ?? definition?.availableThemes[0]?.themeId ?? "");
  }, [definition]);

  if (!definition) {
    return <section className="rounded-lg border border-desk-line bg-white p-5 text-sm font-semibold text-desk-muted">Select a widget definition.</section>;
  }

  return (
    <section className="rounded-lg border border-desk-line bg-white p-5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h3 className="text-xl font-bold">{definition.name}</h3>
          <p className="mt-2 max-w-2xl text-sm leading-6 text-desk-muted">{definition.description}</p>
        </div>
        <ActionButton icon={Plus} onClick={() => run(() => invokeManager("manager.addWidget", { widgetType: definition.widgetType, sizePresetId: definition.defaultSizePresetId, themeId }), `Added ${definition.name}.`)}>Add to desktop</ActionButton>
      </div>
      <div className="mt-5 grid gap-4 lg:grid-cols-2">
        <section className="rounded-lg border border-desk-line bg-slate-50 p-4">
          <h4 className="mb-3 text-sm font-bold">Size presets</h4>
          <div className="grid gap-2">
            {definition.sizePresets.map((preset) => (
              <div className="flex items-center justify-between rounded-md bg-white px-3 py-2 text-sm" key={preset.id}>
                <span className="font-bold">{preset.displayName}</span>
                <span className="text-desk-muted">{preset.width}x{preset.height}</span>
              </div>
            ))}
          </div>
        </section>
        <section className="rounded-lg border border-desk-line bg-slate-50 p-4">
          <h4 className="mb-3 text-sm font-bold">Theme before adding</h4>
          <label className="grid gap-1 text-sm font-bold text-slate-700">
            Package theme
            <select className="h-10 rounded-lg border border-slate-300 bg-white px-3 font-normal" value={themeId} onChange={(event) => setThemeId(event.target.value)}>
              {definition.availableThemes.map((theme) => (
                <option key={theme.themeId} value={theme.themeId}>{theme.name}{theme.isPackageDefault ? " (package default)" : ""}</option>
              ))}
            </select>
          </label>
          <p className="mt-2 text-sm leading-6 text-desk-muted">Only themes from this widget's package are available.</p>
        </section>
        <section className="rounded-lg border border-desk-line bg-slate-50 p-4">
          <h4 className="mb-3 text-sm font-bold">Definition details</h4>
          <InfoRow label="Widget type" value={definition.widgetType} />
          <InfoRow label="Interaction" value={definition.interactionLabel} />
          <InfoRow label="Permissions" value={definition.permissions.length ? definition.permissions.join(", ") : "None"} />
        </section>
      </div>
    </section>
  );
}

function Themes({ state, run }: { state: ManagerState; run: RunFn }) {
  return (
    <section className="rounded-lg border border-desk-line bg-white p-5">
      <SectionHeader icon={Paintbrush} title="Package Themes" subtitle="Themes are grouped by owning package. There is no global theme list." />
      <PackageSummary state={state} run={run} />
    </section>
  );
}

function Developer({ state }: { state: ManagerState }) {
  return (
    <section className="grid gap-4">
      <div className="rounded-lg border border-desk-line bg-white p-5">
        <SectionHeader icon={Bug} title="Developer Diagnostics" subtitle="Raw runtime details stay here, away from normal user flows." />
        <code className="mt-4 block break-all rounded-lg bg-slate-50 p-3 text-xs text-slate-700">{state.developer.configDirectory}</code>
      </div>
      <div className="overflow-hidden rounded-lg border border-desk-line bg-white">
        <table className="w-full border-collapse text-left text-sm">
          <thead className="bg-slate-50 text-slate-700">
            <tr><th className="p-3">InstanceId</th><th className="p-3">Type</th><th className="p-3">Renderer</th><th className="p-3">Enabled</th><th className="p-3">Interaction</th><th className="p-3">Raw bounds</th></tr>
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

function StatusTile({ label, value, icon: Icon }: { label: string; value: string | number; icon: IconType }) {
  return (
    <div className="rounded-lg border border-desk-line bg-slate-50 p-4">
      <Icon className="mb-3 text-desk-accent" size={18} />
      <strong className="block text-lg">{value}</strong>
      <span className="text-xs font-bold text-desk-muted">{label}</span>
    </div>
  );
}

function SectionHeader({ icon: Icon, title, subtitle }: { icon: IconType; title: string; subtitle: string }) {
  return (
    <div>
      <div className="mb-2 flex h-9 w-9 items-center justify-center rounded-lg bg-slate-100 text-desk-accent">
        <Icon size={18} />
      </div>
      <h3 className="text-lg font-bold">{title}</h3>
      <p className="mt-1 text-sm leading-6 text-desk-muted">{subtitle}</p>
    </div>
  );
}

function ActionButton({ children, disabled, danger, icon: Icon, onClick }: { children: React.ReactNode; disabled?: boolean; danger?: boolean; icon: IconType; onClick: () => void }) {
  return (
    <button
      className={`inline-flex min-h-9 items-center justify-center gap-2 rounded-lg border px-3 text-sm font-bold transition disabled:cursor-default disabled:border-slate-200 disabled:bg-slate-50 disabled:text-slate-400 ${
        danger ? "border-red-700 bg-red-700 text-white hover:bg-red-800" : "border-slate-300 bg-white text-desk-ink hover:border-slate-400 hover:bg-slate-50"
      }`}
      disabled={disabled}
      onClick={onClick}
    >
      <Icon size={16} />
      {children}
    </button>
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

function Banner({ children, tone }: { children: React.ReactNode; tone: "success" | "error" }) {
  return (
    <div className={`mb-3 rounded-lg border px-3 py-2 text-sm font-semibold ${tone === "success" ? "border-teal-200 bg-teal-50 text-teal-900" : "border-red-200 bg-red-50 text-red-900"}`}>
      {children}
    </div>
  );
}

function InfoRow({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 border-t border-desk-line py-2 text-sm first:border-t-0">
      <span className="font-bold text-slate-700">{label}</span>
      <span className="text-right text-desk-muted">{value}</span>
    </div>
  );
}

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>
);
