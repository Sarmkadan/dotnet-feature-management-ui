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

## Installation

```bash
dotnet add package dotnet-feature-management-ui
```

Requires .NET 9.0 or later.

## Status

Early scaffold. Public API surface is defined; implementation is in progress.

## License

MIT - see [LICENSE](LICENSE).
