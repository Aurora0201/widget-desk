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
  desktopWidgets: DesktopWidget[];
  widgetLibrary: WidgetCard[];
  developer: {
    configDirectory: string;
    runningWidgets: DeveloperWidget[];
  };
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
  settings: Record<string, unknown>;
};

export type WidgetCard = {
  widgetType: string;
  name: string;
  packageName: string;
  groupName: string;
  description: string;
  defaultRenderer: string;
  recommendedSize: string;
  interactionLabel: string;
  permissions: string[];
};

export type DeveloperWidget = {
  instanceId: string;
  widgetType: string;
  renderer: string;
  enabled: boolean;
  locked: boolean;
  interactionMode: string;
  bounds: { x: number; y: number; width: number; height: number };
};
