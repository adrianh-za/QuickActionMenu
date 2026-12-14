# 0002 — Repository and solution structure

- **Status:** Accepted
- **Date:** 2026-12-14

## Context

The project needs a predictable layout for Rider, the .NET CLI and CI, with production code separated
from tests and documentation.

## Decision

- `QuickActionMenu.slnx` lives in the repository root and includes all source and test projects.
- Production projects live in `src/`; matching test projects live in `tests/`.
- Living specification, architecture notes and ADRs live in `docs/`.
- `Directory.Build.props` centralises build settings, `Directory.Packages.props` centralises NuGet
  versions and `global.json` pins the .NET SDK (10.0.x, latest feature band) and the test runner
  (Microsoft.Testing.Platform).

See specification §4 "Repository and solution structure".

## Consequences

- Build and test commands run from the repository root against the `.slnx`.
- Package versions are changed in one place.
