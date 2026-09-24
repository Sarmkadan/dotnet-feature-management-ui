# Contributing

## Build

```bash
dotnet build
```

Warnings are errors. Fix them, do not suppress them.

## Test

```bash
dotnet test
```

New behaviour ships with tests in `tests/dotnet-feature-management-ui.Tests`.

## Pull requests

1. Branch from `main`: `feat/<topic>`, `fix/<topic>`.
2. Keep PRs small and single-purpose.
3. Follow `.editorconfig` (file-scoped namespaces, braces required, 4 spaces).
4. Public API needs XML doc comments.
5. Use Conventional Commits: `feat:`, `fix:`, `docs:`, `test:`, `chore:`.
6. `dotnet build` and `dotnet test` must pass before requesting review.
