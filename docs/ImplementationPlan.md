# Implementation plan

> Tracks progress against the milestones in [Specification.md](Specification.md) §10.
> Requirement IDs (QAM-xxx) and section numbers (§) refer to the specification.
> Update this file in the same pull request as the work it describes.

**Last updated:** 14 December 2026

## Status at a glance

| Phase | Status |
|---|---|
| 0 — Foundation | Mostly done: native interop spikes outstanding |
| 1 — Core popup | In progress: Core logic done, nothing wired into the app yet |
| 2 — Action management | Models and sorting done; everything else not started |
| 3 — Advanced activation | Not started |
| 4 — Settings and storage | Not started |
| 5 — Hardening and release | Release workflow exists; everything else not started |

**What the app does today:** it launches and shows a placeholder window with the text "Quick Action Menu".
It cannot load configuration, show actions, launch anything or open settings yet.

## Phase 0 — Foundation

Done:

- [x] Root `QuickActionMenu.slnx` with four source and four test projects (#1)
- [x] Shared build settings, central package management, pinned SDK, `.editorconfig` (#1)
- [x] GitHub Actions: `build.yml`, `test.yml`, `release.yml` (#1)
- [x] ADRs 0001 (WinUI 3) and 0002 (repository structure); `Architecture.md`; `AGENTS.md` (#1)
- [x] WinUI 3 shell: unpackaged, self-contained, per-monitor DPI V2 manifest (#1)
- [x] Core models: actions, groups, launch and icon settings, catalog and validator (#2)

Remaining:

- [ ] Native interop spikes, with results documented as ADRs (exit criteria):
  - [ ] Hidden window at startup; show/hide with `AppWindow`; excluded from taskbar and Alt+Tab (§5.2)
  - [ ] Foreground activation, keyboard focus and focus restoration on Escape (QAM-001)
  - [ ] Acrylic backdrop with opaque fallback (§5.2, §5.4.1)
  - [ ] Mixed-DPI placement on a second monitor (QAM-004)
  - [ ] `RegisterHotKey` and low-level hook feasibility, including double-tap Alt (§5.1)

## Phase 1 — Core popup

Done (Core logic, PR #2):

- [x] Group projection: current group vs All groups, tab hiding and restoration (QAM-010, QAM-017, §4.3)
- [x] Filter ranking: exact > prefix > substring > fuzzy (QAM-010)
- [x] Popup state: query, scope, Alt+1–9, Ctrl+Tab cycling, selection, reload handling (`PopupSession`)
- [x] Grid keyboard navigation (QAM-011)

Next up (makes the app usable with a hand-edited `actions.json`):

- [ ] **Configuration loading** (Infrastructure, pulled forward from phase 4): read `actions.json` and
      `settings.json` from `%LOCALAPPDATA%\QuickActionMenu\` (§6.2, §6.3); create a starter file on first run;
      report validation errors without crashing
- [ ] **Popup window** (App): tabs, filter box with All groups checkbox, `ItemsRepeater` grid, keyboard handling,
      Escape to close; driven by `PopupSession`
- [ ] **Launching** (Windows): application, file, folder, website and URI actions via `ProcessStartInfo` (§5.3);
      clear error on failure (QAM-005)

Then:

- [ ] Tray icon with left-click toggle and context menu; recovery after Explorer restarts (QAM-015, §5.5)
- [ ] Single instance via mutex and named pipe; second launch opens the popup (QAM-016, §5.5)
- [ ] Standard hotkeys via `RegisterHotKey`; no default trigger (QAM-002, §5.1)
- [ ] Pre-initialised hidden popup; dismiss on focus loss; placement on the pointer's monitor (QAM-001, QAM-004)
- [ ] System/Light/Dark theme with live system change detection (QAM-003, §5.4.1)
- [ ] Labels and placeholder icons (real icons arrive in phase 2)
- [ ] Exit criteria: popup works end to end with no compulsory trigger; ordinary app launch works

## Phase 2 — Action management

Done:

- [x] Action and icon settings models (QAM-006, QAM-007)
- [x] Natural sort and manual/ascending/descending ordering (QAM-009)

Remaining:

- [ ] Action editor: add, edit, duplicate, delete, enable/disable, test; restore original name (QAM-006)
- [ ] Group management: create, rename, delete with confirmation, reorder (QAM-017)
- [ ] Remaining action types: shortcut, packaged app (AUMID), PowerShell, batch, command; run as administrator (QAM-005)
- [ ] Icons: shell extraction, `icon-cache/` PNGs, in-memory cache, startup refresh, cache folder watcher (QAM-007, §5.4)
- [ ] Custom icon browser for EXE/DLL/ICO/images/folders (QAM-007, §14.4)
- [ ] Drag and drop: reorder, move between groups, add from Explorer (QAM-008)
- [ ] Fixed-cell layout with gaps (QAM-003, QAM-008)
- [ ] Exit criteria: user can create and rearrange all action types and restore manual ordering

## Phase 3 — Advanced activation

- [ ] Trigger matcher state machine in Core with `TimeProvider` tests: double tap, hold, mouse buttons, chords (QAM-002, §5.1)
- [ ] Low-level keyboard and mouse hooks (Windows)
- [ ] Trigger recorder, test, conflict and reserved-input warnings
- [ ] Application exclusions; pause triggers from the tray
- [ ] Exit criteria: gesture tests pass; suppression limitations documented; no stuck keys

## Phase 4 — Settings and storage

- [ ] Settings window with all sections, draft + Apply/Cancel, live preview (QAM-014)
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
