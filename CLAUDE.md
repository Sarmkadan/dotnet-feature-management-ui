# dotnet-feature-management-ui

Self-hosted web UI for Microsoft.FeatureManagement flags with real-time toggle.

## Commands

```bash
dotnet build                 # build solution
dotnet test                  # run xunit tests
dotnet pack src/dotnet-feature-management-ui -c Release   # produce NuGet package
```

## Architecture

- `src/dotnet-feature-management-ui/` - library, root namespace `FeatureManagement.Ui`
  - `IFeatureFlagStore` - persistence abstraction (read/write flag state)
  - `IFeatureFlagChangeNotifier` - pub/sub for flag changes (in-process + SignalR)
  - `IFeatureFlagManager` / `FeatureFlagManager` - application service used by the UI
  - `FeatureManagementUiOptions` - configuration (route prefix, auth policy, read-only, hidden flags)
  - `FeatureFlagDescriptor` - read model for a single flag
- `tests/dotnet-feature-management-ui.Tests/` - xunit tests

Data flow: UI -> `IFeatureFlagManager` -> `IFeatureFlagStore` (persist) -> `IFeatureFlagChangeNotifier` (broadcast).

## Conventions

- net9.0, `Nullable` enabled, `TreatWarningsAsErrors`, `LangVersion latest` (see `Directory.Build.props`)
- File-scoped namespaces, 4-space indent, braces always required (see `.editorconfig`)
- Every public type and member has XML doc comments (`GenerateDocumentationFile` is on)
- Async methods end in `Async` and accept a trailing `CancellationToken`
- Records for immutable read models, sealed classes by default
- Commit messages: Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`)
