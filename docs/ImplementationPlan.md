# Implementation plan

> Tracks progress against the milestones in [Specification.md](Specification.md) §10.
> Requirement IDs (QAM-xxx) and section numbers (§) refer to the specification.
> Update this file in the same pull request as the work it describes.

**Last updated:** 14 December 2026

## Status at a glance

| Phase | Status |
|---|---|
| 0 — Foundation | Mostly done: native interop spikes outstanding |
| 1 — Core popup | In progress: manual configuration, popup and basic launching implemented |
| 2 — Action management | Models and sorting done; everything else not started |
| 3 — Advanced activation | Not started |
| 4 — Settings and storage | Not started |
| 5 — Hardening and release | Release workflow exists; everything else not started |

**What the app does today:** running it directly opens the action grid. On first run it creates
`actions.json` and `settings.json` in `%LOCALAPPDATA%\QuickActionMenu`. Use the schema examples in
[Specification.md](Specification.md#6-configuration-schema-and-storage-proposed) to populate the
starter catalog, then reopen the app. Launch by clicking a tile or pressing Enter with a selection.
Escape closes the window. Configuration or launch errors appear in the popup.
The launcher presents one searchable grid of every enabled action. Open the gear menu for
**Settings** (also **Ctrl+,**) or **Add shortcut**; right-click empty grid space for **Add shortcut**, or right-click a tile
for its **Properties**.
**Save** updates `settings.json` and the running popup, then closes Settings. **Cancel** discards unsaved edits.
Settings and Shortcut properties are floating modal windows owned by the launcher.
Tap **Alt** twice (default) or press the shortcut recorded in Settings to bring the launcher to the front. Win
shortcuts work too: **Win+Win**, or a Win chord such as **Win+P**, is caught by a low-level hook that swallows the chord
key and stops Start opening. With Win+Win, a single Win tap opens Start after the 300 ms double-tap interval.
The launcher always minimises to the notification area: Escape and the minimise button hide it instead of exiting.
Clicking outside the launcher leaves it open, so items can be dragged in from other windows. Resize it from any edge or corner; tiles flow to fill the width.
The theme button beside the gear cycles Auto (follows Windows, including live changes), Light and Dark, and saves the
choice to `settings.json` (`appearance.theme`: `auto`, `light` or `dark`; default `auto`). Settings offers the same choice. Launching the app again brings the running instance to the front.
In manual order, drag tiles to rearrange them; drop files, folders, shortcuts or links on the grid to add them.

## Phase 0 — Foundation

Done:

- [x] Root `QuickActionMenu.slnx` with four source and four test projects (#1)
- [x] Shared build settings, central package management, pinned SDK, `.editorconfig` (#1)
- [x] GitHub Actions: `build.yml`, `test.yml`, `release.yml` (#1)
- [x] ADRs 0001 (WinUI 3) and 0002 (repository structure); `Architecture.md`; `AGENTS.md` (#1)
- [x] WinUI 3 shell: unpackaged, self-contained, per-monitor DPI V2 manifest (#1)
- [x] Core models: actions, launch and icon settings, catalog and validator (#2)

Remaining:

- [ ] Native interop spikes, with results documented as ADRs (exit criteria):
  - [ ] Hidden window at startup; show/hide with `AppWindow`; excluded from taskbar and Alt+Tab (§5.2)
  - [ ] Foreground activation, keyboard focus and focus restoration on Escape (QAM-001)
  - [ ] Acrylic backdrop with opaque fallback (§5.2, §5.4.1)
  - [ ] Mixed-DPI placement on a second monitor (QAM-004)
  - [ ] `RegisterHotKey` and low-level hook feasibility, including double-tap Alt (§5.1)

## Phase 1 — Core popup

Done (Core logic, PR #2):

- [x] Projection of every enabled action, filtered by the query (QAM-010, §4.3); groups (QAM-017) withdrawn
- [x] Filter ranking: exact > prefix > substring > fuzzy (QAM-010)
- [x] Popup state: query, selection, reload handling (`PopupSession`)
- [x] Grid keyboard navigation (QAM-011)

Done (makes the app usable with a hand-edited `actions.json`):

- [x] **Configuration loading** (Infrastructure, pulled forward from phase 4): read `actions.json` and
      `settings.json` from `%LOCALAPPDATA%\QuickActionMenu\` (§6.2, §6.3); create a starter file on first run;
      report validation errors without crashing
- [x] **Popup window** (App): filter box, resizable free-flowing `ItemsRepeater` grid, keyboard handling,
      Escape to close; driven by `PopupSession`
- [x] **Launching** (Windows): application, file, folder, website and URI actions via `ProcessStartInfo` (§5.3);
      clear error on failure (QAM-005)

This implementation uses actions schema v2 and settings schema v1. The popup reads sorting, filter,
icon size, theme and trigger settings. Relative file targets and working directories
resolve from the configuration folder. Application targets resolve to an explicit `.exe` path and
accept an array of arguments.

Then:

- [ ] Tray icon with left-click toggle and context menu; recovery after Explorer restarts (QAM-015, §5.5)
- [x] Single instance: a named per-session event; a second launch brings the running popup to the front (QAM-016, §5.5)
- [x] Standard hotkeys via `RegisterHotKey`, recorded in Settings; default Alt+Alt (see decisions) (QAM-002, §5.1)
- [x] Win triggers: Win+Win and Win chords through a low-level hook with Start-menu masking; recorded through a capture hook
  ([ADR 0003](decisions/0003-windows-key-triggers.md))
- [x] Ctrl+, opens Settings from the launcher
- [ ] Pre-initialised hidden popup; placement on the pointer's monitor (QAM-001, QAM-004). Dismiss on focus loss was
  tried and removed: it broke dragging new shortcuts in from other windows.
- [x] Auto/Light/Dark theme with live system change detection, saved in settings (QAM-003, §5.4.1)
- [ ] Labels and placeholder icons (real icons arrive in phase 2)
- [ ] Exit criteria: popup works end to end with no compulsory trigger; ordinary app launch works

## Phase 2 — Action management

Done:

- [x] Action and icon settings models (QAM-006, QAM-007)
- [x] Natural sort and manual/ascending/descending ordering (QAM-009)

Remaining:

- [ ] Action editor: add, edit, duplicate, delete, enable/disable, test; restore original name (QAM-006)
- [ ] Remaining action types: shortcut, packaged app (AUMID), PowerShell, batch, command; run as administrator (QAM-005)
- [ ] Icons: shell extraction, `icon-cache/` PNGs, in-memory cache, startup refresh, cache folder watcher (QAM-007, §5.4)
- [ ] Custom icon browser for EXE/DLL/ICO/images/folders (QAM-007, §14.4)
- [x] Drag and drop: reorder in manual mode (persists `manualOrder`), add from Explorer, desktop or browser links (QAM-008)
- [ ] Fixed-cell layout with gaps (QAM-003, QAM-008)
- [ ] Exit criteria: user can create and rearrange all action types and restore manual ordering

## Phase 3 — Advanced activation

- [x] Double-tap detector and trigger recorder in Core with `TimeProvider` tests (QAM-002, §5.1)
- [ ] Hold and mouse-button gestures
- [x] Pass-through low-level keyboard hook on a dedicated thread for double taps (Windows)
- [ ] Low-level mouse hook
- [x] Trigger recorder in Settings; registration failures reported in the popup
- [ ] Trigger test, multiple triggers, conflict and reserved-input warnings
- [ ] Application exclusions; pause triggers from the tray
- [ ] Exit criteria: gesture tests pass; suppression limitations documented; no stuck keys

## Phase 4 — Settings and storage

- [x] Popup Settings tool window with draft and Save/Cancel for the implemented appearance, activation, grid, sorting and search options (QAM-014)
- [ ] Remaining settings sections and appearance preview (QAM-014)
- [ ] `bootstrap.json`, custom configuration folder, portable mode, move/copy with rollback (QAM-012)
- [ ] `local-settings.json` machine overrides (QAM-013, §6.4)
- [ ] Atomic writes, schema migration, backups, last-known-good recovery (§6.5)
- [ ] External change detection, debounced reload, conflict handling (QAM-013)
- [ ] Import/export; warn before first run of imported executable targets
- [ ] Start with Windows via `HKCU\...\Run`, silent `--background` start (QAM-016)
- [ ] Exit criteria: shared configuration works on two PCs; silent startup and conflict recovery tested

## Phase 5 — Hardening and release

Done:

- [x] Release workflow producing a self-contained win-x64 zip with checksum (#1)

Remaining:

- [ ] Accessibility: screen reader names, focus order, high contrast, reduced motion (§8)
- [ ] Mixed-DPI and multi-monitor testing (QAM-004)
- [ ] Performance measurement against §8 targets
- [ ] Security review (§7)
- [ ] User documentation: install, uninstall, limitations, recovery
- [ ] Installer decision and code signing (§12)
- [ ] Exit criteria: release acceptance checklist (§11) passed

## Decisions made during implementation

Recorded in [Architecture.md](Architecture.md#core-domain):

- Natural sort uses invariant character codes, not locale collation (§12 "Sorting locale").
- Disabled actions are excluded from the popup.
- Configuration loading is pulled forward from phase 4 into phase 1 so the popup can show real actions.
- **Default trigger Alt+Alt (deviates from QAM-002).** By request, the starter configuration enables a double tap
  of Alt. Taps are detected without suppression, so the first tap may still activate the foreground app's menu bar.
  Clear the shortcut in Settings to run with no trigger.
- The single trigger is stored as text in `settings.json` (`activation.trigger`, for example `"Alt+Alt"` or
  `"Ctrl+Shift+K"`; empty disables it) until `local-settings.json` exists (§6.4).
- Double taps use Alt, Ctrl, Shift or Win. Win+Win and Win chords go through a low-level hook that keeps Start from
  opening ([ADR 0003](decisions/0003-windows-key-triggers.md)). Injected input is ignored.
- The launcher always minimises to the notification area. It does not hide on focus loss: that broke dragging new
  shortcuts in from other windows, so it was removed together with its `popup.hideOnFocusLoss` setting.
- Dragging tiles is available only in manual order with no active filter; automatic sorting never writes
  `manualOrder` (QAM-008, QAM-009).
