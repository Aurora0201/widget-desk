declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: unknown) => void;
        addEventListener: (type: "message", listener: (event: MessageEvent) => void) => void;
        removeEventListener: (type: "message", listener: (event: MessageEvent) => void) => void;
      };
    };
  }
}

type BridgeResponse<T> = {
  id: string;
  ok: boolean;
  result?: T;
  error?: { code: string; message: string };
};

let nextId = 1;
const pending = new Map<string, { resolve: (value: unknown) => void; reject: (reason: Error) => void }>();

window.chrome?.webview?.addEventListener("message", (event) => {
  const response = event.data as BridgeResponse<unknown>;
  const request = pending.get(response.id);
  if (!request) return;
  pending.delete(response.id);

  if (response.ok) {
    request.resolve(response.result);
    return;
  }

  request.reject(new Error(response.error?.message ?? "ManagerBridge request failed"));
});

export function invokeManager<T>(method: string, params: Record<string, unknown> = {}): Promise<T> {
  const webview = window.chrome?.webview;
  if (!webview) {
    return Promise.resolve(handlePreviewRequest(method, params) as T);
  }

  const id = `manager-${nextId++}`;
  webview.postMessage({ id, method, params });
  return new Promise<T>((resolve, reject) => {
    pending.set(id, {
      resolve: (value) => resolve(value as T),
      reject
    });
  });
}

function handlePreviewRequest(method: string, params: Record<string, unknown>) {
  if (method === "manager.switchPackageTheme") {
    previewThemeId = String(params.themeId ?? previewThemeId);
  }
  if (method === "manager.setPackageDefaultTheme") {
    previewThemeId = String(params.themeId ?? previewThemeId);
  }
  if (method === "manager.switchInstanceTheme") {
    previewInstanceThemeId = String(params.themeId ?? previewInstanceThemeId);
  }

  return previewState();
}

let previewThemeId = "macos-glass";
let previewInstanceThemeId = "macos-glass";

function previewState() {
  const sizePresets = [
    { id: "small", displayName: "Small", width: 262, height: 123, description: "Compact author preset." },
    { id: "medium", displayName: "Medium", width: 320, height: 150, description: "Default author preset." },
    { id: "large", displayName: "Large", width: 390, height: 183, description: "Expanded author preset." }
  ];
  const packageThemes = [
    { themeId: "macos-glass", name: "macOS Glass", description: "Translucent dark glass surface.", accent: "#7AA2FF", isCurrent: previewThemeId === "macos-glass", isPackageDefault: previewThemeId === "macos-glass" },
    { themeId: "minimal-solid", name: "Minimal Solid", description: "Quiet solid surface.", accent: "#116D6E", isCurrent: previewThemeId === "minimal-solid", isPackageDefault: previewThemeId === "minimal-solid" }
  ];
  const clock = {
    instanceId: "clock-main",
    widgetType: "core.clock",
    name: "Clock",
    packageId: "widgetdesk-core",
    packageName: "System Widgets",
    groupName: "Time And Date",
    stateLabel: "Visible",
    interactionLabel: "Click-through",
    lockLabel: "Unlocked",
    sizeLabel: "Medium (320x150)",
    positionLabel: "Top Left + 80, 80",
    enabled: true,
    locked: false,
    renderer: "wpf",
    implementationType: "Native",
    implementationRef: "builtin:WidgetDesk.ClockRenderer",
    interactionMode: "Passive",
    bounds: { x: 80, y: 80, width: 320, height: 150 },
    placement: { anchor: "TopLeft", offsetX: 80, offsetY: 80 },
    selectedSizePresetId: "medium",
    selectedSizePresetName: "Medium",
    availableSizePresets: sizePresets,
    selectedThemeId: previewInstanceThemeId,
    selectedThemeName: previewInstanceThemeId === "macos-glass" ? "macOS Glass" : "Minimal Solid",
    availableThemes: packageThemes,
    runtimeHealth: "Running",
    settings: {}
  };

  return {
    runtime: {
      editMode: false,
      currentThemeId: previewThemeId,
      currentThemeName: previewThemeId === "macos-glass" ? "macOS Glass" : "Minimal Solid",
      desktopWidgetCount: 5,
      webWidgetCount: 1,
      availableWidgetCount: 5,
      dataStatus: "Running",
      configDirectory: "%AppData%/WidgetDesk"
    },
    desktopLayout: {
      editMode: false,
      autoSaveState: "Idle",
      lastSavedAt: ""
    },
    packageTree: [
      {
        packageId: "widgetdesk-core",
        packageName: "System Widgets",
        description: "Built-in WidgetDesk skin package.",
        categories: [
          {
            categoryId: "time-date",
            categoryName: "Time And Date",
            widgets: [
              { widgetType: "core.clock", name: "Clock", description: "Show the current time on the desktop.", defaultRenderer: "native", implementationRef: "builtin:WidgetDesk.ClockRenderer", defaultSizePresetId: "medium", defaultThemeId: "macos-glass", sizePresets, availableThemes: packageThemes, interactionLabel: "Click-through", permissions: ["data.time.read"] },
              { widgetType: "core.calendar", name: "Calendar", description: "Show the current month calendar.", defaultRenderer: "native", implementationRef: "builtin:WidgetDesk.CalendarRenderer", defaultSizePresetId: "medium", defaultThemeId: "macos-glass", sizePresets, availableThemes: packageThemes, interactionLabel: "Clickable", permissions: [] }
            ]
          },
          {
            categoryId: "system-status",
            categoryName: "System Status",
            widgets: [
              { widgetType: "core.performance", name: "Performance", description: "Show lightweight system status.", defaultRenderer: "native", implementationRef: "builtin:WidgetDesk.PerformanceRenderer", defaultSizePresetId: "medium", defaultThemeId: "macos-glass", sizePresets, availableThemes: packageThemes, interactionLabel: "Click-through", permissions: ["data.performance.read"] }
            ]
          }
        ]
      }
    ],
    themePackages: [
      {
        packageId: "widgetdesk-core",
        packageName: "System Widgets",
        description: "Built-in WidgetDesk skin package for core desktop widgets.",
        widgetCount: 5,
        themes: packageThemes
      }
    ],
    runningWidgets: [clock],
    desktopWidgets: [clock],
    widgetLibrary: [],
    developer: {
      configDirectory: "%AppData%/WidgetDesk",
      nativePackageDiagnostics: [],
      runningWidgets: [clock]
    }
  };
}
