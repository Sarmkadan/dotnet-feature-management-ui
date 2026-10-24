# dotnet-feature-management-ui

Self-hosted web UI for Microsoft.FeatureManagement flags with real-time toggle.

Drop it into any ASP.NET Core app, point it at your flag store, and get a management page
where operators can see every feature flag and flip it without a redeploy. Changes are
pushed to all connected browsers (and in-process subscribers) immediately.

## Features

- Lists all `Microsoft.FeatureManagement` flags with current state, description and audit info
- One-click enable / disable / toggle with optimistic UI
- Real-time propagation of changes via SignalR
- Pluggable storage (`IFeatureFlagStore`): appsettings, SQL, Azure App Configuration, custom
- Optional read-only mode and authorization policy gating
- Hidden-feature list for flags that must never be touched from the UI

## Quick start

```csharp
using FeatureManagement.Ui;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFeatureManagement();
builder.Services.AddFeatureManagementUi(options =>
{
    options.RoutePrefix = "/admin/flags";
    options.AuthorizationPolicy = "FeatureAdmins";
    options.HiddenFeatures.Add("KillSwitch");
});

var app = builder.Build();

app.MapFeatureManagementUi();

app.Run();
```

Then open `https://localhost:5001/admin/flags`.

## Custom storage

Implement `IFeatureFlagStore` to back the UI with your own persistence. `GetAllAsync` returns every known flag,
and `GetAsync` returns the flag with the given name or `null` if no such flag exists; it must not throw for unknown
names. `SetAsync(name, enabled, modifiedBy, ct)` must durably persist the new state and the audit fields:
it stores `LastModifiedUtc` (the time of the change, in UTC) and `ModifiedBy` (the identity passed in, which may be
`null`). Both fields must be returned on subsequent reads, because they surface in `FeatureFlagDescriptor` and are
shown next to each flag in the UI.

```csharp
using System.Data.Common;
using FeatureManagement.Ui;

public sealed class SqlFeatureFlagStore : IFeatureFlagStore
{
    private const string Columns = "Name, Enabled, Description, LastModifiedUtc, ModifiedBy";

    private readonly IFlagDb _db;

    public SqlFeatureFlagStore(IFlagDb db) => _db = db;

    public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _db.QueryAsync($"SELECT {Columns} FROM FeatureFlags ORDER BY Name", Map, cancellationToken);

    public async Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FeatureFlagDescriptor> rows = await _db.QueryAsync(
            $"SELECT {Columns} FROM FeatureFlags WHERE Name = @name", Map, cancellationToken, ("@name", name));

        return rows.FirstOrDefault();
    }

    public async Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        int updated = await _db.ExecuteAsync(
            "UPDATE FeatureFlags SET Enabled = @enabled, LastModifiedUtc = @now, ModifiedBy = @by WHERE Name = @name",
            cancellationToken, ("@name", name), ("@enabled", enabled), ("@now", now), ("@by", modifiedBy));

        if (updated == 0)
        {
            await _db.ExecuteAsync(
                "INSERT INTO FeatureFlags (Name, Enabled, LastModifiedUtc, ModifiedBy) VALUES (@name, @enabled, @now, @by)",
                cancellationToken, ("@name", name), ("@enabled", enabled), ("@now", now), ("@by", modifiedBy));
        }
    }

    private static FeatureFlagDescriptor Map(DbDataReader row) => new(
        row.GetString(0),
        row.GetBoolean(1),
        row.IsDBNull(2) ? null : row.GetString(2),
        row.IsDBNull(3) ? null : row.GetFieldValue<DateTimeOffset>(3),
        row.IsDBNull(4) ? null : row.GetString(4));
}

// Minimal stand-in for your data access layer (Dapper, EF Core, raw ADO.NET, ...).
public interface IFlagDb
{
    Task<IReadOnlyList<T>> QueryAsync<T>(string sql, Func<DbDataReader, T> map, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters);

    Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters);
}
```

Register the store before calling `AddFeatureManagementUi`, so the UI resolves your implementation:

```csharp
builder.Services.AddSingleton<IFeatureFlagStore, SqlFeatureFlagStore>();
builder.Services.AddFeatureManagementUi(options => options.RoutePrefix = "/admin/flags");
```

The library ships with these stores:

- `InMemoryFeatureFlagStore` - thread-safe, process-local store for tests, samples and single-instance hosts; state is lost on restart.
- `JsonFileFeatureFlagStore` - persists flags to a JSON file, replacing it atomically on each write.
- `CachingFeatureFlagStore` - decorator that caches `GetAllAsync` for a fixed time-to-live and invalidates the cache on `SetAsync`.

### Wrapping a store with caching

Wrap any store in `CachingFeatureFlagStore` to avoid hitting the backing store on every page load:

```csharp
IFeatureFlagStore inner = new SqlFeatureFlagStore(db);
builder.Services.AddSingleton<IFeatureFlagStore>(new CachingFeatureFlagStore(inner, TimeSpan.FromSeconds(30)));
```

The cache is process-local. Changes made directly to the inner store, bypassing the decorator, become visible only
after the TTL elapses or when `Invalidate()` is called.

## Reacting to flag changes

Every successful `IFeatureFlagManager.SetAsync` or `ToggleAsync` publishes a `FeatureFlagChanged` record after the store
commit. In-process subscribers receive the same event through `IFeatureFlagChangeNotifier`. The SignalR transport for
connected browsers is not implemented yet (see [Status](#status)). The record carries `Name`, `Enabled` (the new state),
`ModifiedBy` (may be `null`) and `TimestampUtc`.

Resolve `IFeatureFlagChangeNotifier` in a hosted service and subscribe through the `Changed` event. Keep the handler in a
field so `StopAsync` can remove the same delegate instance; an inline lambda cannot be unsubscribed.

```csharp
using FeatureManagement.Ui;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class FlagChangeLogger : IHostedService
{
    private readonly IFeatureFlagChangeNotifier _notifier;
    private readonly Func<FeatureFlagChanged, Task> _onChanged;

    public FlagChangeLogger(IFeatureFlagChangeNotifier notifier, ILogger<FlagChangeLogger> logger)
    {
        _notifier = notifier;
        _onChanged = change =>
        {
            logger.LogInformation(
                "Flag {Name} set to {Enabled} by {ModifiedBy} at {TimestampUtc}",
                change.Name, change.Enabled, change.ModifiedBy ?? "unknown", change.TimestampUtc);

            return Task.CompletedTask;
        };
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _notifier.Changed += _onChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _notifier.Changed -= _onChanged;
        return Task.CompletedTask;
    }
}
```

Register it with `builder.Services.AddHostedService<FlagChangeLogger>();`.

`FeatureFlagChangeNotifierExtensions` offers a shorter form that returns an `IDisposable`. Disposing it unsubscribes:

```csharp
using var subscription = notifier.Subscribe(change => logger.LogInformation("Flag {Name} is now {Enabled}", change.Name, change.Enabled));

// Only changes to one flag. The handler must return a Task.
using var checkoutSubscription = notifier.Subscribe("Checkout.V2", change =>
{
    logger.LogWarning("Checkout.V2 changed by {ModifiedBy}", change.ModifiedBy ?? "unknown");
    return Task.CompletedTask;
});
```

### Audit trail

`InMemoryFeatureFlagAuditLog` records every change published by a notifier. Attach it once; disposing the returned
`IDisposable` detaches it. History is bounded by the capacity you pass in, and it is lost when the process exits.

```csharp
var auditLog = new InMemoryFeatureFlagAuditLog();
using IDisposable attachment = auditLog.Attach(notifier);

// Later, for example from an admin endpoint. Newest first.
IReadOnlyList<FeatureFlagChanged> history = await auditLog.GetHistoryAsync("Checkout.V2");
```

### Testing

Build the real `FeatureFlagManager` on in-memory collaborators. Tests then go through the same store-then-publish path
as production code:

```csharp
var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Checkout.V2", Enabled: false)]);
var notifier = new InProcessFeatureFlagChangeNotifier();
var manager = new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions());

var received = new List<FeatureFlagChanged>();
using var subscription = notifier.Subscribe(change => received.Add(change));

await manager.ToggleAsync("Checkout.V2", modifiedBy: "test-user");

Assert.Single(received);
```

When a test does not care about events, pass `NullFeatureFlagChangeNotifier.Instance` instead of the in-process notifier.

## Installation

```bash
dotnet add package dotnet-feature-management-ui
```

Requires .NET 9.0 or later.

## Status

The core library is implemented:

- Contracts: `IFeatureFlagStore`, `IFeatureFlagManager`, `IFeatureFlagChangeNotifier`, `IFeatureFlagAuditLog`
- `FeatureFlagManager`: list, set and toggle, with name validation and read-only and hidden-flag guards
- Stores: `InMemoryFeatureFlagStore`, `JsonFileFeatureFlagStore`, `CachingFeatureFlagStore`
- Notifiers: `InProcessFeatureFlagChangeNotifier`, `CompositeFeatureFlagChangeNotifier`, `NullFeatureFlagChangeNotifier`
- `FeatureFlagChangeNotifierExtensions` (`Subscribe` overloads) and `InMemoryFeatureFlagAuditLog`
- `FeatureFlagStatistics` and `GetStatisticsAsync`
- `FeatureManagementUiOptions` and `FeatureFlagDescriptor`

Not implemented yet:

- SignalR transport, so connected browsers do not receive live updates
- The ASP.NET Core UI: the `AddFeatureManagementUi` and `MapFeatureManagementUi` calls in Quick start do not exist yet

## License

MIT - see [LICENSE](LICENSE).
