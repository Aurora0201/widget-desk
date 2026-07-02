# DataHub

DataHub is the single read-data runtime for WidgetDesk. Widgets do not collect data directly.

## Rule

Wrong:

```text
Clock creates its own timer
Weather widget fetches the weather API directly
Performance widget samples CPU directly
Web Widget fetches sensitive external data directly
```

Right:

```text
Widget subscribes to DataHub
DataHub starts or reuses a provider watcher
Provider returns DataSnapshot
DataHub broadcasts updates
Renderer updates UI
```

## Data Keys

Use namespace keys:

```text
time.now
time.date
calendar.month
calendar.events
weather.current
weather.forecast.daily
system.performance
system.cpu
system.memory
system.network
system.disk
system.battery
launcher.apps
launcher.favorites
media.current
```

Format:

```text
domain.resource.subresource
```

## DataSnapshot

Providers return snapshots, not bare values.

```text
DataSnapshot
  -> key
  -> value
  -> timestamp
  -> freshness
  -> source
  -> error
```

Freshness values:

- `Fresh`
- `Stale`
- `Loading`
- `Error`

This lets renderers display loading, error, and stale-cache states consistently.

## Subscription Model

```text
Renderer / ViewModel
  -> DataHub.Subscribe(key, parameters)
  -> SubscriptionGroup
  -> Provider watcher
```

Subscriptions with the same key and parameters are merged. Different parameters create different subscription groups.

## Refresh Policy

Default policies:

- `time.now`: 1 second or 1 minute depending on widget settings
- `system.performance`: 1 second
- `weather.current`: 30 minutes
- `calendar.month`: daily or manual
- `launcher.apps`: manual or event-driven

MVP needs interval refresh only. Low-power mode, visibility-based throttling, disk cache, and provider fallback come later.

## Provider Lifecycle

Providers should not run forever.

```text
first subscriber appears
  -> start watcher
last subscriber disappears
  -> delay
  -> stop watcher
```

Delayed stopping prevents churn during renderer reloads.

## Error Handling

Provider failures become `DataSnapshot.Error`; they should not crash renderers.

Common error codes:

- `NetworkUnavailable`
- `ProviderTimeout`
- `PermissionDenied`
- `InvalidParameters`
- `ProviderUnavailable`

Display mode should be quiet: show stale data or a small error mark. Edit mode can show details.

## DataHub And ActionService

DataHub reads. ActionService performs side effects.

Examples:

- `launcher.apps` belongs to DataHub.
- `launcher.open` belongs to ActionService.

This separation keeps permissions and failure modes simpler.

## MVP Scope

- ProviderRegistry
- `DataHub.Subscribe`
- `DataHub.GetLatest`
- MemoryCache
- interval refresh
- DataSnapshot
- TimeProvider
- MockPerformanceProvider
- MockWeatherProvider
- WebBridge `data.subscribe`
