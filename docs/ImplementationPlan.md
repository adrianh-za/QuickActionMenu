# Implementation plan

> Tracks progress against the milestones in [Specification.md](Specification.md) §10.
> Requirement IDs (QAM-xxx) and section numbers (§) refer to the specification.
> Update this file in the same pull request as the work it describes.

**Last updated:** 15 December 2026

## Status at a glance

| Phase | Status |
|---|---|
| 0 — Foundation | Mostly done: native interop spikes outstanding |
| 1 — Core popup | Mostly done: tray, placement, background start; mixed-DPI testing outstanding |
| 2 — Action management | Add, edit, delete, drag and drop, icon refresh done; icon cache and remaining types outstanding |
| 3 — Advanced activation | Double taps and Win triggers done; mouse gestures, exclusions and pause outstanding |
| 4 — Settings and storage | Two-tab Settings, configuration folder, backups, import/export, start with Windows done; sync and migration outstanding |
| 5 — Hardening and release | Release workflow exists; everything else not started |

**What the app does today:** on first run it creates `actions.json` and `settings.json` in
`%LOCALAPPDATA%\QuickActionMenu`, with a File Explorer action, and registers itself to start with Windows. A sign-in start (`--background`) stays in
the notification area; a normal start shows the launcher.

- **Launcher:** one searchable grid of every action. Click a tile or press Enter to run it; by default the launcher then
  minimises to the notification area (Settings › Grid › *Minimise … after running an action*). Arrow keys move the
  selection; Left and Right loop through the items. Typing anywhere, including after clicking the background, goes to
  the filter. Escape and the minimise button hide the launcher to the notification area. It stays on top by default
  and can be resized from any edge. The footer shows keyboard hints (optional) and the global shortcut.
- **Menus:** the gear menu has **Add action**, **Settings** (**Ctrl+,**), **About** and **Exit**. Right-click empty grid
  space for **Add action** and **Sort by** (Manual, Name ascending, Name descending; the active one is checked; the
  choice is saved). Right-click a tile for **Open**, **Properties** and **Delete** (with confirmation). The tray menu
  has **Open Quick Action Menu**, **Add action**, **Settings**, **About** and **Exit**, drawn in the app's light or dark
  theme.
- **Action properties:** name, icon (default or custom, **Refresh icon**, refresh at start), type, target, arguments,
  working directory and window state. Drag tiles to rearrange them in manual order; drop files, folders, shortcuts or
  links on the grid to add them.
- **Settings** (resizable, two tabs, Save/Cancel): **Grid** — icon size, keyboard hints footer, sort order and name,
  filter box, fuzzy matching, minimise after running, **Refresh all default icons**. **App** — theme, global shortcut
  (default Alt+Alt; Win+Win and Win chords supported), double-tap delay, *Open on* (main display or last display), *Position* (centre
  or last position, falling back to the centre when it no longer fits), always on top, start with Windows,
  configuration folder (open, change with copy, use default), backups folder, import and export (`.zip`).
- **Storage:** before the first change of each day, `actions.json` and `settings.json` are copied to `backups/`
  (newest 14 kept). `bootstrap.json` (custom folder) and `window-state.json` (last position) always stay local.
- The theme button beside the gear cycles Auto (follows Windows, including live changes), Light and Dark. Launching the
  app again brings the running instance to the front. Dialogs have the app icon, share the launcher's background and
  have size limits where resizable.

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
- [x] Grid keyboard navigation (QAM-011); Left/Right loop through the items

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

- [x] Tray icon with context menu (Open, Add action, Settings, About, Exit) themed to match the app
  ([ADR 0004](decisions/0004-themed-tray-menu.md)); recovery after Explorer restarts (QAM-015, §5.5)
- [ ] Tray: left-click toggle, Pause triggers, Start with Windows check, Open configuration folder
- [x] Single instance: a named per-session event; a second launch brings the running popup to the front (QAM-016, §5.5)
- [x] Standard hotkeys via `RegisterHotKey`, recorded in Settings; default Alt+Alt (see decisions) (QAM-002, §5.1)
- [x] Win triggers: Win+Win and Win chords through a low-level hook with Start-menu masking; recorded through a capture hook
  ([ADR 0003](decisions/0003-windows-key-triggers.md))
- [x] Ctrl+, opens Settings from the launcher
- [x] Window placement: main or last display, centre or last position with bounds fallback, remembered size, always on
  top (QAM-004); Core `WindowPlacement` with tests
- [x] Hidden start: `--background` creates the tray icon and trigger without showing the launcher (QAM-001, QAM-016)
- [ ] Placement on the pointer's monitor (QAM-004). Dismiss on focus loss was tried and removed: it broke dragging new
  actions in from other windows.
- [x] Auto/Light/Dark theme with live system change detection, saved in settings (QAM-003, §5.4.1)
- [ ] Labels and placeholder icons (real icons arrive in phase 2)
- [ ] Exit criteria: popup works end to end with no compulsory trigger; ordinary app launch works

## Phase 2 — Action management

Done:

- [x] Action and icon settings models (QAM-006, QAM-007)
- [x] Natural sort and manual/ascending/descending ordering (QAM-009)

Remaining:

- [x] Action editor: add, edit, delete (tile menu, with confirmation), restore original name (QAM-006)
- [x] Per-action enabled flag withdrawn; `enabled` from earlier builds is dropped on save (QAM-006)
- [x] Terminology: "action" throughout the UI and code (`ActionTile`, `ActionPropertiesWindow`)
- [ ] Action editor: duplicate and test (QAM-006)
- [ ] Remaining action types: shortcut, packaged app (AUMID), PowerShell, batch, command; run as administrator (QAM-005)
- [x] Manual icon refresh: Refresh icon (Action properties) and Refresh all default icons (Settings) (QAM-007)
- [ ] Icons: `icon-cache/` PNGs, startup refresh, cache folder watcher (QAM-007, §5.4)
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
- [x] Settings split into Grid and App tabs; footer, minimise after launch, always on top and placement options (QAM-014)
- [x] About window: version, large icon, links to GitHub releases, source and issues, licence and runtime
- [ ] Remaining settings sections and appearance preview (QAM-014)
- [x] `bootstrap.json` and custom configuration folder with copy or use-existing (QAM-012)
- [ ] Portable mode; rollback when a move fails part-way (QAM-012)
- [ ] `local-settings.json` machine overrides (QAM-013, §6.4)
- [x] Daily backups in `backups/` (newest 14 per document) and snapshots before import or folder change (§6.5)
- [ ] Schema migration, last-known-good recovery, restore from a backup in the UI (§6.5)
- [ ] External change detection, debounced reload, conflict handling (QAM-013)
- [x] Import/export of `actions.json` and `settings.json` as a validated `.zip`
- [ ] Include icon assets in exports; warn before first run of imported executable targets
- [x] Start with Windows via `HKCU\...\Run` (default on), silent `--background` start (QAM-016)
- [ ] Exit criteria: shared configuration works on two PCs; silent startup and conflict recovery tested

## Phase 5 — Hardening and release

Done:

- [x] Release workflow producing a self-contained win-x64 zip with checksum (#1)
- [x] Version shown in About: `VersionPrefix` in `Directory.Build.props` for local builds, the tag for releases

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
- The per-action enabled flag was withdrawn: every action is shown, and unwanted actions are deleted.
- Configuration loading is pulled forward from phase 4 into phase 1 so the popup can show real actions.
- **Default trigger Alt+Alt (deviates from QAM-002).** By request, the starter configuration enables a double tap
  of Alt. Taps are detected without suppression, so the first tap may still activate the foreground app's menu bar.
  Clear the shortcut in Settings to run with no trigger.
- **Starter action:** first run is detected by `actions.json` being missing, not by a separate flag, so deleting the
  file starts again from the starter. The new file holds one *File Explorer* action (`%WINDIR%\explorer.exe`, so it
  works from a shared folder on any PC). An existing file, even an empty one, is never changed.
- The single trigger is stored as text in `settings.json` (`activation.trigger`, for example `"Alt+Alt"` or
  `"Ctrl+Shift+K"`; empty disables it) until `local-settings.json` exists (§6.4).
- **Double-tap delay** (`activation.doubleTapIntervalMs`, default 300): the longest gap between the two taps and the
  longest each tap may be held. Limited to 100–1000 ms: shorter is hard to tap deliberately, longer turns two separate
  presses into a trigger and holds back Start for Win+Win. Out-of-range values in the file, including negative ones, are
  limited on load; Settings will not save them.
- **Pasted targets:** one pair of surrounding double quotes (Explorer's *Copy as path*) is removed from the target,
  working directory and custom icon fields. A target is a single path, not a command line; text with further quotes
  inside is left for validation to reject.
- Double taps use Alt, Ctrl, Shift or Win. Win+Win and Win chords go through a low-level hook that keeps Start from
  opening ([ADR 0003](decisions/0003-windows-key-triggers.md)). Injected input is ignored. A swallowed Win release is
  replaced only when its injection succeeds; otherwise the real release passes, so Win can never stick down.
- **Trigger limits:** a registered trigger swallows its keys in every app, so chords that would take over typing or
  well-known shortcuts are refused: keys other than F13–F24 need Ctrl, Alt or Win (Shift alone still types), and common
  shortcuts such as Ctrl+C/V/X/Z/A/S, Ctrl+Tab, Alt+Tab and Alt+F4 are reserved. The recorder says why it ignored one.
  A trigger that could not be registered is retried every 30 s; a hook-based trigger is reinstalled when the launcher is
  opened from the notification area, because Windows silently removes a hook that once timed out.
- **Changes made outside the app:** saves check the document's revision. When it changed (a hand edit, or a sync from
  another PC), the launcher loads the latest version and asks for the change again; Settings and Action properties keep
  what is shown, and saving again applies it over the latest version. The launcher also reloads when it is shown if
  either document changed on disk. Saves from the launcher run one at a time against the current revision.
- **Missing custom folder:** when the folder named by `bootstrap.json` is missing, the launcher reports it instead of
  creating empty starter documents there. Settings still opens to choose another folder or import, but cannot save.
- **Import** keeps the current `settings.json` when the export has none, refuses documents over 16 MB, and swaps the
  documents in only after both are staged beside their targets, putting the first back if the second fails.
- The launcher always minimises to the notification area. It does not hide on focus loss: that broke dragging new
  actions in from other windows, so it was removed together with its `popup.hideOnFocusLoss` setting.
- Dragging tiles is available only in manual order with no active filter; automatic sorting never writes
  `manualOrder` (QAM-008, QAM-009).
- **Window placement:** the remembered position is stored as an offset from its display's work area and is used
  only on that display: with *Main display + Last position*, a launcher last closed on another display opens centred on
  the main display. The remembered size keeps its device-independent size when
  the launcher opens on a display with a different scale. It is used only when the whole window fits; otherwise the
  window is centred on that display, or on the main display when the remembered display is gone. Stored per PC in
  `window-state.json`, never in a shared folder.
- **Settings stored:** `window.monitor`, `window.position`, `window.alwaysOnTop`, `window.showFooter`,
  `window.minimiseAfterLaunch` and `startup.startWithWindows`, all defaulting as listed in the specification §6.2.
  Missing settings take the same defaults as the starter file. Always on top is reapplied each time the launcher is
  shown, because the Windows App SDK presenter ignores the value while the window is hidden.
  Theme and sort changes made outside Settings (theme button, Sort by menu) share one save queue.
- **Start with Windows** keeps the `Run` value in step with the setting at every start in Release builds, refreshing a
  stale path after an upgrade. Debug builds change it only from Settings, so a development build never replaces the
  installed app's entry.
- **Backups:** one copy per document per day, taken before the first change, keeps a whole day's edits undoable
  without letting a burst of drags push older days out. Backup failures never block a save.
- **Dialog size limits** are enforced with `WM_GETMINMAXINFO` in DIPs scaled by the window's DPI, because the units of
  the Windows App SDK presenter limits are not documented.
- **Tray menu theme** uses undocumented `uxtheme` exports ([ADR 0004](decisions/0004-themed-tray-menu.md)).
