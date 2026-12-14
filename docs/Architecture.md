# Architecture

> Status: skeleton. This document summarises the layering agreed in
> [Specification.md](Specification.md) §4 and will grow as implementation proceeds.
> Record significant decisions as ADRs in [decisions/](decisions/).

## Projects

| Project | TFM | Responsibility |
|---|---|---|
| `QuickActionMenu.Core` | `net10.0` | Pure domain logic with no WinUI/Win32 dependencies: immutable configuration snapshots, action registry, group projection, filtering, sorting, grid navigation, trigger state machine and validators. |
| `QuickActionMenu.Infrastructure` | `net10.0` | JSON serialisation (System.Text.Json), schema migrations, atomic file store, conflict handling, icon asset persistence, backups and logging. |
| `QuickActionMenu.Windows` | `net10.0-windows10.0.26100.0` | Win32 interop: P/Invoke and `SafeHandle` lifetimes, hotkeys and low-level hooks, monitors/DPI, shell launching, icon extraction, tray, startup registration and single-instance IPC. |
| `QuickActionMenu.App` | `net10.0-windows10.0.26100.0` | WinUI 3 executable (`QuickActionMenu.exe`): views, MVVM view models, popup lifecycle controller, settings workflows, dispatcher coordination and DI composition root. |

Each production project has a matching xUnit v3 test project under `tests/`.

## Dependency rules

```text
App ──► Core
 ├────► Infrastructure ──► Core
 └────► Windows ─────────► Core
```

- `Core` references nothing else in the solution and must stay free of WinUI, Win32 and file-system concerns.
- `Infrastructure` and `Windows` depend only on `Core`; they do not reference each other.
- `App` is the only composition root and the only project referencing the Windows App SDK.
- Introduce interfaces only at meaningful platform/storage boundaries (spec §4.1, §4.2).

## Deployment baseline

- Windows 11, x64 initially (`TargetPlatformMinVersion` 10.0.22000.0).
- Unpackaged (`WindowsPackageType=None`), Windows App SDK self-contained, .NET self-contained folder publish.
- Per-monitor DPI awareness V2 via `app.manifest`.

## Runtime configuration

The runtime configuration directory (`%LOCALAPPDATA%\QuickActionMenu\` or a user-selected root containing
`settings.json`, `actions.json`, `icons/` and `icon-cache/`) is entirely separate from this repository.
See specification §6.
