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
  Minus,
  Monitor,
  Paintbrush,
  Plus,
  RefreshCw,
  RotateCcw,
  Settings,
  Sparkles,
  Square,
  Trash2,
  Unlock,
  Wrench,
  X
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Card,
  CardAction,
  CardContent,
  CardDescription,
  CardFooter,
  CardHeader,
  CardTitle
} from "@/components/ui/card";
import { Separator } from "@/components/ui/separator";
import { Toaster } from "@/components/ui/sonner";
import { toast } from "sonner";
import { invokeManager } from "./bridge";
import type { ManagerState, RunningWidget, WidgetDefinitionSummary } from "./types";
import "./styles.css";

const pages = ["Overview", "Running Widgets", "Desktop Layout", "Widget Library", "Themes", "Developer"] as const;
type Page = (typeof pages)[number];
type IconType = React.ComponentType<{ size?: number; className?: string; strokeWidth?: number; "data-icon"?: "inline-start" | "inline-end" }>;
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

  const runningWidgets = state?.runningWidgets ?? state?.desktopWidgets ?? [];
  const selectedInstance = runningWidgets.find((widget) => widget.instanceId === selectedInstanceId) ?? runningWidgets[0] ?? null;
  const selectedDefinition = useMemo(() => {
    const all = state?.packageTree.flatMap((pkg) => pkg.categories.flatMap((category) => category.widgets)) ?? [];
    return all.find((widget) => widget.widgetType === selectedWidgetType) ?? all[0] ?? null;
  }, [selectedWidgetType, state]);

  async function loadState() {
    const next = await invokeManager<ManagerState>("manager.getState");
    setState(next);
    const nextRunning = next.runningWidgets ?? next.desktopWidgets;
    if (!selectedInstanceId && nextRunning[0]) setSelectedInstanceId(nextRunning[0].instanceId);
    const firstDefinition = next.packageTree?.[0]?.categories?.[0]?.widgets?.[0];
    if (!selectedWidgetType && firstDefinition) setSelectedWidgetType(firstDefinition.widgetType);
  }

  async function refresh(message = "") {
    try {
      await loadState();
      if (message) toast.success(message);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : String(err));
    }
  }

  async function run<T>(action: () => Promise<T>, message: string) {
    try {
      await action();
      await loadState();
      toast.success(message);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : String(err));
    }
  }

  useEffect(() => {
    void refresh();
  }, []);

  if (!state) {
    return (
      <>
        <Toaster position="bottom-right" richColors closeButton />
        <main className="flex min-h-screen items-center justify-center bg-desk-bg text-sm font-semibold text-desk-muted">
          Loading WidgetDesk Manager...
        </main>
      </>
    );
  }

  return (
    <main className="manager-shell flex h-screen flex-col overflow-hidden bg-desk-bg text-desk-ink">
      <Toaster position="bottom-right" richColors closeButton />
      <ResizeHandles />
      <DragBar />
      <div className="grid w-full flex-1 grid-cols-[236px_minmax(0,1fr)] overflow-hidden">
        <aside className="manager-scroll overflow-y-auto border-r border-desk-line bg-desk-panel px-4 py-5">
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

        <section className="flex min-w-0 flex-col overflow-hidden">
          <header className="flex shrink-0 flex-wrap items-center justify-between gap-3 border-b border-desk-line px-7 py-4">
            <div>
              <h2 className="text-2xl font-bold tracking-normal">{page}</h2>
              <p className="mt-1 text-sm leading-6 text-desk-muted">Package-first widget management with instance and layout controls kept separate.</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <ActionButton icon={RefreshCw} onClick={() => refresh("状态已刷新")}>Refresh</ActionButton>
              <ActionButton icon={FolderOpen} onClick={() => run(() => invokeManager("manager.openConfigFolder"), "已打开配置目录")}>Config</ActionButton>
            </div>
          </header>

          <div className="manager-scroll flex-1 overflow-y-auto px-7 py-5">
            {page === "Overview" && <Overview state={state} run={run} refresh={refresh} navigate={setPage} />}
            {page === "Running Widgets" && <RunningWidgets widgets={runningWidgets as RunningWidget[]} selected={selectedInstance as RunningWidget | null} setSelectedId={setSelectedInstanceId} run={run} />}
            {page === "Desktop Layout" && <DesktopLayout state={state} run={run} />}
            {page === "Widget Library" && <WidgetLibrary state={state} selected={selectedDefinition} setSelectedWidgetType={setSelectedWidgetType} run={run} />}
            {page === "Themes" && <Themes state={state} run={run} />}
            {page === "Developer" && <Developer state={state} />}
          </div>
        </section>
      </div>
    </main>
  );
}

function ResizeHandles() {
  const handles = [
    ["top", "manager-resize-edge manager-resize-top"],
    ["right", "manager-resize-edge manager-resize-right"],
    ["bottom", "manager-resize-edge manager-resize-bottom"],
    ["left", "manager-resize-edge manager-resize-left"],
    ["top-left", "manager-resize-corner manager-resize-top-left"],
    ["top-right", "manager-resize-corner manager-resize-top-right"],
    ["bottom-right", "manager-resize-corner manager-resize-bottom-right"],
    ["bottom-left", "manager-resize-corner manager-resize-bottom-left"]
  ] as const;

  return (
    <>
      {handles.map(([edge, className]) => (
        <div
          aria-hidden="true"
          className={className}
          key={edge}
          onMouseDown={(event) => {
            if (event.button !== 0) return;
            event.preventDefault();
            event.stopPropagation();
            void invokeManager("manager.resizeWindow", { edge });
          }}
        />
      ))}
    </>
  );
}

function DragBar() {
  return (
    <div className="flex h-11 shrink-0 items-center justify-between border-b border-desk-line bg-desk-panel pl-4 select-none">
      <div
        className="flex h-full flex-1 cursor-default items-center gap-2"
        onMouseDown={(event) => {
          if (event.button !== 0) return;
          event.preventDefault();
          void invokeManager("manager.dragWindow");
        }}
        onDoubleClick={() => void invokeManager("manager.toggleMaximizeWindow")}
      >
        <Sparkles size={16} className="text-desk-accent" />
        <span className="text-sm font-bold">WidgetDesk Manager</span>
      </div>
      <div className="flex h-full items-center gap-1 pr-2">
        <WindowBtn label="minimize" icon={Minus} onClick={() => void invokeManager("manager.minimizeWindow")} />
        <WindowBtn label="maximize" icon={Square} onClick={() => void invokeManager("manager.toggleMaximizeWindow")} />
        <WindowBtn label="close" icon={X} danger onClick={() => void invokeManager("manager.closeWindow")} />
      </div>
    </div>
  );
}

function WindowBtn({ label, icon: Icon, danger, onClick }: { label: string; icon: IconType; danger?: boolean; onClick: () => void }) {
  return (
    <button
      aria-label={label}
      className={`inline-flex h-8 w-10 items-center justify-center rounded-md text-desk-muted transition-colors ${
        danger
          ? "hover:bg-red-500 hover:text-white"
          : "hover:bg-black/[0.06] hover:text-desk-ink"
      }`}
      onClick={onClick}
      onMouseDown={(event) => event.stopPropagation()}
      type="button"
    >
      <Icon size={15} strokeWidth={2.25} />
    </button>
  );
}

function Overview({ state, run, refresh, navigate }: { state: ManagerState; run: RunFn; refresh: (message: string) => Promise<void>; navigate: (page: Page) => void }) {
  const runningWidgets = state.runningWidgets ?? state.desktopWidgets;
  const lockedCount = runningWidgets.filter((widget) => widget.locked).length;
  const errorCount = runningWidgets.filter((widget) => widget.runtimeHealth === "Error" || widget.stateLabel.toLowerCase().includes("error")).length;
  const metrics = [
    { label: "运行中组件", value: runningWidgets.length, detail: `全部正常 ${Math.max(0, runningWidgets.length - errorCount)} / 异常 ${errorCount}`, icon: Boxes, tone: "blue" as const },
    { label: "组件包", value: state.packageTree?.length ?? state.themePackages.length, detail: `${state.themePackages.length} 个已启用`, icon: FolderOpen, tone: "purple" as const },
    { label: "主题", value: state.themePackages.reduce((total, pkg) => total + pkg.themes.length, 0), detail: "正在使用包内主题", icon: Paintbrush, tone: "amber" as const },
    { label: "布局状态", value: lockedCount > 0 ? `${lockedCount} 已锁定` : "全部解锁", detail: `共 ${runningWidgets.length} 个组件 | 实例级锁定`, icon: Lock, tone: "green" as const },
    { label: "异常", value: errorCount, detail: errorCount > 0 ? "需要关注" : "全部正常", icon: Bug, tone: "red" as const }
  ] as const;
  const recentActivity = [
    ["添加了组件", runningWidgets[0]?.name ?? "Clock", "10:30", Plus],
    ["包默认主题", state.themePackages[0]?.themes.find((theme) => theme.isPackageDefault)?.name ?? state.runtime.currentThemeName, "09:45", Paintbrush],
    ["布局自动保存", state.desktopLayout.autoSaveState, "刚刚", LayoutGrid],
    ["数据状态", state.runtime.dataStatus, "持续", Activity]
  ] as const;

  return (
    <div className="flex flex-col gap-4">
      <Card>
        <CardHeader>
          <CardTitle>全局快捷操作</CardTitle>
          <CardDescription>快速了解当前桌面状态并进行常用操作</CardDescription>
          <CardAction className="flex flex-wrap gap-2">
            <Button onClick={() => { navigate("Widget Library"); toast.success("请在组件库中选择要添加的组件"); }}>
              <Plus data-icon="inline-start" />
              添加组件
            </Button>
            <Button variant="outline" onClick={() => navigate("Running Widgets")}>
              <Lock data-icon="inline-start" />
              管理组件锁定
            </Button>
            <Button variant="outline" onClick={() => run(() => invokeManager("manager.resetDesktopPositions"), "组件位置已恢复默认")}>
              <RotateCcw data-icon="inline-start" />
              恢复默认位置
            </Button>
            <Button variant="outline" onClick={() => { navigate("Widget Library"); toast.success("已打开组件库"); }}>
              <FolderOpen data-icon="inline-start" />
              打开组件库
            </Button>
          </CardAction>
        </CardHeader>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>当前桌面核心状态</CardTitle>
          <CardDescription>运行状态、组件包、主题、布局锁定与异常概览</CardDescription>
        </CardHeader>
        <CardContent>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
          {metrics.map((metric) => (
            <OverviewMetric key={metric.label} {...metric} />
          ))}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>涉及的组件包概览</CardTitle>
          <CardDescription>当前桌面正在使用的组件包、主题和实例状态</CardDescription>
        </CardHeader>
        <CardContent>
        <PackageSummary state={state} run={run} navigate={navigate} />
        </CardContent>
      </Card>

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1.1fr)_minmax(360px,0.9fr)]">
        <Card>
          <CardHeader>
            <CardTitle>最近活动</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-1">
            {recentActivity.map(([verb, target, time, Icon]) => (
              <div className="grid grid-cols-[auto_1fr_auto] items-center gap-3 rounded-md px-2 py-2" key={`${verb}-${target}`}>
                <Icon className="text-muted-foreground" size={16} />
                <div className="min-w-0 text-sm">
                  <span className="font-medium">{verb}</span>
                  <span className="text-muted-foreground"> · {target}</span>
                </div>
                <span className="text-xs text-muted-foreground">{time}</span>
              </div>
            ))}
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>快速开始</CardTitle>
            <CardDescription>常用组件与布局入口</CardDescription>
          </CardHeader>
          <CardContent className="grid gap-3 sm:grid-cols-2">
            <QuickStartButton icon={Monitor} label="添加时钟" description="快速添加数字时钟" onClick={() => run(() => invokeManager("manager.addWidget", { widgetType: "core.clock" }), "已添加时钟组件")} />
            <QuickStartButton icon={Activity} label="添加天气" description="快速添加天气组件" onClick={() => run(() => invokeManager("manager.addWidget", { widgetType: "core.weather" }), "已添加天气组件")} />
            <QuickStartButton icon={FolderOpen} label="打开组件包目录" description="查看或放置组件包文件" onClick={() => run(() => invokeManager("manager.openConfigFolder"), "已打开配置目录")} />
            <QuickStartButton icon={RotateCcw} label="恢复默认位置" description="重置组件到初始位置" onClick={() => run(() => invokeManager("manager.resetDesktopPositions"), "组件位置已恢复默认")} />
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

function PackageSummary({ state, run, navigate }: { state: ManagerState; run: RunFn; navigate?: (page: Page) => void }) {
  const runningWidgets = state.runningWidgets ?? state.desktopWidgets;
  return (
    <div className="grid gap-4 xl:grid-cols-3">
      {state.themePackages.map((pkg) => (
        <PackageOverviewCard key={pkg.packageId} packageId={pkg.packageId} packageName={pkg.packageName} description={pkg.description} themes={pkg.themes} widgetCount={pkg.widgetCount} widgets={runningWidgets.filter((widget) => widget.packageId === pkg.packageId || widget.packageName === pkg.packageName)} run={run} navigate={navigate} />
      ))}
    </div>
  );
}

function OverviewMetric({ detail, icon: Icon, label, value, tone }: { detail: string; icon: IconType; label: string; value: string | number; tone: "blue" | "purple" | "amber" | "green" | "red" }) {
  const toneClasses: Record<string, string> = {
    blue: "bg-blue-50 text-blue-600",
    purple: "bg-purple-50 text-purple-600",
    amber: "bg-amber-50 text-amber-600",
    green: "bg-emerald-50 text-emerald-600",
    red: "bg-red-50 text-red-600"
  };
  return (
    <div className="flex flex-col gap-3 rounded-xl border border-border bg-card p-4">
      <div className={`flex size-10 items-center justify-center rounded-lg ${toneClasses[tone]}`}>
        <Icon size={18} />
      </div>
      <div>
        <div className="text-2xl font-bold leading-none">{value}</div>
        <div className="mt-1.5 text-sm font-semibold">{label}</div>
        <div className="mt-0.5 truncate text-xs text-muted-foreground">{detail}</div>
      </div>
    </div>
  );
}

function PackageOverviewCard({ description, packageId, packageName, run, themes, widgetCount, widgets, navigate }: {
  description: string;
  packageId: string;
  packageName: string;
  run: RunFn;
  themes: ManagerState["themePackages"][number]["themes"];
  widgetCount: number;
  widgets: RunningWidget[];
  navigate?: (page: Page) => void;
}) {
  const defaultTheme = themes.find((theme) => theme.isPackageDefault) ?? themes[0];
  const locked = widgets.filter((widget) => widget.locked).length;
  const errors = widgets.filter((widget) => widget.runtimeHealth === "Error").length;

  return (
    <Card>
      <CardHeader>
        <div className="flex items-start gap-3">
          <div className="flex size-12 items-center justify-center rounded-xl bg-primary text-primary-foreground">
            <Boxes size={22} />
          </div>
          <div className="min-w-0">
            <CardTitle className="truncate">{packageName}</CardTitle>
            <CardDescription className="mt-1 truncate">{description}</CardDescription>
          </div>
        </div>
        <CardAction>
          <Badge variant="secondary">已启用</Badge>
        </CardAction>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        <div className="flex items-center gap-2 text-sm">
          <span className="text-muted-foreground">主题：</span>
          <i className="block size-3 rounded-full" style={{ background: defaultTheme?.accent ?? "#116d6e" }} />
          <span className="font-medium">{defaultTheme?.name ?? "Default"}</span>
        </div>
        <div className="flex flex-col gap-2">
          <div className="text-sm font-medium">已启用组件（{widgets.length}）</div>
          {(widgets.length ? widgets : []).slice(0, 3).map((widget) => (
            <div className="flex items-center justify-between rounded-md border border-border bg-background px-3 py-2 text-sm" key={widget.instanceId}>
              <span className="truncate">{widget.name}</span>
              <span className="text-xs text-muted-foreground">{widget.selectedThemeName}</span>
            </div>
          ))}
          {widgets.length === 0 && (
            <div className="rounded-md border border-border bg-background px-3 py-2 text-sm text-muted-foreground">暂无运行实例</div>
          )}
        </div>
        <Separator />
        <div className="grid grid-cols-3 gap-2 text-sm">
          <StatCell label="实例总数" value={widgets.length || widgetCount} />
          <StatCell label="锁定状态" value={`${locked} / ${widgets.length || widgetCount}`} />
          <StatCell label="状态" value={errors ? `${errors} 异常` : "正常"} />
        </div>
      </CardContent>
      <CardFooter className="gap-2">
        <Button variant="outline" size="sm" onClick={() => { navigate?.("Widget Library"); toast.success("已打开组件库"); }}>
          <FolderOpen data-icon="inline-start" />
          查看包详情
        </Button>
        {(() => {
          const current = themes.find(t => t.isPackageDefault) ?? themes[0];
          const next = themes.find(t => t.themeId !== current?.themeId);
          if (!next) return null;
          return (
            <Button variant="outline" size="sm" onClick={() => run(() => invokeManager("manager.setPackageDefaultTheme", { packageId, themeId: next.themeId }), `已将 ${packageName} 默认主题切换为 ${next.name}`)}>
              <Paintbrush data-icon="inline-start" />
              切换主题
            </Button>
          );
        })()}
      </CardFooter>
    </Card>
  );
}

function StatCell({ label, value }: { label: string; value: string | number }) {
  return (
    <div>
      <div className="font-medium">{value}</div>
      <div className="mt-1 text-xs text-muted-foreground">{label}</div>
    </div>
  );
}

function QuickStartButton({ description, icon: Icon, label, onClick }: { description: string; icon: IconType; label: string; onClick: () => void }) {
  return (
    <Button className="h-auto justify-start gap-3 px-3 py-3 text-left" variant="secondary" onClick={onClick}>
      <span className="flex size-10 items-center justify-center rounded-lg bg-background">
        <Icon data-icon="inline-start" />
      </span>
      <span className="min-w-0">
        <span className="block font-medium">{label}</span>
        <span className="block truncate text-xs text-muted-foreground">{description}</span>
      </span>
    </Button>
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
        <div className="mt-4 grid gap-3 sm:grid-cols-2">
          <StatusTile label="Edit mode" value={state.desktopLayout.editMode ? "On" : "Off"} icon={state.desktopLayout.editMode ? Unlock : Lock} />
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
            <tr>
              <th className="p-3">Package</th>
              <th className="p-3">Outcome</th>
              <th className="p-3">Message</th>
              <th className="p-3">Exception</th>
            </tr>
          </thead>
          <tbody>
            {state.developer.nativePackageDiagnostics.length === 0 && (
              <tr className="border-t border-desk-line">
                <td className="p-3 text-desk-muted" colSpan={4}>No native package load diagnostics.</td>
              </tr>
            )}
            {state.developer.nativePackageDiagnostics.map((diagnostic, index) => (
              <tr className="border-t border-desk-line" key={`${diagnostic.packageId}-${diagnostic.outcome}-${index}`}>
                <td className="p-3">{diagnostic.packageId}</td>
                <td className="p-3">{diagnostic.outcome}</td>
                <td className="p-3">{diagnostic.message}</td>
                <td className="p-3">{diagnostic.exceptionType || "-"}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="overflow-hidden rounded-lg border border-desk-line bg-white">
        <table className="w-full border-collapse text-left text-sm">
          <thead className="bg-slate-50 text-slate-700">
            <tr><th className="p-3">InstanceId</th><th className="p-3">Type</th><th className="p-3">Implementation</th><th className="p-3">Renderer</th><th className="p-3">Impl.Ref</th><th className="p-3">Enabled</th><th className="p-3">Interaction</th><th className="p-3">Raw bounds</th></tr>
          </thead>
          <tbody>
            {state.developer.runningWidgets.map((widget) => (
              <tr className="border-t border-desk-line" key={widget.instanceId}>
                <td className="p-3">{widget.instanceId}</td>
                <td className="p-3">{widget.widgetType}</td>
                <td className="p-3">{widget.implementationType}</td>
                <td className="p-3">{widget.renderer}</td>
                <td className="p-3 font-mono text-xs">{widget.implementationRef || "-"}</td>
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
