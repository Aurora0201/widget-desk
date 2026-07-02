using System.Diagnostics;
using System.Windows.Threading;

namespace WidgetDesk.App;

public interface IDataProvider
{
    string Id { get; }
    IReadOnlyCollection<string> Keys { get; }
    TimeSpan DefaultRefreshInterval { get; }
    Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken);
}

public interface IDataSubscription : IDisposable
{
    string Key { get; }
}

public sealed class DataHub : IDisposable
{
    private readonly Dictionary<string, IDataProvider> _providersByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SubscriptionGroup> _groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DataSnapshot> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<Action> _post;

    public DataHub(Dispatcher dispatcher)
        : this(action => _ = dispatcher.BeginInvoke(action))
    {
    }

    public DataHub(Action<Action> post)
    {
        _post = post;
    }

    public void RegisterProvider(IDataProvider provider)
    {
        foreach (var key in provider.Keys)
        {
            _providersByKey[key] = provider;
        }
    }

    public IDataSubscription Subscribe(string key, JsonObject parameters, Action<DataSnapshot> onSnapshot)
    {
        if (!_providersByKey.TryGetValue(key, out var provider))
        {
            var error = new DataSnapshot(key, null, DateTimeOffset.Now, DataFreshness.Error, "DataHub", "ProviderUnavailable");
            _post(() => onSnapshot(error));
            return new EmptySubscription(key);
        }

        var groupKey = CreateGroupKey(key, parameters);
        if (!_groups.TryGetValue(groupKey, out var group))
        {
            group = new SubscriptionGroup(provider, key, parameters, _post, snapshot =>
            {
                _cache[key] = snapshot;
            });
            _groups[groupKey] = group;
        }

        return group.Add(onSnapshot, () =>
        {
            if (group.Count == 0)
            {
                group.Dispose();
                _groups.Remove(groupKey);
            }
        });
    }

    public DataSnapshot? GetLatest(string key) =>
        _cache.TryGetValue(key, out var snapshot) ? snapshot : null;

    private static string CreateGroupKey(string key, JsonObject parameters)
    {
        var parameterText = string.Join("&", parameters.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={pair.Value}"));
        return $"{key}?{parameterText}";
    }

    public void Dispose()
    {
        foreach (var group in _groups.Values)
        {
            group.Dispose();
        }

        _groups.Clear();
    }

    private sealed class SubscriptionGroup : IDisposable
    {
        private readonly IDataProvider _provider;
        private readonly string _key;
        private readonly JsonObject _parameters;
        private readonly Action<Action> _post;
        private readonly Action<DataSnapshot> _onCache;
        private readonly List<Action<DataSnapshot>> _subscribers = [];
        private readonly CancellationTokenSource _cts = new();
        private readonly object _gate = new();
        private bool _started;
        private DataSnapshot? _latest;

        public SubscriptionGroup(IDataProvider provider, string key, JsonObject parameters, Action<Action> post, Action<DataSnapshot> onCache)
        {
            _provider = provider;
            _key = key;
            _parameters = parameters;
            _post = post;
            _onCache = onCache;
        }

        public int Count
        {
            get
            {
                lock (_gate)
                {
                    return _subscribers.Count;
                }
            }
        }

        public IDataSubscription Add(Action<DataSnapshot> subscriber, Action onEmpty)
        {
            DataSnapshot? latest;
            lock (_gate)
            {
                _subscribers.Add(subscriber);
                latest = _latest;
                if (!_started)
                {
                    _started = true;
                    _ = RunAsync();
                }
            }

            if (latest is not null)
            {
                _post(() => subscriber(latest));
            }

            return new DataSubscription(_key, () =>
            {
                lock (_gate)
                {
                    _subscribers.Remove(subscriber);
                }

                onEmpty();
            });
        }

        private async Task RunAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                DataSnapshot snapshot;
                try
                {
                    snapshot = await _provider.ReadAsync(_key, _parameters, _cts.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    snapshot = new DataSnapshot(_key, null, DateTimeOffset.Now, DataFreshness.Error, _provider.Id, ex.GetType().Name);
                }

                _onCache(snapshot);
                List<Action<DataSnapshot>> subscribers;
                lock (_gate)
                {
                    _latest = snapshot;
                    subscribers = [.. _subscribers];
                }

                foreach (var subscriber in subscribers)
                {
                    _post(() => subscriber(snapshot));
                }

                try
                {
                    await Task.Delay(_provider.DefaultRefreshInterval, _cts.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
        }
    }

    private sealed class DataSubscription(string key, Action dispose) : IDataSubscription
    {
        private bool _disposed;
        public string Key { get; } = key;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            dispose();
        }
    }

    private sealed class EmptySubscription(string key) : IDataSubscription
    {
        public string Key { get; } = key;
        public void Dispose()
        {
        }
    }
}

public sealed class TimeProvider : IDataProvider
{
    public string Id => "core.time";
    public IReadOnlyCollection<string> Keys { get; } = ["time.now", "time.date"];
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromSeconds(1);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.Now;
        object value = key.Equals("time.date", StringComparison.OrdinalIgnoreCase)
            ? new { date = now.Date, dayName = now.ToString("dddd") }
            : new { time = now.ToString("HH:mm:ss"), hourMinute = now.ToString("HH:mm"), timestamp = now };

        return Task.FromResult(new DataSnapshot(key, value, now, DataFreshness.Fresh, Id));
    }
}

public sealed class MockPerformanceProvider : IDataProvider
{
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly Random _random = new();

    public string Id => "core.performance";
    public IReadOnlyCollection<string> Keys { get; } = ["system.performance", "system.cpu", "system.memory"];
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromSeconds(1);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        _process.Refresh();
        var value = new
        {
            cpu = _random.Next(8, 42),
            memoryMb = Math.Round(_process.WorkingSet64 / 1024d / 1024d, 1),
            network = $"{_random.Next(1, 18)} MB/s",
            disk = $"{_random.Next(2, 40)}%"
        };

        return Task.FromResult(new DataSnapshot(key, value, DateTimeOffset.Now, DataFreshness.Fresh, Id));
    }
}

public sealed class MockWeatherProvider : IDataProvider
{
    private readonly Random _random = new();
    private readonly string[] _conditions = ["Cloudy", "Light Rain", "Clear", "Breezy"];

    public string Id => "core.weather";
    public IReadOnlyCollection<string> Keys { get; } = ["weather.current"];
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromMinutes(30);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        var location = parameters.GetString("location", "Shanghai");
        var value = new
        {
            location,
            temperature = _random.Next(21, 32),
            condition = _conditions[_random.Next(_conditions.Length)],
            humidity = _random.Next(45, 82)
        };

        return Task.FromResult(new DataSnapshot(key, value, DateTimeOffset.Now, DataFreshness.Fresh, Id));
    }
}

public sealed class CalendarProvider : IDataProvider
{
    public string Id => "core.calendar";
    public IReadOnlyCollection<string> Keys { get; } = ["calendar.month", "calendar.events"];
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromHours(12);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var value = new
        {
            month = today.ToString("MMMM yyyy"),
            today = today.Day,
            firstDay = new DateTime(today.Year, today.Month, 1).DayOfWeek.ToString()
        };

        return Task.FromResult(new DataSnapshot(key, value, DateTimeOffset.Now, DataFreshness.Fresh, Id));
    }
}

public sealed class LauncherProvider : IDataProvider
{
    public string Id => "core.launcher";
    public IReadOnlyCollection<string> Keys { get; } = ["launcher.apps", "launcher.favorites"];
    public TimeSpan DefaultRefreshInterval => TimeSpan.FromMinutes(10);

    public Task<DataSnapshot> ReadAsync(string key, JsonObject parameters, CancellationToken cancellationToken)
    {
        object value = new[]
        {
            new { id = "notepad", name = "Notepad" },
            new { id = "calc", name = "Calculator" },
            new { id = "explorer", name = "Explorer" }
        };

        return Task.FromResult(new DataSnapshot(key, value, DateTimeOffset.Now, DataFreshness.Fresh, Id));
    }
}
