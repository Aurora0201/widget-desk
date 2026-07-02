# Split Configuration By Responsibility

WidgetDesk stores application settings, layout, widget instance settings, plugin state, and theme overrides in separate files. This avoids one large config file, makes hot reload diffs more precise, and keeps user edits easier to understand.
