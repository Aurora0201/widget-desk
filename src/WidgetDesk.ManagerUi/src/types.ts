export type ManagerState = {
  runtime: {
    editMode: boolean;
    currentThemeId: string;
    currentThemeName: string;
    desktopWidgetCount: number;
    webWidgetCount: number;
    availableWidgetCount: number;
    dataStatus: string;
    configDirectory: string;
  };
  themePackages: ThemePackage[];
  packageTree: PackageTreeNode[];
  runningWidgets: RunningWidget[];
  desktopLayout: DesktopLayoutState;
  desktopWidgets: DesktopWidget[];
  widgetLibrary: WidgetCard[];
  developer: {
    configDirectory: string;
    nativePackageDiagnostics: NativePackageDiagnostic[];
    runningWidgets: DeveloperWidget[];
  };
};

export type PackageTreeNode = {
  packageId: string;
  packageName: string;
  description: string;
  categories: CategoryNode[];
};

export type CategoryNode = {
  categoryId: string;
  categoryName: string;
  widgets: WidgetDefinitionSummary[];
};

export type WidgetDefinitionSummary = {
  widgetType: string;
  name: string;
  description: string;
  defaultRenderer: string;
  implementationRef: string;
  defaultSizePresetId: string;
  defaultThemeId: string;
  sizePresets: SizePreset[];
  availableThemes: PackageTheme[];
  interactionLabel: string;
  permissions: string[];
};

export type SizePreset = {
  id: string;
  displayName: string;
  width: number;
  height: number;
  description: string;
};

export type Placement = {
  anchor: "TopLeft" | "TopRight" | "BottomLeft" | "BottomRight" | "Center";
  offsetX: number;
  offsetY: number;
};

export type DesktopLayoutState = {
  editMode: boolean;
  autoSaveState: "Idle" | "Pending" | "Saving" | "Error";
  lastSavedAt?: string;
};

export type ThemePackage = {
  packageId: string;
  packageName: string;
  description: string;
  widgetCount: number;
  themes: PackageTheme[];
};

export type PackageTheme = {
  themeId: string;
  name: string;
  description: string;
  accent: string;
  isCurrent: boolean;
  isPackageDefault: boolean;
};

export type DesktopWidget = {
  instanceId: string;
  widgetType: string;
  name: string;
  packageName: string;
  groupName: string;
  stateLabel: string;
  interactionLabel: string;
  lockLabel: string;
  sizeLabel: string;
  positionLabel: string;
  enabled: boolean;
  locked: boolean;
  renderer: string;
  interactionMode: string;
  bounds: { x: number; y: number; width: number; height: number };
  placement: Placement;
  selectedSizePresetId: string;
  selectedSizePresetName: string;
  availableSizePresets: SizePreset[];
  selectedThemeId: string;
  selectedThemeName: string;
  availableThemes: PackageTheme[];
  settings: Record<string, unknown>;
};

export type RunningWidget = DesktopWidget & {
  packageId: string;
  runtimeHealth: "Running" | "Disabled" | "MissingDefinition" | "Error";
};

export type WidgetCard = {
  widgetType: string;
  name: string;
  packageName: string;
  groupName: string;
  description: string;
  defaultRenderer: string;
  implementationRef: string;
  recommendedSize: string;
  defaultSizePresetId: string;
  sizePresets: SizePreset[];
  defaultThemeId: string;
  availableThemes: PackageTheme[];
  interactionLabel: string;
  permissions: string[];
};

export type DeveloperWidget = {
  instanceId: string;
  widgetType: string;
  renderer: string;
  implementationType: string;
  implementationRef: string;
  enabled: boolean;
  locked: boolean;
  interactionMode: string;
  bounds: { x: number; y: number; width: number; height: number };
};

export type NativePackageDiagnostic = {
  packageId: string;
  outcome: string;
  message: string;
  exceptionType: string;
  exceptionMessage: string;
};
