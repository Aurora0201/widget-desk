# Use Size Presets And Anchor Offset Layout

WidgetDesk widgets use author-defined size presets instead of arbitrary user-entered width and height, and widget placement is persisted as anchor plus offset. This keeps widget visuals within package author intent, gives users a simple preset switch in instance configuration, and lets desktop placements adapt better across resolution changes without introducing complex named layout profile management.

## Consequences

- `WidgetDefinition` owns `sizePresets` and `defaultSizePresetId`.
- `WidgetInstance` or its layout record owns `selectedSizePresetId` and `placement`.
- `layout.json` should persist `selectedSizePresetId` and `placement`, not normal user-editable width and height.
- WindowManager derives actual WPF window bounds from the selected size preset plus anchor/offset and the current work area.
- The Manager's Running Widgets page can switch presets and show placement.
- The Manager's Widget Library shows Widget Definition details, not instance configuration.
- Raw bounds are allowed only as transient runtime state, migration input, or Developer diagnostics.
