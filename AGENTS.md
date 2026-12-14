# AGENTS.md

Instructions for coding agents (and humans) working in this repository.

## Solution layout

- `QuickActionMenu.slnx` (repository root) contains every project. Keep it updated when adding projects or root files.
- `src/QuickActionMenu.Core` — `net10.0`, pure logic. No WinUI, Win32, P/Invoke or file-system I/O.
- `src/QuickActionMenu.Infrastructure` — `net10.0`, persistence and logging. References Core only.
- `src/QuickActionMenu.Windows` — Windows TFM, Win32 interop. References Core only.
- `src/QuickActionMenu.App` — WinUI 3 executable and composition root. Only project referencing the Windows App SDK.
- `tests/QuickActionMenu.<Project>.Tests` — xUnit v3 tests for the matching project. Production internals are visible to their test project.
- `docs/` — architecture notes and decision records (`docs/decisions/`).

## Commands (run from the repository root)

```powershell
dotnet build QuickActionMenu.slnx
dotnet test --solution QuickActionMenu.slnx
dotnet run --project src/QuickActionMenu.App
```

Build and tests must be green before finishing a change.

On Linux or macOS (for example a cloud agent), add `-p:EnableWindowsTargeting=true`. Core, Infrastructure and Windows
and their tests then build and run, but `QuickActionMenu.App` and its tests need Windows because the WinUI XAML compiler is a
Windows executable. CI on `windows-latest` is the check for those.

```bash
dotnet test --project tests/QuickActionMenu.Core.Tests/QuickActionMenu.Core.Tests.csproj -p:EnableWindowsTargeting=true
```

## Build conventions

- Shared settings live in `Directory.Build.props`; test-only settings in `tests/Directory.Build.props`.
- Package versions live only in `Directory.Packages.props` (central package management). Do not put `Version` on `PackageReference`.
- `global.json` pins the .NET 10 SDK and the Microsoft.Testing.Platform test runner.
- C# 14, nullable enabled, implicit usings, `TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`, code style enforced in build.
  Fix warnings rather than suppressing them; any suppression needs a justification comment.
- Windows TFM and minimum version come from `$(QamWindowsTargetFramework)` / `$(QamWindowsMinVersion)`.
- The repository uses SHA-1 git object hashes. Do not switch it to SHA-256: `actions/checkout@v4` and SourceLink do not support SHA-256 repositories.
- Follow `.editorconfig` (4-space C#/XAML, 2-space XML/JSON/YAML, LF line endings).
- Do not add packages without need; verify version and licence first.

## Coding guidelines

- Prefer immutable models. Use cancellation tokens for I/O.
- No disk, network, image decoding or blocking work on the UI thread or in input hooks.
- Use `TimeProvider` for timing logic so it can be tested with a fake clock.
- Introduce interfaces only at platform/storage boundaries; avoid speculative abstraction.
- Never log command arguments or other potentially secret configuration values.

## Testing

- Unit-test Core logic thoroughly.
- Test names: `Method_Scenario_ExpectedResult` (underscores permitted in test projects).
- Tests must not depend on real global input, the tray, or user configuration directories.

## CI and releases

- GitHub Actions workflows in `.github/workflows/`: `build.yml`, `test.yml` (push/PR to `main`) and `release.yml` (`v*.*.*` tags).
- Releases publish a self-contained win-x64 zip with a SHA-256 checksum.

## Git

- Do not commit build output, secrets, local IDE state or git-ignored agent/plan folders.
