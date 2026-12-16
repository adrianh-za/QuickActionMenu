# Architecture

> Status: skeleton. This document summarises the layering agreed in
> [Specification.md](Specification.md) §4 and will grow as implementation proceeds.
> Record significant decisions as ADRs in [decisions/](decisions/).

## Projects

| Project | TFM | Responsibility |
|---|---|---|
| `QuickActionMenu.Core` | `net10.0` | Pure domain logic with no WinUI/Win32 dependencies: immutable configuration snapshots, action registry, projection, filtering, sorting, grid navigation, trigger state machine and validators. |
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

## Core domain

| Namespace | Contents |
|---|---|
| `Core.Actions` | Immutable `ActionDefinition`, launch and icon settings (QAM-005/006/007). |
| `Core.Catalog` | `ActionCatalog` snapshot of the actions, `CatalogValidator` (§6.3 rules). |
| `Core.Sorting` | `NaturalStringComparer` and `ActionOrdering` for manual/ascending/descending arrangement (QAM-009). |
| `Core.Filtering` | `ActionMatcher`: exact > prefix > substring > fuzzy ranking over original and effective names and aliases (QAM-010). |
| `Core.Projection` | `ActionProjection` (pure catalog → visible items) and `PopupSession` (immutable popup state: query, selection). |
| `Core.Navigation` | `GridNavigator` row-major keyboard movement; Left/Right loop (QAM-011). |
| `Core.Placement` | `WindowPlacement`: main/last display, centred/last position, bounds fallback (QAM-004). |

Decisions:

- **Sort locale:** natural ordering compares text by upper-invariant UTF-16 code unit, not locale collation, so a
  shared configuration sorts identically on every machine. Accented letters sort after unaccented ones.
- **No enabled flag:** the per-action enabled state was withdrawn; every action is projected. Delete an action to
  remove it. The `enabled` member of earlier builds is ignored on load and removed on the next save.
- **Fuzzy matching** is a dynamic programme over (query character, name position) with word-boundary and contiguity
  bonuses and a capped gap penalty, so it runs in O(query × name). Matches scoring under two points per query
  character are rejected as unrelated.
- **No groups:** groups and tabs (QAM-017) were withdrawn; every action is in one grid. Group data written by
  earlier builds is ignored on load and removed on the next save.
- **Fixed-cell layout** (gaps between items) is not yet projected; it will arrive with drag/drop (milestone 2).

## Deployment baseline

- Windows 11, x64 initially (`TargetPlatformMinVersion` 10.0.22000.0).
- Unpackaged (`WindowsPackageType=None`), Windows App SDK self-contained, .NET self-contained. Debug builds are a
  multi-file folder; Release publish is a single compressed `QuickActionMenu.exe` (about 68 MB) that self-extracts its
  native libraries to `%TEMP%\.net\QuickActionMenu` on first run.
- References the `Microsoft.WindowsAppSDK.WinUI` component package rather than the `Microsoft.WindowsAppSDK`
  meta-package, which would also ship the unused AI, ML (ONNX Runtime, DirectML), Search and Widgets runtimes.
- Per-monitor DPI awareness V2 via `app.manifest`.

## Runtime configuration

The runtime configuration directory (`%LOCALAPPDATA%\QuickActionMenu\` or a user-selected root containing
`settings.json`, `actions.json`, `backups/`, `icons/` and `icon-cache/`) is entirely separate from this repository.
See specification §6.

| File | Location | Owner |
|---|---|---|
| `bootstrap.json` | Always `%LOCALAPPDATA%\QuickActionMenu\` | `ConfigurationLocation`: points at a custom configuration folder |
| `window-state.json` | Always local | `WindowStateStore`: last display, offset and size of the launcher |
| `actions.json`, `settings.json` | Configuration folder | `ConfigurationDocuments` |
| `backups/*.json` | Configuration folder | `ConfigurationBackups`: daily copy before the first change, newest 14 kept |

Start with Windows is a `HKCU\...\Run` value (`StartupRegistration`) that starts the app with `--background`.
