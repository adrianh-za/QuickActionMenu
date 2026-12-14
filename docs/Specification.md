# Quick Action Menu (QAM)

**Living functional and technical specification**  
**Version:** 0.2.0 · **Date:** 14 December 2026 · **Status:** Draft  
**Tagline:** Anything, a shortcut away.

## 1. Purpose and scope

Quick Action Menu is a lightweight Windows utility that displays a customisable floating grid of user-defined actions above the current desktop when summoned by a configurable global keyboard or mouse trigger. An action may open an application, file, folder, website, URI, script or command. It is not restricted to application launching.

The menu should appear instantly, stay out of the way when not needed, and support both mouse and keyboard operation. Configuration is local, portable and optionally shared through a user-selected cloud-synchronised folder.

### Specification conventions

- **Agreed:** Features explicitly requested or accepted in the design discussions.
- **Proposed:** Suggested behaviour, defaults or technical implementation; subject to revision.
- **Future:** Enhancements not required for the first stable release.
- Requirement IDs are stable references for implementation, tests and subsequent revisions.
- This specification is the baseline for the implemented solution skeleton (projects, tests and CI); later revisions track implementation.

## 2. Project identity and technology

| Item | Proposed value |
|---|---|
| Product | Quick Action Menu |
| Short name | QAM |
| Repository / root namespace | `QuickActionMenu` |
| Solution (Agreed) | `QuickActionMenu/QuickActionMenu.slnx` (repository root) |
| Executable | `QuickActionMenu.exe` |
| Target OS | Windows 11, x64 initially; ARM64 considered later |
| Runtime | .NET 10 LTS |
| Language | C# 14 |
| UI (Agreed) | WinUI 3 with the stable Windows App SDK; native Fluent Design |
| Architecture | MVVM; dependency injection; separated core/platform/UI layers |
| Configuration | Human-readable JSON using System.Text.Json |
| Development | JetBrains Rider; .NET CLI; GitHub |
| Distribution | Self-contained folder distribution; installer and portable package |

**Agreed UI decision:** Use WinUI 3, not WPF. Native Fluent controls, theme resources and supported system backdrops are preferred. Validate warm activation, focus, tray integration, mixed DPI and deployment early; prototype results inform implementation, not an automatic change of framework. No Electron, WebView2, account, telemetry, proprietary cloud service or background network connection is required.

## 3. Functional requirements

### QAM-001 — Popup lifecycle (Agreed)

- Stay hidden until activated; show above ordinary application windows without minimising them. Reuse a pre-initialised window and in-memory action metadata; display immediately with available icons or fixed-size placeholders, without waiting for icon I/O or decoding.
- Open from any configured global trigger or the tray icon.
- Display manually configured action icons in a grid, organised into user-defined groups with tabs.
- Execute an action with a single click or Enter; close the popup after selection.
- Escape cancels immediately without executing anything.
- Repeat the activation trigger to toggle the popup closed (proposed configurable behaviour).
- Dismiss on outside click or focus loss, except when an owned dialog, context menu or drag operation requires focus.
- Return focus to the previously active window on cancellation where Windows permits it; do not steal focus after launching another application.
- Closing the popup or settings window must not terminate the background process.
- No persistent taskbar button for the popup or background process; settings may have a normal taskbar button (proposed).
- Do not promise overlay over the secure desktop, exclusive full-screen applications or every elevated/protected window.

### QAM-002 — Global activation triggers (Agreed)

- No compulsory or preselected global shortcut. On first run, invite the user to configure a trigger; tray access remains available even with none configured.
- Multiple independently enabled triggers may coexist.
- Support conventional key combinations, single keys, double-tap sequences, mouse buttons (left/right/middle/X1/X2), double mouse clicks, combinations of modifiers and mouse buttons, and press-and-hold gestures.
- Examples: Ctrl+Alt+Space, F12, Alt → Alt, Ctrl → Ctrl, Win → Win, Tab → Tab, Mouse 4, double middle click, Ctrl+Mouse 5.
- Distinguish left/right Ctrl, Alt, Shift and Win when requested; allow either side.
- Configurable double-tap interval and hold duration; proposed initial values 300 ms and 500 ms respectively, not activation defaults.
- Record a trigger directly from input, display a readable representation, test it before saving, enable/disable/delete it, and warn about duplicate/conflicting/reserved inputs.
- Ignore auto-repeat when detecting distinct presses. Reset sequences on unrelated input, timeout or modifier combination.
- Optional input consumption/suppression, with explicit warnings when the trigger has normal application behaviour.
- Preserve existing Windows combinations and application shortcuts where technically possible. Double Ctrl must not be assumed safe because JetBrains uses it.
- Optional application exclusions (process executable identity, not merely window title); configurable pause for all triggers via tray.
- Do not require elevation for ordinary operation. Secure desktop and integrity-level restrictions are accepted limitations.

**Input conflict policy (Proposed):** pass ordinary input through by default. For a double-tap trigger, the first tap may already have affected the underlying program. Suppressing the first tap requires buffering/replay or another specialised interception strategy and can delay normal input. Offer such behaviour only where implemented and tested. Plain Win may open Start; Alt may activate menus; Tab changes focus; Right Alt may be AltGr. Do not claim transparent suppression of all gestures. Warn about primary mouse button suppression and provide a safe recovery path from settings/tray. Never intercept secure attention sequences.

### QAM-003 — Grid and visual appearance (Agreed)

- Modern, clean Windows 11-style UI with rounded corners, light/dark/system theme and optional acrylic/blur or solid background.
- User-configurable menu width and height, plus automatic sizing to content.
- Configurable rows and columns, icon size, horizontal/vertical spacing, internal padding and label font size.
- Labels optional; placement below or beside icons; icon alignment and selection/hover appearance configurable (proposed).
- Support scrollable overflow; optionally allow empty cells in fixed-position manual layout.
- Main popup remains uncluttered; settings live in a separate window.
- Live preview of appearance changes in settings.
- Three theme modes: **System (default)** follows Windows application colour mode, **Light** and **Dark** override it. Detect system changes automatically and apply immediately without restart.
- Apply theme consistently to popup, settings, tabs, filter, context menus, tooltips, action properties and icon picker. Optionally use Windows accent colour; respect high contrast and system transparency settings. Preserve original icon colours and do not invalidate icon caches on theme changes.

**Layout rules (Proposed):** sizes are device-independent pixels (DIPs), not physical pixels. Fixed width/height constrain the viewport; fixed column count takes precedence over auto-column calculation. If tile size and spacing cannot fit, report a validation warning and permit scrolling or reduce columns only in automatic mode. Explicit rows control visible capacity, not the maximum number of actions. Clamp popup to the monitor work area; avoid clipping labels using ellipsis and tooltips. Proposed icon size range 16–128 DIPs, with 48 DIP starting value; exact limits configurable during implementation.

### QAM-004 — Position and displays (Agreed/Proposed)

- Support multiple monitors and mixed DPI, including monitors positioned left or above the primary screen.
- Position at mouse pointer, centre of pointer monitor, centre of active-window monitor, primary monitor centre, remembered location or custom location (proposed modes).
- Respect monitor work area and taskbar; clamp to available bounds.
- Recalculate when display topology, work area or DPI changes; fall back to primary monitor when a remembered display is absent.
- Positioning preferences may be machine-specific.

### QAM-005 — Action types (Agreed)

| Type | Behaviour |
|---|---|
| Desktop application | Launch executable with optional arguments and working directory |
| Windows shortcut | Open `.lnk` through Windows Shell, retaining shortcut semantics |
| Packaged application | Activate installed Store/MSIX app using AUMID |
| File/document | Open through associated Windows application |
| Folder | Open local or UNC path in Explorer |
| Website | Open HTTP/HTTPS URL in default browser |
| URI | Open registered URI protocol; warn for untrusted/custom protocols |
| PowerShell script | Execute via selected PowerShell host with explicit arguments |
| Batch script | Execute `.bat`/`.cmd` using cmd.exe with appropriate quoting |
| Command | Run explicitly configured executable/command and arguments |

- Additional action types should be implementable through an extensible executor registry.
- Support running as administrator for compatible actions via UAC, never silently elevate.
- Support normal, minimised and maximised launch preferences where the target respects them.
- Do not automatically run actions on startup, configuration reload or import.
- Action execution failure should produce a clear error and not crash the process.

### QAM-006 — Action properties (Agreed)

- Stable internal ID; original name; editable custom display name (effective name falls back to original).
- Type, target, arguments, working directory, launch options, default/custom icon, enabled state.
- Add, edit, duplicate, delete, disable/enable and test actions; right-click context menu for management (proposed).
- Restore original name independently; restore the target icon by selecting Use default icon in Shortcut properties.
- Validate target and arguments as far as possible without running them; show unavailable targets without deleting them.
- Optional machine-specific target overrides for differently installed software.
- Test action is an explicit execution operation; warn for scripts/commands/elevation.

### QAM-007 — Icon management (Agreed)

- Exactly two mutually exclusive icon modes in Shortcut properties: **Use default icon** (initial selection) and **Use custom icon**.
- Directly nested beneath the default radio option: **Refresh when QAM starts**, checked by default per action. Visible but disabled in custom mode; retain its value when switching modes.
- Custom mode uses one full-width source textbox and a compact folder Browse button on the same row, aligned with the main content, not indented. Keep the icon preview and shortcut name at the top and helper text below the source row. The source controls are disabled in default mode; retain the previously selected custom source.
- Browse opens a dedicated icon browser accepting a file or a folder. EXE/DLL: enumerate embedded icon groups and select a resource ID/index; ICO/LNK: display associated icon; PNG/JPEG/BMP/SVG: preview image; folder: show thumbnails of supported images/icon files. Double-click selects; adjustable thumbnail size (proposed). Cancel leaves previous selection unchanged.
- Preserve original custom images and portable extracted resources in `icons/`. Never copy executable binaries solely to preserve an icon or execute them to extract resources.
- Store generated, optimised PNGs in the accessible `icon-cache/` folder inside the selected configuration root. Users may view and manually replace PNGs; provide Open icon cache folder in Settings.
- Retain all decoded icons in memory, including inactive groups, until action removal/replacement or process exit. No icon processing blocks activation, filtering or tab switching.
- Default mode with startup refresh enabled: display cached icon first, asynchronously extract latest target icon once per QAM startup, replace on success; retain old icon on failure. Default mode with refresh disabled and custom mode: use cached PNG unchanged if valid. Missing/corrupt cache: regenerate from configured source; fallback if unavailable.
- Changing default target, selecting default mode or explicitly selecting a new custom source regenerates the affected icon. Merely opening properties does not regenerate it. Manual replacement is respected until an explicit source/mode change, cache recovery or enabled default-mode startup refresh. Uncheck startup refresh to preserve a manually replaced default PNG across restarts.
- Watch `icon-cache/` for external edits, debounce and reload only affected images asynchronously. Preserve the last good in-memory icon on invalid/incomplete edits. Avoid self-write event loops and stale worker results.
- No standalone **Refresh icon**, **Refresh all icons**, periodic source validation, expiration, eviction or cache management limits. The nested startup checkbox replaces those controls.
- Optimise imported images to PNG, normally at up to 256 physical pixels per dimension (higher if DPI requires); preserve aspect ratio and alpha, centre non-square images and avoid upscaling sources during generation.
- Use readable, stable filenames with an action GUID suffix (proposed: sanitized initial display name plus full GUID); renaming an action does not rename its cache file. Persist the relative cache filename or derive it from stable metadata. Remove unused per-action file on deletion without deleting shared custom assets still referenced.

### QAM-008 — Drag and drop (Agreed)

- Reorder icons by dragging within the grid; move or copy actions between groups in the editor or through tab drop targets.
- Add one or multiple items dragged from Explorer, desktop, shortcuts and Start menu where the shell supplies compatible data.
- Infer action type, original name and icon; allow correction in an editor.
- Support compact manual arrangement (shift adjacent items) and fixed-cell arrangement with gaps (proposed).
- Suppress focus-loss dismissal during active drag/drop and owned editing dialogs.
- Automatic sorting disables manual reordering or explicitly switches to manual mode after user confirmation; no silent loss of manual arrangement.

### QAM-009 — Arrangement and sorting (Agreed)

- Manual, ascending and descending automatic modes; apply arrangement independently within each group.
- Sort by original name or custom/effective display name.
- Case-insensitive natural numeric ordering; numbers first in ascending mode (1, 2, 10, A, B).
- Re-sort when items are added, deleted, enabled or renamed.
- Retain manual order when switching to automatic sorting and restore it when switching back.
- Proposed deterministic tie-breakers: effective name then original name then stable ID; descending reverses the primary comparison. Define locale policy explicitly; default to invariant deterministic natural ordering for shared configurations, with optional locale-aware sorting later.

### QAM-010 — Filtering (Agreed)

- Optional filter textbox: always visible, revealed on typing, or disabled.
- Focus filter on popup opening if enabled; start filtering immediately.
- Match original and effective display names, case-insensitive.
- Rank exact, prefix, substring, then fuzzy matches; use configured sort/manual order to break equal scores.
- With empty query, preserve configured arrangement including fixed cells; filtered results compact into a temporary grid and do not mutate saved positions.
- First match selected automatically; no-results message and disabled execution when no match.
- Reset query each opening (proposed); typing continues even after arrow navigation.
- Proposed fuzzy algorithm: ordered subsequence scoring with contiguous/boundary bonuses and gap penalty; avoid broad unrelated results; no external search or indexing required.

#### Search scope and tab visibility (Agreed)

- Place an **All groups** checkbox beside the filter textbox inside the popup, not solely in Settings.
- Unchecked: search only the active group; tabs remain visible even when filtering.
- Checked with no non-whitespace query: display the active group normally with tabs visible.
- Checked with a non-whitespace query: hide the entire tab strip and display matches from all enabled groups in a single compact grid, without group headings or separate sections.
- Clearing the query restores the previously selected group and its original grid layout; unchecking All groups while filtering restores tabs and applies the existing query to that group.
- Scope changes take effect immediately; preserve query and filter focus, select the first matching action, and keep the checkbox available while tabs are hidden.
- Combined search does not change saved group membership, manual ordering or cell positions. Empty results still hide tabs in combined mode and display the no-results message.
- Remember the checkbox preference between activations and persist it in JSON (proposed); reset only the query on reopening by default.
- Proposed: rank combined results using the existing match scoring; break equal scores by group order, then configured within-group order, then stable action ID. Do not deduplicate distinct configured actions merely because their targets or names coincide.
- Proposed: group navigation shortcuts are inactive while tabs are hidden by combined search. Escape always closes the entire popup.

### QAM-011 — Keyboard navigation (Agreed)

- Arrow keys move selection left/right/up/down through the visible grid, including when filter holds focus.
- Enter runs selected action; Escape cancels the entire popup (does not merely clear query).
- Backspace edits query; Ctrl+A selects filter text; Tab moves focus between accessible controls.
- Highlight current selection and keep it in the scroll viewport.
- Work with filter disabled; mouse hover and click coexist with keyboard selection.
- Alt+1 through Alt+9 select the corresponding visible group tab by configured tab order while the popup is open. Proposed: Ctrl+Tab and Ctrl+Shift+Tab cycle through groups, including groups beyond the first nine. These are popup-local commands, never additional global hotkeys.
- Proposed: no wrapping by default; skip disabled items/empty cells; clamp selection in incomplete last row; Home/End and Page Up/Down optional.
- Respect IME composition, AltGr, keyboard layout and text editing; proposed Shift+Left/Right retain text selection, Ctrl+Left/Right retain word navigation.
- Provide accessible names, focus indication, screen reader support and high-contrast/reduced-motion fallback.

### QAM-012 — Configuration location (Agreed)

- Human-readable JSON; no database required.
- Default `%LOCALAPPDATA%\QuickActionMenu\`.
- Custom directory chosen through folder picker, including OneDrive, Dropbox, Google Drive or other locally synchronised folders, local disk or accessible network directory.
- Optional portable mode alongside executable, if writable.
- Local bootstrap file remembers selected directory; no hard-coded cloud provider integration.
- Move/copy an existing configuration to a new location with validation, confirmation and rollback on failure.
- Custom icon source assets and the accessible `icon-cache/` folder reside in the selected configuration root and may be cloud-synchronised. Logs and machine-specific settings remain local.

### QAM-013 — Multi-machine configuration and sync (Agreed/Proposed)

- Share action collection, visual preferences and icon assets across computers through external file sync.
- Support environment variables and relative paths; define relative paths against configuration root, not current working directory.
- Machine-specific target/working-directory overrides, activation triggers, monitor settings and startup preferences.
- Detect external changes, debounce bursts, validate before applying and reload without restart.
- Atomic writes on supported local file systems, retained last-known-good data, backups and schema migration.
- Detect concurrent edits and never silently overwrite them. Cloud storage is eventually consistent, not a distributed locking service; full conflict avoidance cannot be guaranteed.
- If cloud/network folder unavailable, use local last-known-good snapshot and notify user; do not silently initialise a new empty configuration or overwrite remote files on reconnect.
- Import/export JSON and assets; validate before applying. Never auto-execute imported actions.
- Warn about newly imported or externally changed executable/script/command targets before first execution (proposed security safeguard).

### QAM-014 — Settings window (Agreed/Proposed)

- Separate window with General, Activation, Appearance/Grid, Position, Groups, Actions, Sorting, Filter/Navigation, Storage, Advanced and About sections.
- Live preview for appearance and layout, trigger recorder, action editor, icon picker, configuration folder selector.
- Validate inputs; apply changes without restarting; support Apply/Cancel or immediate settings with explicit undo policy (proposed: draft + Apply/Cancel).
- Reset individual settings categories without deleting actions; destructive reset requires confirmation.
- Show errors inline; provide help for potentially conflicting global gestures.

### QAM-015 — System tray (Agreed)

- Persistent notification-area icon while background process runs.
- Left-click toggles popup; right-click opens context menu.
- Context menu: Open Quick Action Menu, Settings, Manage actions, Pause/Resume triggers, Start with Windows (checked state), Open configuration folder, About, Exit.
- Closing popup/settings leaves process running; explicit Exit unregisters hotkeys, hooks, watchers, IPC and disposes tray resources.
- Restore tray icon after Explorer restarts; avoid duplicate icons.
- No permanent taskbar entry for background utility.

### QAM-016 — Automatic startup (Agreed)

- User-selectable Start with Windows, per computer/current user.
- Start silently at sign-in; no popup, settings dialog or splash screen during automatic startup.
- Optional startup delay (proposed; cancellable).
- Prevent duplicate running instances within the same interactive user session.
- Normal startup and operation require no administrator privileges.
- A manually launched second invocation can signal the existing process to open popup/settings rather than starting another instance.

### QAM-017 — Groups and tabs (Agreed/Proposed)

- Organise actions into user-defined groups, each presented as a tab in the popup. Examples: Development, Productivity, AI Tools and Utilities; these are examples, not compulsory preconfigured groups.
- Switch tabs by mouse or Alt+1–9 while the popup is open; show shortcut hints on tabs (proposed). No fixed limit of nine groups; only the first nine receive numeric shortcuts automatically.
- Create, rename, delete, duplicate and reorder groups; optional group icons; drag actions between groups or copy them (proposed management workflow).
- Configure a default group and optionally remember the last selected group. Hide the tab strip for a single group and scroll horizontally when tabs overflow (proposed).
- Each group inherits global layout and sorting settings; optional per-group grid/appearance overrides (proposed). Combined search uses global grid settings, not a mixture of group-specific dimensions.
- Group ordering is independent of action ordering. Each action belongs to one group; copying creates a new action ID (proposed). Moving preserves the ID, icon and machine overrides; manual position is assigned in the destination group.
- Proposed: deleting a nonempty group requires explicit confirmation and offers moving its actions to another group; never silently delete actions. Maintain at least one group; if no groups exist in a migrated or new configuration, create a default group.
- Group membership and order are shared configuration; last selected group may remain machine-local. A missing or deleted selected group falls back to the configured default, then the first available group.
- Groups and scope switching are initial-release requirements, not deferred enhancements.

## 4. Technical architecture (Proposed)

### Repository and solution structure (Agreed)

The repository root folder is `QuickActionMenu`. The solution `QuickActionMenu.slnx` resides directly in the root, not in `src/`, and includes all four source projects and all four test projects. Open this root solution in Rider and run repository-wide build and test commands from the root.

```text
QuickActionMenu/
├── QuickActionMenu.slnx
├── src/
│   ├── QuickActionMenu.App/
│   │   └── QuickActionMenu.App.csproj
│   ├── QuickActionMenu.Core/
│   │   └── QuickActionMenu.Core.csproj
│   ├── QuickActionMenu.Infrastructure/
│   │   └── QuickActionMenu.Infrastructure.csproj
│   └── QuickActionMenu.Windows/
│       └── QuickActionMenu.Windows.csproj
├── tests/
│   ├── QuickActionMenu.App.Tests/
│   ├── QuickActionMenu.Core.Tests/
│   ├── QuickActionMenu.Infrastructure.Tests/
│   └── QuickActionMenu.Windows.Tests/
├── docs/
│   ├── Specification.md
│   ├── Architecture.md
│   └── decisions/
├── .github/
│   └── workflows/
├── .gitignore
├── .editorconfig
├── Directory.Build.props
├── Directory.Packages.props
├── global.json
├── AGENTS.md
└── README.md
```

- `src/` contains production projects; `tests/` contains their corresponding test projects.
- `docs/` contains the living specification, architecture documentation and architecture decision records.
- `.github/workflows/` contains CI/CD workflows.
- `Directory.Build.props` centralises shared build settings; `Directory.Packages.props` centralises NuGet package versions; `global.json` pins the SDK selection.
- `.editorconfig` defines coding conventions, `.gitignore` excludes generated and local files, `AGENTS.md` contains development instructions for coding agents, and `README.md` introduces the repository.
- This repository structure is separate from the runtime configuration directory and its `icon-cache/` folder.

The folder structure and solution location are agreed. Other technical decisions in this section retain their existing status.

Core targets `net10.0`; Windows and App target a suitable `net10.0-windows` TFM with explicit Windows SDK baseline selected at project creation. App uses `UseWinUI=true`, references the stable `Microsoft.WindowsAppSDK` NuGet package, and initially targets unpackaged, self-contained deployment (`WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`, .NET self-contained publish). Pin compatible SDK/package versions after verifying .NET 10 and Rider/MSBuild support. Use direct Win32 tray integration; no Windows Forms dependency required. Test framework proposed: xUnit v3. Nullable reference types, deterministic build, analyzers and warnings-as-errors for owned code. Avoid unnecessary packages; optional CommunityToolkit.Mvvm and Microsoft.Extensions.DependencyInjection/Logging if useful. Verify all dependency versions and licences at implementation time.

### 4.0 WinUI 3 implementation baseline

- **Agreed:** WinUI 3 is the UI framework. The following implementation choices are the initial technical baseline and remain subject to validation, not additional user approvals of unrelated decisions.
- Use `CommunityToolkit.Mvvm` for observable view models and commands; `DispatcherQueue` for UI-thread coordination. Use `MenuFlyout` for shortcut context menus, `NavigationView` for settings, native radio buttons, checkboxes, text boxes and tooltips.
- Keep popup and settings windows independent. Validate startup without showing a window, taskbar/Alt+Tab exclusion, activation and focus restoration, native tray recovery, and transient dialogs before implementing the full UI.
- For Rider, verify Windows App SDK project restore, XAML compilation, debugging and publish on Windows; install required Windows SDK/MSBuild components as needed. Do not assume all WinUI designer tooling is available in Rider.
- Benchmark cold startup and warm activation separately. Preserve existing performance targets as targets, not guarantees.

### 4.1 Layer responsibilities

- **Core:** no WinUI/Win32 dependencies. Immutable or snapshot-based models; action registry, group projection, filtering, sorting, grid navigation, trigger state machine and validators.
- **Infrastructure:** JSON serializers, version migrations, atomic file store, conflict handling, icon asset persistence, backup and logging.
- **Windows:** P/Invoke wrappers, SafeHandle/resource lifetime, monitor/window service, shell launchers and icon extraction, keyboard/mouse input, tray, startup and IPC.
- **App:** WinUI 3 views and MVVM, popup lifecycle controller, settings workflows, UI dispatcher coordination, dependency composition.
- Use interfaces only at meaningful platform/storage boundaries; avoid unnecessary abstraction layers.

### 4.2 Service contracts

| Service | Responsibility |
|---|---|
| `IActivationService` | Configure/enable/pause triggers, emit activation events |
| `ITriggerMatcher` | Pure deterministic key/mouse sequence state machine |
| `IPopupController` | Show/hide/toggle, focus, modal/drag suppression |
| `IMonitorService` | Resolve monitors, DPI, work areas and placement |
| `IActionExecutor` | Validate and execute supported action types |
| `IActionRegistry` | Resolve executor by discriminated action type |
| `IActionProjection` | Produce ordered group or combined search results from a configuration snapshot |
| `IIconService` | Shell icons, extraction, decoding, fallback and cache |
| `IConfigurationStore` | Load/validate/save versioned snapshots |
| `IConfigurationWatcher` | Observe changes and debounce reloads |
| `IPathResolver` | Merge machine overrides, expand environment and relative paths |
| `IStartupService` | Read/enable/disable per-user startup |
| `ITrayService` | Notification icon and menu lifecycle |
| `ISingleInstanceService` | Session mutex and local IPC |
| `IClock` | Monotonic timing abstraction for gesture tests (or TimeProvider) |

Use cancellation tokens for I/O, bounded work queues and immutable configuration snapshots. Never perform disk, network, image decoding or blocking UI operations inside input hooks.

### 4.3 Group and filter presentation state (Proposed)

- `ActionGroup`: stable GUID, display name, optional icon, order, optional layout/sort overrides. `ActionDefinition`: stable GUID plus required `GroupId` and group-relative manual order/cell. Persist groups and actions in the same document to avoid cross-file referential integrity failures when moving items.
- `PopupViewModel`: `ActiveGroupId`, `Query`, `SearchAllGroups`, `IsCombinedSearch`, `ShowTabs`, `VisibleActions`, `SelectedActionId`. Derive combined mode from `SearchAllGroups && !string.IsNullOrWhiteSpace(Query)` and tabs from `!IsCombinedSearch` plus the single-group visibility preference. Keep active group identity unchanged during combined search.
- Use a pure projection function over an immutable configuration snapshot, applying enabled-action filtering, group scope, ranking and deterministic ordering. Recompute on query, scope, group or snapshot changes; never write saved positions from the search view. Publish collection and selection coherently on the dispatcher; if using asynchronous filtering, cancel/discard stale results using a generation counter.
- WinUI 3: bind tab strip visibility to derived state, use a horizontal scrollable group selector and `ItemsRepeater` with `UniformGridLayout` in a `ScrollViewer` where feasible. Keep the filter/checkbox outside the tab strip so they survive its collapse. Use popup-local routed keyboard events (including handled events where needed) and `KeyboardAccelerator` for Alt+digit and group cycling, respecting AltGr/IME, modal dialogs and text editing. Restore filter focus after checkbox activation or group switching as appropriate. Recalculate actual columns for keyboard navigation after layout changes.
- When the filter is disabled, hide its scope checkbox and prevent combined-search mode. When configured as reveal-on-typing, reveal both controls together. Retain scope preference independently of temporary UI visibility.
- External configuration reload: preserve active group/action IDs when valid; otherwise fall back deterministically and reproject the current search without executing any action.

## 5. Windows integration details (Proposed)

### 5.1 Activation implementation

- Standard combinations: `RegisterHotKey` / `UnregisterHotKey`, `WM_HOTKEY`, `MOD_NOREPEAT`; check registration failures and report conflicts.
- Advanced gestures: `SetWindowsHookEx(WH_KEYBOARD_LL)` and `WH_MOUSE_LL`, `CallNextHookEx`, `UnhookWindowsHookEx` on a message-pumping thread. Keep delegates rooted for the hook lifetime.
- Install hooks only while relevant gestures are enabled. Hook callbacks update small in-memory state and enqueue activation to UI; synchronous suppression decision must be made inside callback.
- Capture virtual key, scan code, modifier side, down/up state, timestamp and injection flags. Ignore repeat key-down events for distinct taps and self-generated synthetic events; do not broadly block accessibility-generated input by default without testing.
- Use monotonic elapsed timing (`Stopwatch` or `TimeProvider` timestamps), not wall-clock time.
- State machine: Idle → Pressed → FirstReleased/Waiting → SecondPressed → Activated, with separate hold tracking; reset on unrelated input, session switch, disable or timeout. Trigger event emitted once per gesture; avoid re-triggering on release.
- Win/Alt suppression is a specialist feature requiring prototyping: distinguish modifier taps from chords, balance down/up messages, prevent stuck modifiers, and respect AltGr. `SendInput` replay has UIPI and ordering limitations. Do not ship aggressive suppression until proven safe.
- Resolve overlapping triggers deterministically; proposed warn/reject ambiguous combinations unless priority explicitly set. Record mode disables normal trigger dispatch while collecting input; provide Escape cancellation and timeout.
- Low-level hooks can be silently removed by Windows if slow; monitor operational health where feasible, reinitialise on relevant session changes, provide tray recovery. No continuous polling of input.

### 5.2 Popup and focus

- Reuse a `Microsoft.UI.Xaml.Window` and its `AppWindow`, initially hidden. Use `AppWindow.Show()` / `Hide()`, `IsShownInSwitchers=false`, and `OverlappedPresenter` border/title-bar and always-on-top settings. Request keyboard focus after activation; do not recreate the window on dismissal.
- Obtain HWND via `WinRT.Interop.WindowNative.GetWindowHandle`; use `Microsoft.UI.Win32Interop.GetWindowIdFromWindow` / `AppWindow.GetFromWindowId` as needed. Handle native messages through a lifetime-managed Win32 subclass (`SetWindowSubclass` / `RemoveWindowSubclass`) or dedicated message window. Use `SetWindowPos` where needed; foreground activation subject to Windows policy. Do not use `WS_EX_NOACTIVATE` for a popup that must accept keyboard input.
- Capture previous foreground HWND (`GetForegroundWindow`) before showing; on cancellation attempt restore only if still valid and appropriate. Avoid forcibly switching unrelated windows.
- Use per-monitor DPI awareness V2 manifest; `MonitorFromPoint` / `MonitorFromWindow`, `GetMonitorInfo`, DPI conversion via `GetDpiForWindow` and `XamlRoot.RasterizationScale` (physical pixels for AppWindow placement, DIPs for XAML layout), `WM_DPICHANGED`, display/work-area changes.
- Use `DesktopAcrylicBackdrop` for the transient popup and consider `MicaBackdrop` for settings; DWM rounded corners where supported. Prototype composition compatibility. Use opaque themed fallback if acrylic is unavailable, transparency disabled, high contrast enabled or remote session constraints apply. Avoid unsupported private APIs as baseline.
- Dismiss on deactivation only when no owned popup/dialog/drag operation is active. Preserve selection during transient UI state where appropriate.

### 5.3 Launching targets

- Use `ProcessStartInfo` with `UseShellExecute=true` for associated files, folders, URLs, shortcuts and shell verbs (`runas` for explicit elevation). Shell execution and argument-list support must be tested by target type.
- Use direct process execution and `ArgumentList` for structured executable/script arguments where appropriate; do not concatenate untrusted text into shell commands.
- Use `IApplicationActivationManager::ActivateApplication` for AUMID packaged apps or another documented shell activation mechanism; detect absent packages.
- Scripts: explicitly choose `powershell.exe` or `pwsh.exe`, use `-File` and structured arguments; no automatic execution policy bypass. Batch: `cmd.exe /d /c` with carefully tested quoting, noting shell metacharacters are meaningful.
- Preserve original `.lnk` target semantics through shell execution; inspect via `IShellLinkW`/`IPersistFile` for metadata only where needed.
- Resolve target precedence: machine override → shared target; expand known environment variables, resolve configured relative paths, validate action type. URLs must not undergo filesystem normalisation.
- Handle missing files, invalid URI schemes, access denied, cancelled UAC, unavailable hosts and process start exceptions. Do not wait for launched program completion or capture output by default.

### 5.4 Icons and drag/drop

- Use Shell APIs such as `SHGetFileInfo` / `IShellItemImageFactory` for file and application icons; use `ExtractIconEx` or resource enumeration/extraction for embedded icon picker (prototype high-resolution extraction).
- Use safe data/resource-only module loading if required; no execution of resource source. Dispose HICON/HBITMAP with appropriate ownership-specific API; convert extracted icons to owned pixel buffers or PNG bytes before dispatching to the UI; do not share UI-affine XAML objects across worker threads.
- Windows Imaging Component or `Windows.Graphics.Imaging.BitmapDecoder` for raster/ICO; SVG requires a vetted renderer or conversion to PNG with external references/scripts disabled. Validate size and decoding limits.
- WinUI 3 drag/drop: `AllowDrop`, `DragOver`, `Drop`, `CanDrag`, `DragStarting`, `DataPackageView` and `StandardDataFormats.StorageItems` / text / URI where supported, shell virtual data formats if necessary. Start menu support is best effort due to shell data differences.
- Simple two-level cache: process-lifetime dictionary keyed by action GUID containing UI-thread-owned `BitmapImage` or `SoftwareBitmapSource` objects, plus optimised PNGs in `<configuration root>/icon-cache/`. Retain decoded images across popup dismissal, tabs, filtering and theme changes. Group icons may use the same service with distinct IDs. Confine dictionary mutations to dispatcher or synchronise access.
- Persist icon mode, default-only startup refresh preference, custom source descriptor and portable asset path, stable relative cache filename. No source-validation index, file hashing or periodic validation required. Store original raster bytes/extension or a portable extracted icon for EXE/DLL resources. Keep resource path and ID/index for editing. Never execute resource sources.
- Generate aspect-preserving PNG at up to 256 physical pixels initially, or higher when configured icon DIPs × monitor scale requires it. Preserve alpha and centre in fixed-size tile; do not upscale during cache generation. Decode and resize off the UI thread using Windows Imaging Component or `Windows.Graphics.Imaging.BitmapDecoder` with `BitmapTransform`; encode PNG via `BitmapEncoder`. Use `BitmapImage.DecodePixelWidth` or `DecodePixelHeight` and `SetSourceAsync`, or `SoftwareBitmapSource.SetBitmapAsync` on the UI dispatcher. Release streams and native handles after loading; use premultiplied BGRA8 for SoftwareBitmapSource. SVG requires a safe renderer. Decode at sufficient display resolution; retain cache file independently of current memory resolution.
- Startup: load configuration snapshot, initialise hidden popup and queue existing PNGs for all groups (active/default group first). For default mode with refresh enabled, queue extraction once after cached-image loading; otherwise leave valid PNGs unchanged. Recover missing/corrupt PNGs from source. Retain cached icon on extraction failure. Do not block readiness on these jobs.
- Add/edit/delete: queue only affected icon. A default target change, explicit default selection or new custom source regenerates its PNG. Delete action releases memory and removes its cache file; keep still-referenced original assets. Changing only a name/theme/position does not regenerate. No manual refresh commands.
- Use `FileSystemWatcher` on accessible `icon-cache/` for changed/created/renamed/deleted files; debounce, reconcile after watcher overflow, retry incomplete writes briefly, update only matching action IDs. Compare own-write fingerprint or generation to suppress feedback loops without missing later external edits. A missing file triggers recovery; invalid external edits retain current image while reporting non-blocking status. Watcher recovery runs off UI thread.
- Bounded asynchronous queue (proposed two workers), deduplicate jobs by action ID. Use generation tokens so a stale extraction cannot overwrite a newly selected source or newer external replacement. Write temporary PNG then atomically replace where supported; release handles promptly. Publish UI-owned images via `DispatcherQueue`; workers return decoded buffers or encoded bytes, never XAML image objects. No disk/network access on popup activation; DPI upgrades must run in background and preserve manually replaced content rather than overwrite it from the original source unless an explicit regeneration rule applies.
- Shared configuration caveat: default icons can differ between computers and startup refreshes may overwrite a synced PNG. Document last-writer behaviour and use portable custom icons or disable startup refresh for a consistent shared icon. Avoid writing identical PNG content repeatedly (proposed byte comparison); no distributed locks or cache database. If shared folder unavailable retain existing memory icons; use last-known-good local recovery where available, otherwise placeholders, and resume asynchronously when available.
- No periodic cache timers, executable directory watchers, cache eviction or separate refresh controls.

### 5.4.1 Theme integration (Proposed)

- Central `ThemeService` resolves System/Light/Dark and applies WinUI `ResourceDictionary.ThemeDictionaries`, `{ThemeResource}` and root `FrameworkElement.RequestedTheme` (Default/Light/Dark) for surfaces, text, borders, selection, hover and focus. Preload resources before normal popup use.
- Observe Windows application theme, accent, high-contrast and transparency notifications (e.g. HWND `WM_SETTINGCHANGE`, `WM_THEMECHANGED` and relevant system settings notifications); marshal updates to dispatcher and unsubscribe on exit. Verify actual notifications and WinUI/native title bar compatibility in the Windows prototype.
- High contrast takes precedence for accessibility; use solid background when transparency is disabled/unavailable. Apply native backdrop where supported without unsupported private API dependencies. No custom theme engine or icon re-decoding on appearance changes.

### 5.5 Tray, startup and single-instance

- Use Win32 `Shell_NotifyIconW` with `NOTIFYICONDATA`, `NIM_ADD`, `NIM_SETVERSION` and `NIM_DELETE`; receive callbacks on a dedicated HWND and dispatch UI commands through `DispatcherQueue`. Handle registered Explorer `TaskbarCreated` message and re-register the tray icon. Use a native tray context menu or supported WinUI menu presentation, validating focus and dismissal.
- Use `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` for unpackaged startup, value `QuickActionMenu`, quoted full executable path and `--background`. Delete only owned value on disable. Respect Windows startup management; check stale paths after upgrades.
- Packaged distribution, if later chosen, uses supported packaged startup mechanism instead of assuming registry behaviour.
- Per-user/per-session named mutex with user-scoped identity; named pipe restricted to current user, bounded message size and allowlisted operations (`show`, `settings`, `toggle`). Reject arbitrary execution payloads.
- Command-line proposal: `--background`, `--show`, `--settings`, `--portable`, `--config-dir <path>` (explicit override validation). Second invocation forwards supported intent; no duplicate tray or hooks.
- Keep the hidden main window alive; close settings independently. On explicit Exit call `Application.Exit()` after cleanup; orderly shutdown cancels work, flushes pending safe saves, disposes hook/hotkey registrations, watcher, tray, IPC and mutex.

## 6. Configuration schema and storage (Proposed)

```text
%LOCALAPPDATA%/QuickActionMenu/
  bootstrap.json           # local configuration root and mode
  local-settings.json      # machine-specific startup, triggers and overrides
  recovery/                # last-known-good snapshots
  logs/                    # bounded local diagnostics
<selected configuration root>/
  settings.json            # shared appearance/behaviour
  actions.json             # group definitions, action membership and saved manual positions
  icons/                   # original custom icon assets
  icon-cache/              # accessible optimised PNGs, stable name + GUID
  backups/                 # bounded backups (local or shared by explicit setting)
```

Default configuration root is the local application folder; custom root may be synced. Machine-specific settings remain local by default rather than creating unnecessary synced machine identities. Optional export of machine overrides may be added later. Do not store credentials in JSON; command arguments may themselves contain secrets, so document cloud-sync implications and avoid logging them.

### 6.1 bootstrap.json example

```json
{
  "schemaVersion": 1,
  "storageMode": "custom",
  "configurationDirectory": "C:\\Users\\Example\\OneDrive\\QuickActionMenu"
}
```

### 6.2 settings.json example

```json
{
  "schemaVersion": 1,
  "revision": "example-revision-001",
  "appearance": {
    "theme": "system",
    "useWindowsAccentColor": true,
    "enableTransparency": true,
    "backdrop": "acrylic",
    "opacity": 0.95,
    "showLabels": true,
    "labelPlacement": "below",
    "labelFontSizeDip": 12
  },
  "grid": {
    "sizeMode": "auto",
    "widthDip": 560,
    "heightDip": 360,
    "columns": 5,
    "visibleRows": 3,
    "iconSizeDip": 48,
    "horizontalSpacingDip": 12,
    "verticalSpacingDip": 12,
    "paddingDip": 16,
    "manualLayout": "compact"
  },
  "sorting": { "mode": "manual", "nameSource": "display" },
  "filter": {
    "visibility": "always",
    "fuzzyEnabled": true,
    "resetOnOpen": true,
    "searchAllGroups": false,
    "rememberSearchScope": true,
    "hideTabsDuringGlobalSearch": true
  },
  "groups": {
    "defaultGroupId": "8b4d2758-cc21-4501-aabe-74b201db7731",
    "rememberLastGroup": true,
    "hideTabsWhenSingleGroup": true
  },
  "popup": { "placement": "pointerMonitorCenter", "dismissOnFocusLoss": true, "toggleOnTrigger": true }
}
```

### 6.3 actions.json example

```json
{
  "schemaVersion": 2,
  "revision": "example-revision-002",
  "groups": [
    { "id": "8b4d2758-cc21-4501-aabe-74b201db7731", "name": "Development", "order": 0, "gridOverrides": null },
    { "id": "16e8453c-22f8-4557-b428-c3797ca04f17", "name": "Productivity", "order": 1, "gridOverrides": null }
  ],
  "actions": [
    {
      "id": "b1b67b48-58ac-4aba-a31b-495a2136da31",
      "groupId": "8b4d2758-cc21-4501-aabe-74b201db7731",
      "type": "application",
      "originalName": "JetBrains Rider",
      "displayName": "01 - Rider",
      "target": "%LOCALAPPDATA%\\Programs\\Rider\\bin\\rider64.exe",
      "arguments": [],
      "workingDirectory": null,
      "enabled": true,
      "launchOptions": { "windowState": "normal", "runAsAdministrator": false },
      "icon": { "mode": "custom", "refreshOnStartup": true, "customSource": { "path": "icons/example-rider.png", "resourceIndex": null }, "assetPath": "icons/example-rider.png", "cachePath": "icon-cache/rider-b1b67b48-58ac-4aba-a31b-495a2136da31.png" },
      "manualOrder": 0,
      "cell": null
    },
    {
      "id": "fdbcc0d6-7408-4f6a-817d-8d92c329bb01",
      "groupId": "16e8453c-22f8-4557-b428-c3797ca04f17",
      "type": "website",
      "originalName": "GitHub",
      "displayName": null,
      "target": "https://github.com/",
      "enabled": true,
      "icon": { "mode": "default", "refreshOnStartup": true, "customSource": null, "assetPath": null, "cachePath": "icon-cache/github-fdbcc0d6-7408-4f6a-817d-8d92c329bb01.png" },
      "manualOrder": 0,
      "cell": null
    }
  ]
}
```

**Icon schema rules:** missing `refreshOnStartup` defaults to true; only effective in default mode. Preserve custom source and preference when toggling. Validate managed cache/asset paths beneath the configuration root. Older configurations without cache paths may regenerate or copy existing local PNGs asynchronously if available; do not overwrite valid destination files during migration.

**Group schema rules (proposed):** validate unique group/action IDs, existing group references, group-relative fixed-cell uniqueness and nonnegative orders; retain unknown fields according to migration policy. Migrate schema v1 ungrouped actions into a single default group, preserving IDs, manual positions and icon references. Settings additions are backward-compatible defaults; the example action schema is v2. A default group reference missing from a separately synchronised settings file must fall back safely. The `hideTabsDuringGlobalSearch` example value documents mandatory behaviour; it is not intended as a user-facing toggle unless the requirement changes.

### 6.4 local-settings.json example

```json
{
  "schemaVersion": 1,
  "startup": { "enabled": false, "delayMs": 0 },
  "activation": { "enabled": true, "triggers": [], "excludedProcesses": [] },
  "actionOverrides": {},
  "popupOverrides": {},
  "lastSelectedGroupId": null
}
```

A user-configured trigger object might be:

```json
{
  "id": "de24c747-3179-4a3e-b3cf-a75616629d1e",
  "type": "doubleKeyTap",
  "key": "LeftAlt",
  "intervalMs": 300,
  "consumeInput": false,
  "enabled": true
}
```

This is an example only; initial trigger list is empty. Use typed discriminated records for trigger and action variants, validate unknown types and preserve unsupported entries without executing them. Example paths are illustrative and may not exist on a given machine.

### 6.5 Persistence and conflict algorithm

1. Load bootstrap; resolve configuration root; read all required documents and validate schema/paths into candidate snapshot.
2. Migrate older schemas sequentially on a copy, retain pre-migration backup; newer unsupported schema opens read-only with explanation.
3. Before save, compare on-disk revision/content hash to loaded baseline. If changed, offer reload/merge/explicit overwrite; do not overwrite blindly.
4. Write temporary file in same directory, flush, then replace/rename atomically where supported (`File.Replace`/`File.Move` according to existence and filesystem semantics). Keep recovery snapshot; treat multi-file changes as non-transactional unless a manifest/journal protocol is implemented.
5. Use `FileSystemWatcher` as a hint, debounce changes and rescan on overflow/errors; ignore self-writes by content hash. Validate whole candidate before swapping current snapshot.
6. Preserve drafts if external changes arrive while settings are open. For conflicting action IDs, show local/remote values; automatic merge of independent additions is optional after tests.
7. Sync icon asset first, then reference it in configuration; tolerate eventual arrival and fallback until available. Garbage collection must not delete assets still used by other machines or backups.
8. On unavailable or malformed storage, keep last-known-good local snapshot, surface status and retry on explicit refresh or bounded backoff. Reconcile before saving after reconnect.

## 7. Security, privacy and reliability (Proposed)

- Local-only by default; no telemetry, account or proprietary cloud backend.
- No global input logging; hooks only track gesture-relevant transient state. Never persist typed keys or passwords.
- No automatic action execution from file changes or IPC. Treat shared/imported configuration as potentially untrusted; prompt for changed executable/script actions before execution, particularly elevation.
- Use current-user-only IPC, normal user privileges and explicit UAC. Never bypass Windows security boundaries.
- Validate icon paths and imported archive contents; prevent directory traversal, absolute-path asset escapes, oversized images and decompression bombs. Avoid unsafe SVG external resources.
- Log bounded diagnostics locally; redact command arguments, secrets and raw input. Provide optional diagnostic export under user control.
- Handle malformed JSON, unavailable files, hook registration failures, monitor disconnects, Explorer restarts and failed process launches gracefully.
- Use managed resource disposal and native handle ownership rules; test repeated open/close and icon refresh for leaks.

## 8. Performance and accessibility targets (Proposed)

| Metric | Initial target |
|---|---|
| Warm popup activation | Aim under 50 ms typical; p95 under 100 ms from accepted trigger to visible interactive UI, excluding deliberate gesture detection delay |
| Group switching | Aim under 30 ms |
| Activation-path I/O | Zero synchronous disk/network operations, icon extraction or decoding |
| Idle CPU | Near zero; average under 0.1% on reference machine over 5 minutes, measured with normal system noise noted |
| Idle memory | Target under 50 MB private working set; validate realistic WinUI 3 / Windows App SDK baseline before treating as release gate |
| Filtering | Aim under 20 ms for 1,000 configured items; benchmark before adopting as release gate |
| Hook processing | Minimal synchronous work; target sub-millisecond typical callback |
| Scaling | Test 100%, 125%, 150%, 200% and mixed-monitor scaling |

### 8.1 Fast activation and simple icon cache (Agreed/Proposed)

- Pre-initialise and reuse hidden WinUI 3 window, action view models, searchable metadata and decoded icons. Avoid opening animations by default and avoid recreating the menu on every trigger.
- Accepted trigger → determine monitor/placement from available state → show window and populate from in-memory snapshot → focus filter/grid. Display names and fixed-size icon slots immediately. Cached icons appear with the first render; missing icons show placeholders and are replaced asynchronously without changing layout or selection. Filtering, navigation and action execution remain available before icons finish loading.
- No synchronous filesystem/network access, source validation, image decoding or extraction on activation, tab switch or filtering. Use event-driven input, no continuous keyboard/mouse polling. Use UI virtualisation where practical for large collections.
- Retain all decoded icons rather than optimise prematurely for memory; 200 icons at 64×64×4 bytes use about 3.1 MiB raw pixels, or 12.5 MiB at 128×128, excluding WinUI/rendering overhead. Memory target is advisory and must accommodate configured icon counts and DPI.
- Measure cold versus warm startup separately; record accepted trigger, first rendered frame and interactive readiness; test with warm, missing and slow/unavailable icon sources. Publish reference machine, configuration size and measurement method. These are engineering targets, not verified performance claims.

Support keyboard-only workflows, UI Automation names, visible focus, contrast, system theme/high contrast, accessible settings and reduced-motion fallback. Test screen reader navigation and keyboard layouts including UK/US and AltGr layouts.

## 9. Testing strategy

### Unit tests

- Natural sort: 1/2/10, mixed case, leading zeros, punctuation, custom names, deterministic ties.
- Filter ranking: exact/prefix/substring/fuzzy, disabled actions, no matches, preservation of manual layout.
- Group projection: current/all scope × empty/whitespace/nonempty query; hidden tabs with no matches; query retention on scope changes; restore prior group; deterministic ties; duplicate targets; disabled actions; group deletion, reorder and migration; no persisted layout mutation.
- Grid navigation: incomplete rows, empty cells, overflow, disabled actions, filtered grid.
- Trigger matcher with fake clock: single vs double, timing boundary, repeat, unrelated input, modifier side, mouse/keyboard chord, hold, pause, overlapping triggers.
- Path resolution: environment variables, relative paths, overrides, UNC, URLs and missing variables.
- JSON validation, migration, unknown types, revision conflict detection and snapshot recovery.

### Integration and manual Windows tests

- Real hotkeys and hooks; Alt/Win/Tab double tap, normal Alt+Tab/Win+E, JetBrains double Ctrl conflict, AltGr, stuck-key avoidance, injected input and elevated-window limitations.
- Tray left/right click, Explorer restart, pause triggers, startup toggling, silent logon and second invocation.
- Popup foreground activation and Escape restoration, click outside, context menu and drag operations.
- Group tabs: Alt+1–9, Ctrl+Tab cycling, overflow, single-group mode, focus after checkbox and tab switching, cross-group drag/drop, global-search tab collapse and restoration; ensure local shortcuts do not leak to other applications.
- Mixed DPI, negative coordinates, taskbar positions, display hotplug, RDP and high contrast.
- Icon extraction across DLL/EXE/ICO/raster/SVG, invalid sources and handle leaks.
- Large/non-square image import, alpha preservation, no unwanted upscaling, original file retention, optimised PNG dimensions and mixed-DPI replacement.
- Cold/missing/corrupt cache; default startup refresh enabled/disabled; custom mode never refreshes valid cache on startup; add/edit/delete; external PNG replacement, partial writes, watcher overflow and own-write suppression; failed extraction retaining previous icon, stale worker results and shared configuration changes. Verify nested checkbox state retention, single full-width source row, browser selection/cancel and absence of manual refresh commands. Verify all groups remain cached across open/close, filtering and group switching.
- Block icon I/O deliberately and assert popup, search, navigation and execution remain responsive; placeholders never change tile dimensions. Verify no synchronous activation-path I/O.
- System/Light/Dark modes, live Windows theme changes, accent, high contrast, transparency fallback, consistent dialogs/context menus and unchanged cached icon identity.
- All action types, Unicode paths, spaces, arguments/quoting, UAC cancellation and missing targets.
- Two configurations editing concurrently, cloud-sync delayed files, malformed JSON, read-only/unavailable directory, external updates during unsaved draft.
- Accessibility: keyboard-only setup, screen reader names, focus order and contrast.
- Measure CPU/memory/latency with 10, 100 and 500 actions; repeated popup cycles.

## 10. Development milestones

| Phase | Deliverables | Exit criteria |
|---|---|---|
| 0 — Foundation | Agreed root solution and repository structure, projects, CI, core models, ADRs, WinUI 3 shell and native interop spikes | Build/test green; DPI, focus, acrylic fallback and trigger feasibility documented |
| 1 — Core popup | Tray, single instance, standard configurable hotkeys, pre-initialised popup, group tabs, grid, current/all filtering, navigation, Escape, System/Light/Dark theme | End-to-end popup works without compulsory trigger; ordinary app launch works |
| 2 — Action management | Editor, group management, action types, labels, custom icons, icon picker, simple persistent/in-memory icon cache, asynchronous image resizing, default-only startup refresh and accessible cache replacement, cross-group drag/drop and sorting | User can create and rearrange all supported actions and restore manual ordering |
| 3 — Advanced activation | Double taps, holds, mouse buttons/chords, recorder, exclusions, conflict warnings | Gesture tests pass; suppression limitations documented; no stuck keys in tested cases |
| 4 — Settings and storage | Complete settings, custom folder, portable mode, local overrides, backups, live reload, startup | Shared configuration works on two PCs; silent startup and conflict recovery tested |
| 5 — Hardening and release | Accessibility, mixed DPI, performance, security review, docs, packaging | Release acceptance checklist passed; known limitations documented |

Progress against these milestones is tracked in [ImplementationPlan.md](ImplementationPlan.md).

A phase is not a calendar commitment. Advanced input suppression, native backdrop and shell icon handling are the principal technical risks; prototype early rather than leaving them to release hardening.

### Build and release (Proposed)

- GitHub Actions on Windows runner: restore, build, unit tests, publish artifacts; pin SDK via `global.json` and verify runner SDK availability.
- Typical local commands: `dotnet restore`, `dotnet build QuickActionMenu.slnx -c Release`, `dotnet test QuickActionMenu.slnx -c Release`.
- Publish example: `dotnet publish src/QuickActionMenu.App/QuickActionMenu.App.csproj -c Release -r win-x64 --self-contained true -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true` (validate on Windows with required SDK/build tools).
- Start with folder-based self-contained output; single-file WinUI 3 / Windows App SDK publishing and trimming require compatibility testing. Do not enable trimming or Native AOT by default.
- Portable ZIP and per-user installer proposed; decide installer framework, signing and licence before public release. Unsigned builds can trigger SmartScreen warnings.
- Version using SemVer; release notes and schema migration notes; SHA-256 checksums for published packages. No mandatory automatic update service.

## 11. Release acceptance checklist

- [ ] Repository follows the agreed folder structure; root `.slnx` includes all source and test projects.

- [ ] No default compulsory activation gesture; usable through tray with zero configured triggers.
- [ ] Configurable keyboard/mouse triggers, recorder, timing and pause; conflicts clearly explained.
- [ ] Popup above ordinary windows, Escape cancellation, keyboard filtering/arrows/Enter and mouse launch.
- [ ] Groups/tabs, Alt+1–9 selection, group ordering and management; all-groups checkbox inside popup.
- [ ] With All groups checked and query nonempty, tabs disappear and matches form one grid; clearing query restores prior group; unchecking retains query and returns to current-group results. No-match and keyboard-navigation cases pass.
- [ ] Width/height, rows/columns, icon size, names, appearance and positioning configurable.
- [ ] Custom icons from DLL/EXE/image/ICO and supported formats, with picker and portable assets.
- [ ] Original custom images preserved; optimised accessible PNGs maintain aspect ratio and alpha, decode at appropriate DPI, and never require full-size originals during activation.
- [ ] Popup immediately displays action metadata and cached icons/placeholders; no synchronous icon I/O; all decoded icons remain in memory across groups and dismissals.
- [ ] Icon properties match the approved prototype: default/custom radio options, indented startup checkbox checked by default and disabled in custom mode, full-width custom textbox with folder button. Default-only startup refresh is asynchronous, external cache replacements reload, failures preserve previous icon, and no manual refresh controls exist.
- [ ] System (default), Light and Dark modes apply live and consistently, respect accessibility/transparency and do not invalidate icons.
- [ ] Drag/drop arrangement and natural numbers-first sorting by original/custom names; manual order preserved.
- [ ] Supported non-app actions execute only on explicit selection; failures handled safely.
- [ ] Custom JSON folder, portable mode, machine-local overrides, reload, backups and conflict handling.
- [ ] Tray icon, tray menu, silent start with Windows, single instance and clean exit.
- [ ] Multi-monitor/DPI, accessibility, resource usage and core Windows compatibility tested.
- [ ] Installation/uninstallation instructions, limitations and recovery steps documented.

## 12. Open decisions and future enhancements

| Decision | Current proposal / question |
|---|---|
| UI framework | **Resolved: WinUI 3.** Validate backdrop, focus and warm activation; exact stable SDK version still to be pinned. |
| Trigger suppression | Pass-through default; advanced suppression opt-in only after safety testing |
| Grid defaults | 5 columns, 3 visible rows, 48 DIP icons; illustrative only |
| Sorting locale | Invariant deterministic natural comparison; review locale expectations |
| Settings apply model | Draft + Apply/Cancel |
| Icon SVG library | Choose after security/licence review |
| Sync conflict UI | Explicit reload/merge/overwrite; define exact merge UX |
| Group and search defaults | First group fallback; remember last group and search scope; suppress group shortcuts during combined search (proposed) |
| Installer and licence | Not yet selected |
| Windows version/ARM64 | Windows 11 x64 initially; exact baseline and ARM64 later |
| Additional features | Multiple profiles, nested groups, separators, custom action plugins, macros, optional usage-based sorting: future ideas only, not agreed requirements |

## 13. Technical reference links

These are starting points for implementation research, not a claim that current API documentation or package versions have been independently verified for this draft.

- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [WinUI 3 documentation](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/)
- [Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/)
- [AppWindow](https://learn.microsoft.com/en-us/windows/apps/develop/ui-input/manage-app-windows)
- [DispatcherQueue](https://learn.microsoft.com/en-us/windows/apps/develop/dispatcherqueue)
- [System backdrops](https://learn.microsoft.com/en-us/windows/apps/develop/ui/system-backdrops)
- [RegisterHotKey](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- [LowLevelKeyboardProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc)
- [LowLevelMouseProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc)
- [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
- [High DPI desktop applications](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows)
- [DwmSetWindowAttribute](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmsetwindowattribute)
- [ShellExecuteEx](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shellexecuteexw)
- [IShellItemImageFactory](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ishellitemimagefactory)
- [Run and RunOnce registry keys](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)
- [FileSystemWatcher](https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemwatcher)
- [System.Text.Json](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/overview)

## 14. UI prototypes (living design references)

These text wireframes preserve the discussed interactive concepts, not working WinUI 3 controls. The supplied screenshot is the selected visual reference for Shortcut properties. The new wireframe adds the nested checkbox while retaining the rest of the layout.

### 14.1 Main menu — grouped view

```text
Quick Action Menu                                    ⚙
[ Filter actions...                         ] □ All groups
[ Development ] [ Productivity ] [ AI Tools ] [ Utilities ]
     Alt+1           Alt+2          Alt+3        Alt+4
 [Rider]       [WebStorm]       [DataGrip]      [GitHub]
 [Terminal]    [Docker]         [PowerShell]    [Projects]
 ↑ ↓ ← → Navigate       Enter Open         Esc Close
```

### 14.2 All-groups filtering — tabs hidden

```text
Quick Action Menu                                    ⚙
[ term                                    × ] ☑ All groups
 [Terminal]     [Windows Terminal]
 ↑ ↓ ← → Navigate       Enter Open         Esc Close
```

Clearing filter restores tabs and previous group; unchecking retains query and restores current-group results. Fixed icon slots remain interactive while icons load.

### 14.3 Shortcut properties — selected layout with new checkbox

```text
Shortcut properties

[ RD icon ]   JetBrains Rider
              Icon preview
──────────────────────────────────────────────────────
● Use default icon
    ☑ Refresh when QAM starts
○ Use custom icon
[ Select icon source...                         ] [📁]
Browse files, embedded icons or image folders.
```

Custom mode: select lower radio, disable but preserve checkbox; enable source textbox and folder button. The source row remains full width, not indented. No standalone refresh buttons. Original user-selected visual reference (before checkbox addition):

<img alt="Original user-selected shortcut properties prototype" width="420" src="data:image/jpeg;base64,UklGRuR/AABXRUJQVlA4WAoAAAAgAAAA/wUA9QUASUNDUAgCAAAAAAIIAAAAAAQwAABtbnRyUkdCIFhZWiAH4AABAAEAAAAAAABhY3NwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAQAA9tYAAQAAAADTLQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAlkZXNjAAAA8AAAAGRyWFlaAAABVAAAABRnWFlaAAABaAAAABRiWFlaAAABfAAAABR3dHB0AAABkAAAABRyVFJDAAABpAAAAChnVFJDAAABpAAAAChiVFJDAAABpAAAAChjcHJ0AAABzAAAADxtbHVjAAAAAAAAAAEAAAAMZW5VUwAAAEYAAAAcAEQAaQBzAHAAbABhAHkAIABQADMAIABHAGEAbQB1AHQAIAB3AGkAdABoACAAcwBSAEcAQgAgAFQAcgBhAG4AcwBmAGUAcgAAWFlaIAAAAAAAAIPdAAA9vv///7tYWVogAAAAAAAASr8AALE3AAAKuVhZWiAAAAAAAAAoOwAAEQsAAMjLWFlaIAAAAAAAAPbWAAEAAAAA0y1wYXJhAAAAAAAEAAAAAmZmAADypwAADVkAABPQAAAKWwAAAAAAAAAAbWx1YwAAAAAAAAABAAAADGVuVVMAAAAgAAAAHABHAG8AbwBnAGwAZQAgAEkAbgBjAC4AIAAyADAAMQA2VlA4ILZ9AADwbASdASoABvYFPm02mUkkJigiIhK42QANiWlu/BAIBGAIrT1V5ONHxSBJ/tPOa5V7ivQXhnmry19mmSL1peYL+q/Uj84tNN5ER5s/xv9//aL31fIf2j/Nf3b9xP8T6u/kv1r+V/v/+W/4/tCZn+2bUs+XffL+N/g/3j9pf/P/jPIH5NahH5L/SP9L/fv3X/yHGHgE/TP77+0vqm/d/+7/SevH7z/s/YD7+HxVqA/8//3XpIagXsn2Iv2N/YwN9Tm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm0OO6OxDPVYL4fYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllIBfupLYllHlN3/QVObXcAixJ8/OWPvN8YzyEN73MnlaqYqmKpiqYqmKpiqYqmKpiqYqmKpiqYqmKpiqYqmKpiqYqmKpiqYqmKpioPKciqy+j4/DNmhQvkFSYBwf5G69RqZ8MvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdvFqcRHcXT4RkiXxvvYMjiJcypIl8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA8zKUaRvQtdwCSjSLjnyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BRAmQPRJvZObWyym13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7l7sdSQPgA5q4ofxrbXENEf80Oq4aZ8MvkFTm13AehfG7lQO441gHoXyCpza7gPQvkFTm13AehfIKnECSS75IlxA+ZbrvPZebCmRr1cULz+IDr00nBvJ0fGjkaAgtJY50xeJgEbEpvpXphSn5ffalnDFDk4/oq92T/3bSLYGwefIFTm4KTv6w8yKH9qrsd6+DThi39dUWpkrH4MxdkElbqkf62czZVG4YrANI6KDt0E/r/qBA63UkbZQU3S6noShC5C31NP6kGNwvPpaj4o0YZbBtYEdl0agYfanTu7VGf4/ZhsyRL5BU5tdwHoXyCpza7gPQvkF7oc2uxqiw19RAJVNsgW6QL+pEudT12jQo/lfXDdI05PswdJUBX0E/iat+PRTQjYXO0Wo/+H82GLx9zO/jsmWk8evGg3tG1jLNYpLc5Ln0r4FrWhMf20W+eT8bIQe8jcvXmDMKEWg9qwRT2ftfgoTGDlqd3HwwgyjVSIAh2qGc41oRbh7r02YFsTC0lg1TdoNPKB0UAS7uroUGHEtRIS3geGQ7kGEimkupDEP0wtXDSEaEIkFe/C0G7mD5P1PCjjdQU7vKs+juYbqzZpYDyRL5BU5tdwHoXyCpza7gPQvlsZQuLEaEbyxTJI4g94nx/3tbuC65CyhYKekjdC2D1LryXiTpcJKqQdd3yHydmWiTKG952DvSrP64Hu6O2DZWiTzjH5Ei9gfV2oV7N2YTR2enfrcYnJCjjJ/z3oXtSn6M4XSqiUUq+gfAUq3wBzoD/xosN+YFPWbk4jmrYbP0CqPwVJT0MBc8lCqWe0utPvELcGLCz+g9hTRK8fV0yTSa+L6m3qg2eUEfCvzMPqB+cFahaswIjycQsCx/FNXvGXmjL5BU5tdwHoXyCpza7gPQvkFWvHU5s8oOEUPjKzg8b/4UJlTCzMD+ajR/aGemeuPrcfI/FCW4YQjR0x4mNv0FvEgqvASsX+JGPnSspO6fLuvzUcDiaEZ8K1TqnpnDzLZidPSGWPHNFrrD/mSXcLiL4J3G9Ia7t1jkuj1xRbfFEqcttWsInhU2tnYsJhXm41my1OXUsUZALa82u4D0L5BU5tdwHoXyCpza7grT6F8cMLfINaqYqlubXdn5YN5KpPcJ79lwOTnB59rrEt1rq6Oq4aZ8MvkFTm13AehfIKnNruBFvfJEuIH0L5BU5tdwHoXyCpza7pPoXyCpza7gPQvkFTm13AehfIKnNruA9C+WxlC4sRoShcWq4aZ8MvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5Be6HNrsaotVw0z4ZfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpzbKVOGmcnlpnFTkxzm8AofpDSgKAF+6ktiWP0cl4HzxjWaUGLDL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9GV8Mvjhhb3CIbmsFSb5s8kRJfIKk3wFQjKouEoUjqSJfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tlKnDTOTyz7ADpXWu3Y6nNruA8yT8Zdq1AjVcNM+GXyCpza7gPQvkFTm13AehfIKnNruA9C+QXuhza7GqLDR4H9ncB6F8gqdEKKAs51N5bXIL4xqooMeAo6c4DYvXIMGFxYTXOanNwSnYbg5rhr89Se0bAPQvkFTm13AehfIKnNruCtPoXxwwtv/Km12bQq+RQCuOPNoZ4lZIJRDOWYKPd4qzAG6QBhqzcKkaHOZf45sbpu9w5ghPJJL3NpZu7WMhSdmoH+NgYWd5ctdtNtYyHMDmp18PwQio0S01EwCbXosCYCMgmRSPIoilV59NTj01iB8ikzhcyQnBPJHgvk4ZojfFXWcLlYNPSIfGlN8jE57uIalzXmuo/EqPyTuyyuLVcNM+GXyCpza7grT6F8cMLcQPoMDZ46lodQEUHKuMV+Vk8IPuxdyjGqszvz1YkUwMevXGx4paVINgQ4Yxomo7bN8Znyg6Qj333VuflRuHKaxgaJ/8GuWKGG5fd4dUXljkBbyPPOdvWK1YR7LPTtulYql/6VLv9yCyDWpJt0355jD4ChB7nMnMdYnDNpYnA+r7NrfQQilzEpRaDxmmEeYV5dvmTDpreeRI2Di/1X0ANcPxGt0zXj9Up86GriZYm3ScDAZsonn50i/vXHhiF8gqc2u4D0L5BU5tdwVp9C+OGFuIH0GCXW8sOiYc3UvUg6rFL1FHBq+bbBCw6fjtK7QuZD8Pdbw+pOmyoyJvnUtllBdgSelEi/lWDQc1l6KPgoF6dWBhFLp9sWicu1qnb65UFJvdij1EEZPTlQi1FO7aaiPvlumRsTrMoUS/ileseOZOYT/AA6SAoeYXoA3TNNbPsF/5ogUnza0fqdkg/S9jlQZJ1KDxAiul10X+jgYbl9m69fKUy0ydr/5oUuzKqB9W9ZGr5xkZQuLVcNM+GXyCpza7gPbjXDL3OL37yz0RryK2AdgpKMKWPICEZDJBQNojQhIWrk2SaiANSThcYzYsiYLkxpw1czv8O2JJaQbvNuPjpNtl5vjVnDcHBtqov8D/ktS0iYXVdQJuGo0kT1hT+uRi3uB3KVhgh9LKXOo5IU5/f+0Nq6kCVlZkuxNQtMXiJWAvGI4ZRnHaXuKuoZdqsao4keQYWj4+BWNzBAwsri1XDTPhl8gqc2u4D241wy9zi9+8s91n//V4K+ng4eTUBtGSDC0G2yqGJTATvZRgoSOaKkHYoa6og+gKcKLxgifOZDnhKNOGpgfxvUlXkS+eOnNr1R8OJEvkFTm13AehfIKnNruXux1JA+ABXlnx5kA5nwWWdxL4/9riXJYKrjbIp4jGA8ZIHucXyRL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruXux1JA+ABXlnyAh2SsY7Bj3vDrBZ1i2DcMfwVISa550vSNk5iB9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gRb3yRLiB8z4AD8EBru6+scWnt2MoXujpRX1wwLB7d29MSKakpPLPv3DjsruA9C+QURW2O/R/7CGmfDL5BU5tdwHoXyCpza7gPQvkFWvHU5s8oOFkkBdhIkhtBOWpeyNBhZ1sja+FmAI6AwfHc66NaIePjsYOFbXAy56L8NCTO5peBZGl/3ZKh7MOt/RjeLja9DUzVqli6AOBSkAbqi3YFqy2a3H5ketzUS1a6gMGM2UOF3k8om5VCQ5HiCgljTlwvvCBbFV0OIKrb8v/qmk5aDNAw4ieK8hVaOyyEp44VC/sNLzTluALXcB6F8gqc2u4D0L5BU5tdwIt75IlxA+Y7BruwAlPZZ1+QOYeFRyd4ZEE7aQltbrwalyaH+EoILLR4fGhyaAmQoLSR6KRsN4J3Po47ccehnGc2hClgk8kRc1AEYZtOeiHP5+hw3mEevwZT15cMzcOtt8YgAtbQE7tYSXeKXJ/btTHKSSzEYIrjygwjvs8AId1AFw73r098UJp2SNLK4tVw0z4ZfIKnNruA9C+QVOgLXm12NUWGYvW+0AmyW4orNEPIBSqElXktdeKDHS8c3Ao2na08woix7TB8A8jFH58PiljhmyQVWVaMFnQ9czdaQpOcJvccy866KULjkyV8YYWSKI5LFpI4tVw0z4ZfIKnNruA9C+QVObXcvdjqSB8ACWtF3m4aJuqc2u4D0Lf5CyOhDucMA+kRJb60J9DZ4zoM0JQuLVcNM+GXyCpza7gPQvkFToC15tdjVFp+t6w9POIzXyCpza1vzmLOvUg9QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvlsZQuLEaEookjWAVztVUnjfQBqwXw+xLKQCxFd4HU0UPC+vw1JEvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4K0+hfHDC3yDWma219e9rhpnwy+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7l7sdSQPgA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehnW9lla+SRL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8tjKFxYjQlC4tVw0z4ZfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyC90ObXY1RY/mNv7r+6/uv7r+6/uv7r+6/uv7r+6/uv7r+6/uv7r+6/uv7r+6/uv7r+6/uv7qHEq9xeNcMvc4vfQjGJw0iMB/TPXNIZ1z4+VGE/voVp0O658fKjCf30K06Hdc+PlRhP76FadDuufHyown99CtOh3XPj5UYT++hWnQ7rnx8qMJ/fQrTod1z4+VGE/voVp0O658fKjCf30K06Hdc+PlRhP76FGbGcNlfDL44YW+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIL3Q5tdjVFquGmfDL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObZSpw0zk8tM+GXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D241wy9zi+SJfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQzreyytfJIl8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+WxlC4sRoShIrKF+z6rSob3w2cNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkF7oc2uxqi0/r3f+0rH1mkC/iJyL/3xL7UpXBGu0p1NiWU2uw4BbLKQ5maOPezTtv1KA5pymO58Gwty4Lo0wXFquGmfDL5BU5tdwHoXyCpza7gPQv40JQuH45QJZ7ouacMKiy22qMb2K7dQ5r20Lhgg1gTTVed18FeHb+u0bPhxutxLIELRxb3kJwtJQI1zIq21gLivB3oVPd0ref7bxf/ztaYR3Y6T0ZbFIlVRPEhWdJU9TQppqzOx4A2rT3zMRx8k+L7tPmJLGIv7EDdA5MmLVDSojJ1dSRL5BU5tdwHoXyCpza7gPQvlsZQuLEaEnaLcQULoNykt1ZdH6m8pWlS/t0z8NmQ6kWo78/2hzU9npfGFIckF/KJIL3BJwCpHB4sPGiD1n1x1bFi9ydGy8kLmtDCJ+BxRBaZChEEI1O6UFIoYmCp24alKd0Q2NfIB226/eUoJPDS2+bA0dngho+0eQ64uOt0wanqYH39Qdi6iA5noXyCpza7gPQvkFTm13AehfIL3Q5tdjVFqA/6p7TrEnA/EnGF8J5E5Z2vcZQ7YYdoNrSWm35Gkll2A2qw4O1v71TrkKFPvnV8/547RsGtEdAh+SB3xPUxzKyeppW9KEDZoHar5cIUS/nERtc0vCFmMKqodLAhQww4rzfLN/y1+ffCD+OU9hy+7XqNeIIL492NFsLxdZx/SLUZ1wqtJkkhxi1fuAvRiaGXF2gXiEDk/4oqJaknK2OwgCWyslsQkl/WGmcr2WVxarhpnwy+QVObXcB6F8gqeyxarhVZTZyA/oQbKmuADdwsj6y8MdCd8WdVlmJUWKeRJQbrI+DY/nH8L20kQOurZio4O95OYP3WJufFxN8RQNA8VhUr5xsQhnZ/kyAD4xiXRRJPx2u4D0L5BU5tdwHoXyCpza7gPRlfDL44YW+Rclm13Cc6CGXyCpza9+HoXyDJZtdwHoXyCpza7gPQvkFTm13AehfxoShcPxygqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVPZYtVwqsptdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u5e7HUkD4APQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoZ1vZZWvkkRpBRf2Y2IL5HWiUDEPRdwCJr7LK4tVw0z4ZfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5teUuA9C4gfQZOmHAMMwmUPc82xXuzsc3pqSSzFKl27mczhb5BU5ta5eynupzZ0oCAQ/0ODXbnGGq4aZ8MvkFTm13AehfIKnNruA9C+WxlC4sRoSdmUupSKG90QwtJvLzTXwS05aSNr7tk4tniX2pItFAI22a6IpOmAWD6/YySKmccW7nKEf+Ocny1hcIprz/1E7jqJsLQXN2xKyLtvYB+cB5kkuF/83KXWF7jIBGBcoWKeYOgH92/B9wxAYRgLOVN4/lQQjgHLMt+EIAcfBywz7/0vyuJ/kltZQIprVU7kJiDaW9HkV8UhaWnu0QRK//H6U+CuABbkqPfDZlGL4gAvp9J3GCoUkixrkjAPQvkFTm13AehfIKnNruA9DOt7LK18kiN92c0kcmJWVsn3N9g2o9t1bGHmdwlsdTmGqyY1NhtkBBJoRqB1uWicbKVaEhHQglqZP3bLhhnwMohHQdexyc1f7CAs8sA0cS/podhmEQWua7TdsBFvqUfqXuN5fsxKaKduPt9mSu4a/WgfMpx9/9QGJWJ/Ux++D/ewf0XQnyCpCyj2d/xoU6Pdi5y8nwxS0NWA9C+QVObXcB6F8gqc2u4D0L5bGULixGhJ0pL1e6LfTUR7MmUuC/JvHM/fwc2hM+7gYMaRsulcz3lkJ+UPfRxOnyA9aTEWl9SkAuFdXZ1aqzMjxkjOfbNwCOOPeVbokTwt4q/qnvCfgeMGEy2PkN4WEqzVC3qZVTYR/MFW5XiqjghzMpcPQKUs8qOjG0i5CF02GZLGUvbkEMREs1IAWVH5WaE8KkdugcjaUdXYd7vr82FhfkSAqB64uBgd0hgb1iUZeQ0z4ZfIKnNruA9C+QVObXcCLe+SJcQPoW7CR+K63xSq7pqXvk51fXcB8PIl8gqc2u4D0L5Bqc2u4D0L5BU5tdwHoXyCpza7gPQzreyytfJIl88hLNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvlsZQuLEaEoXFquGmfDL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QXuhza7GqLVcNM+GXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2ylThpnJ5aB9H//9NPoWdGMfnUKVClQpUKVClQpUKVClQpUKVClQpUKVClQpUKVClQpUKU/HbLVOiiARkhLhL0fS7WRw36pcNE6v00sBjc1Ys5g3cgRb3yRLiB8y3sYg2/+VS1QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQt+7lM0RSa6i6wgkdTBKAtPmXFJsoC13AK8tHCMoCx9Vw0z4ZfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU9IzKVxUFOty6hEs9406L3tH+UCt42q4aAqLZCIe+R6JdwuQT61U7smEizOCZS352XXQ5tdwHoXyCpza7gPQvkFTm13AehfIKnM5udIw4rTBuRBbHTvykc3bk68dVt0MwjRfAsJQbpyT41wy9zi+WM0gHzJUtU9x9NhQ4aTeNxi4i6ZmSgZ1OXhFEoZZiEmoaW5JZMcxR66vXMQ41BSO9+wKztPJljUuGomvameSAtr0GTkd3rt6UIHRmHzcaazqeTqK+x6KxJYpRdgbUDgEMpDhBUkhr5J6Y4baw/PtLvEZffvAtGA01+V/Z+sBpAuQ36DPopIfhaCqpTfydSQpP5qWBCJEri1XDTPhl8gqc2u4D0L5bJkowJsY470QhmLqGvK7w/I8PlhC1fjbez0MoKnCySLEdBcda8PHBgTMEoGGnXP1QhOYL5UqFhPEVtQ1NQgcUBL/I/n+LKjrn+qIguJfpb2uzpOTF/Q8kAhD6d5lUE4tyoRJis4WueNSpeMTVQEuceTd3jMWRihDmjC5LOsRpkUgjx0t5/VELPeFhnJRQPttYs3MODVwaSiSjIWBG8EOoWE4pJ60Ux4f+O4D0L5BU5tdwHoXyCpzd67JrskbsqhqWN1VckIKJtcdFlLEIiGdb2WVr5JFiSgnpJBmw/ioRBJZfZ4NhLoyk4Is5tOQMUxhFoPrFFgGmCKKc11hTwZDbN1fhQNVgIEXhDoR0cVE5NWbPjLH6xrm4JIbfboP5OlOEVC54oxzn7r4FhBgFTikaemswam8UTcrEhdei7B404itYA2Nm15rhOOV2JfIKnNruA9C+QVObXcFa7SkMRMIuoDljiBgNxeNcMvc4vlkV96wl/kiXyLrTGRXDTPh1LUkS+QVObXcB6F8gqc2u4K12n6CRM4DF7sdSQPgARsgCb06Xgl8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AeY8hummF4eBafo/RD8QXFqqfICOxltlLOiF8gUB84EvlenAtDP79REOtsXyq0c9L6uXjaltL5VaOel9XLxtS2l8qtHPS+rl42pbS+VWjnpfVy8bUtpfKrRz0vq5eNqW0vlVo56X1cvG1LaXyq0c9L6uXjaltL5VaOel9XLxtS2l8qtHPS+rl42pbS+VWjnpfVy8bUtpfKrRz1Jpti2YD2EkrU8DmIhaQ8VY/Gc72A9Pn6Z1seY5YEYtVwqsptuUPgR+dQpUKVClQpUKVClQpUKVClQpUKVClQpUKVClQpUKVClQpTHaZPm9hf2+Q1bC4tQZJEvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXy2MoXFiNCULi1XDTPhl8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIL3Q5tdjVFquGmfDL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObZSpw0zk8s+43FkGkxwv1XKZ2BB6WrmeUpG1sCU/LCaHOT1jUE86rF6pwm8otlyEVkoO4O4RxMzM+FRQSh5ooMenyUnFEULGGR/PC9le5K2GxGIrBTlnSdIctb0wBpnzy8mJc3VNuNFTCk6D52NLLrbzSlwfDNREtGMWFsnkiReqlC1ondioUDuryCpza7gPQv40JQuH45OFKLpftJeS/0Q86eg49ux/XQRZML3Y0+m0bTqseAkB5WQHeBpQhLLUSxEj3m8pr8XH90/55s3WEYe5Z6NK+/V2K7b/SyJ57lhnEdpy7D1Xi6S/7deWCXc28vzYfkbVUVaR1VwIpHEEvKed+ckb4iP7DgLRbc9/pml+tIM1kBqX13zM8UrCq+Y6e/u+1iLaI9wHNvkv33PiLCcrOhaI6SJhNbHYl1pX3PVCjhlp8y9iXvucE9+uuD+ie19aH7Bmiueemh0Xr19RyqI8lvyCm39taew+pdqMfTEHQigUPjcOxksC6XH3jTwIaNG8AwaNhpWxMkIADTc5JBJYzGdFYqHVg43eGYGSrWPqQY3SyDveqLsOvODiwpzHvGxNiu+XeP6c5KqLgjy3ITdXfR1PWHPawHEDKrTKkiQsxwkM1KLnV1PKuVuxlo6gL4LcBhKx04Gu0GHQe+V5Kw3AM0pHWfmFU4aZ8MvkFT2WLVcKrKZdNxpVbzVAHeu+zSfAEZJIh1cCV8ojLXg8pJQHX6Dd2kuh3rx3wEH3//9VxZdKVvGS1g8IQAmmraKTM9R40ZdKc4P1MtDJfY87Qa8OaUVfrJxE1NzYYrrscn61wgEQKtU2CGE30zcqxaZWVUNmOqLaKUu2dg2HLNOjbnZKyPVbgZi2L5A7liqQTSjkjUVCWLEXc4N7qtFy8+eGCiV6L3EfJ9O4VcrRj5Z/NCmdJQj7dxCKPU3+el0aIA+TEv7Vy2dkBEl8SXQwxh165zOqP54fHazgAvgOv5W6SSea7t0aIR97y5BJOBGV//mCNaOxDilyG/mPfJbr6zs4fW2iSTAJkGD28d6mpoC1PK9VI0M/dfOLfRZ2ZfOAnGz2l0KReeDs802yExLgpK4BWnfbwi7Us5fdPHV26kcPyKjFdGV4D0ObXcB6F8gvdDm12NUW1nXcPolhINt0ptZP+zaarTITr75hDvnUpuYJ5BG1jRfPJQHLXNjPxVg74PMsiiCOhyU6BkJhNR6J4Z/7maf5YErLUc8IBM2T6OYrlSyE6vI6kwhor1Go8jC09/GH0T6U7SYQp5eFFK9/Ts1Mtr7OmFLVqhY29QVObXcB6F/GhKFw/HKCpza7gPpESXyDU5wtcNM+GXyDJZtdwHoXyCpza7g7vJEvkFTm13Ai3vkiXED6DHTeORDmE1bYRzAecuAj+lC4tVw0z4ZfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5teUuA9C4gfMtaCWMPIkKOdZAHj2gAP60R+bhlTodzTT5iPQjZ5qawW21U5Wb8SS/pTM0IE9p/qpqTIb89bXQV8WFF+3BFtdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcFafQvjhhbs9fhLaH8MqO+cXv4Ow0yQHYrB5zI2/F/EQtSy86BrmT8Mp4x/PawUJ2JdAJzp6EHIdJBlb+gD0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C/jQlC4fjk9Aq8WeAM77mWIwXFopTeEyScIHGeIVR/y2HG8B5qXHoyC2ZGszBQRhDG3G+qCZnYUwtMoJEvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0ZXwy+OGFvkXWqa84WvQYB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13Ae3GuGXuLIhDuvhdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4BDYXS2gQ+WVw9sixII6ZZXFquGmfDL5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+N2CzLVARk+GXuCX+G62+7bVcNM+GXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqcIRJwfQWPwNBFw0z2ur4LEAelCV4nMzlJcrVTFUxVMVTFUxVMVTFUxVMVTFUxVMVTFUxVMVTFUxVMVTFUxVMVTFUxVMVTDzf0kFbmUF+o6L18ShcWq4yj3CRUSrBfD7EspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL91JbEspAL2zRa3Kc1QVObXcCVpIl8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+QVObXcB6F8gqc2u4D0L5BU5tdwHoXyCpza7gPQvkFTm13AehfIKnNruA9C+NgAA/v8fVAAAoacD3fu3+AABVA+HKWIKBsqiHLpOmDpULS0t9wVCR3Nw3VJWmzI3xS4O2BNk1xwgAD/ouoCEaIZ5k5/xONm5mVfV+najcVVK1jX820Pwh7UAAArgA5SbSmGJJNNXUUUkDX1ZAAAH8ZOWSnxlFC/FhkTwHSE8rTb+UYADd1iQr0ibWUuF60vnX7APh6eAAboMbQpTTK/l0ObfcuM0XsNYK9owx3WC1nUTzTsRyre5ZGRksKWhvXT+VhlALZST464VQ2Npuvy2fkRSOW7wAUjf0gPgd0BhdMj+CX0/5w1SgcQjzSpAHruRZABtAC2bV6LkU6rPuxL9psCpoch5ozQaaLNMC+FbtFCdKCZy6v1Jw2HIY5pxs6/7df5X77aDo1Dx5IvTJxQ2F3uxodMceJPp5LM8UhxIKygr4Qhna904dPfMi8BZ6uQXCjIk+gkYhEp/Q8RKQXFzDmBLmWZ9RokTntyYLXuQeuCFqCvITDTRaucH7BrCop+w0VuWQz4qPovlh1L6wvjbyQyOAP9QO8TgoYDBZ6iTjlc/5b/qRR6kesCqlaKEW4GTEk2sPv+Qw8HXUxPTKtKwulvptrsSfWgcaNwN1WzSeWygO+khmLC7GuMb0iLSB2tJ6sDG+W+0PkscYR6J7oltB18FsXtYequMMBEQbpQ4LWAj1Iu1Zn+8s6MPemJjwd/1WsbCGL4986xFbc2A1aERrDd8vW6YqptJYcxJhVVBkATqx2sO/rjdhJ1nS1XBtI7AFyKgXdeOdSPWBVL8JM4ohshRy/INvSloUas3KpyQamOerCaEeB7xhIO26Pu7GAQw22QOD6xaLS/m6M8gvjMz4BhmTAejTGY7thBLHHM4SUdJlAO5BMYYAUJgpPClqjJRXuZtEeruP8K1SGux9jSQOxJgkJ7swRyzkJBhBXwYEnQLLguXifqZ4P2Wf6Xd0/eSSwa6x15107KVuetjr3iej/zWuDjRzj687aa2OyOIMV0nGO2fKpVelKAyIOvN1yPZagoWwBkDLQevVq2sTBMCmhZIFCfdfmV5ByA5HFfz+TK6jGGFy3SbfsKFEf9XOOXVglQXb1+C61CTOtSzi5qPOwLOipSWempEdhkgdp7LC50FKQRJnXFhwLB30XjIZL5Fm+4Eny1W3rPKkMZEqhmfBWxG9apsJn7xc2WW2I35O95a9HsV3469YuJmK+ouIT7nHEFQladYkSh4KX4iymt1VkYjVyvmheMYcq3McusO78zL/pKkpz/zfHQ4s7l+nW1PA0quHOyOVpoT/K2flWXmKecApRieEtxxuqKPWd+tfzuf4gdBvGPMJFRZHOe1MPs6PFlcpPlwSI02F7IKgMcSeLRoIYaT7i2BrOEhM2+AE/aiqw5dMPQm3UL/pBMTWntPhY/YnUNVQLeG+EJAGTaZdQwwKfLGBE5RtXJMSnCrZF2jFc+Upgs0w2zI6RKjc/e2J9A1Fv4FhP5iViGsFaHzyuOeb3mKwOPPc4r42dFNT+CZFxtWbszpUeAHftNWdXcUCJLgto77cnqw043WMlyXedZYGqOS4oWLaWEYZdVzwEO6nikEhQ2MStIVoNsmeQsdUybtJRM2UXW1/OV/phW/tSwr0ILh22zgEt6A+9IHVAUVzmcUlCKFMtxX21V/JzsPy3U96W4bTB7efd6Z6SzSUfpEiHV6IspR4dNTYb1frF/5oMWMLc0efbTslBZolXgOR8epYDE91ZbRg6qwAvjO6v+FCdSkt9KipP6GdDq5liaUzMFvYsPaj6Ne8wNR/8TKOCnhGb1GsIQG9II//H2uyZb0HpJARGBy/P11hXxvkwLQ2/OK5Yq0f6s5YEUeiEH3K1R5lSXcmv5jNFAybsTqTH3A9DWK9p2SwLb9iByHgvXu9YMQPcoKBA01DPL+nyrfbcuKKwJD1UsbRgq0/dUl/9ZxZ3ygZC8MR3j7q1GMrMNZEJf06+2OfchiZSD+t9OQUqo30ndMsnXL1p89mIhey4MEjTM3cDMkNAwzrMF9R1kqMLjefPmEVkvcpHalLpR9heNJoWViEccxwAYi/1iWpkSW9Icm2R06twM/fFalD2a43LQd70xtCMO+bdmwkf8QK4budojNkIfRbHQSP1KQ2c6tzAPWvTKtoYRADOl+IUeTCsh+l+Z/KuGRXj0U1SZdOl8NBw9UUIBfzhpuzv33WQ1vrSbvRuVM43f1LaQQBFRFhGTqNOsBtqCe6aaT9vE0phNkAp+cKwUpiHuJV8e1uPC249CexSeh+rfu3A9dcaEdkUjDnjTVlMccEPQRjzXpvNzkqGxeI6a6x1x9wf3bHdfir1eHp4o1791V52C7cYeVxF5qUacZAKEYlMDT/smfite5CB8IqHaQ28Q98Hv8B+OzIBV3wTR60MH9kYzXhDRBUzqjsnjV7pq8AmR5yhrdLFe3IBeaEIZdBUpyMa9F2fDmXYPrfHjMIWAd9HNMqDinkFxhvDAvgKsr6UmHfXp5E3Igpi3VgxJ1LCzRR/kQV7lT/gL/BlB39j1NUC3gaAf6Q79LvCre3xRkv/kEMdLLVQHmwxBBzsORIn964dj3duNybRAG+BOn6GloYeVb6FVNcsdetyv/D1ZP/7yiY5JK7SjFeQi5jS7ELipUBtkkf40h5sEwOr7KIDaN1xaAuPQQwfFRtxH0urVraHWQM24IPjY6C49SU8s8LEYGJeEOY9eX/D3ebrZKvvjRlklRQfcxotwJue5eUTHSvoCO7NVxyTlgWYCxsV9W7MQfl8cxD/d4M7gmwAbQlphs/23sWVeBQp3o81jU9Tx/T0mM1572EuJA2sUv7TS9LiVYzHJ6yBnroZS5caxpzFpV5hFLl2hIShDM8GxCrIAiPi3xfI2fV+/lRzxe8sAs/oJTReAFv1b4J0v0d6csyHHFNM/coyJg816G3bQHJ35jRS/uJ3goqAClzUf09IbkpGtIioja1gsq8WPksuCnkrko0Ovm+cJ3A6Kq3/QcsBnC1sz8FTry/+vN47kv+YEUrg7q8NpBpN+2wx+8+owi8K9860fCNm9U8GkBshLkpohXTfRdTKsfdCH+mYKul2uOjjPf4N4cxi02iqPWt9QGM23lsssV/BR19AoQ+X9EqSX2tfLTsbAFPPIJUED5GNOAqFQMPdJhwCZcbf98hk19+crdeL89CFsO80kjxkCN2woBC4YwgGUD2W2Fg+Cy2OCwebAsBu0CADHDPe+nn0qccXxyib0bCUc2dycAqPRg9n2jIeY+y5m4eqSj5ZNMRAES+iNk7U9pPjxGkyIUbWEQqAySdDvUqoYaC1s7TrDKUKJMpzz/UvTXCustzAukUm2Y0pkSu9ZaFVf26kVtZ1v5b5nPbzrYlntkuOwyBQtMkug0aqKkimSYndFAZGksTBmV8G7DT93+oKCRYfKN8fh6B6dbf9f+0Tv8lRDlZw/Gzr/HPXyCYRwlWljO3ZfS8RRue5q57Kgh0QQ4PnutszK/1sSWJHT2iyRm1aeicC9swppuxTMTVMUHJuRSbehsC57Nq8lCxBf+eu/eVTETTO9yAIiR3LMScYr8RrfZr0/yB44DCekxnUFDt8reMoxkOvxhruNxbP68z7JRn/I1LfdD3ZO/6QKiCYkd++wrg3nVaZpfNzXdhfMGB2vNoT1B/Jzm7vYUiHiIto9Ov8aAQai7NbGwzGXA6A04TF3atjB64xCNi+z+VHr10aJT8+QKafJhzkhi0JoS8YbqVlXPwDsWih6jSGxyJD1aO6TtvX6pSpgqQqlewMWXXnIlvg4pOdskkBUkKnrRHKL0X5+3oOsP3zIA/svIcIMpG7pfb0htmFqDzqUCh7czM302898BdSjb9c/HjtbnZpi1HpXDP2RE5XMEB43QsK6gabM/7+vJbDgifeakwAVXJSuYlITS9keSMuDoslIiOLNCXovJG1bUtodDk12TSnFZod5/3jx4nnSl1gZDEBdbrjCjAdCLFQvQoOn9Z0sCmC6e/B601vf53HePlj7kGUAV+oahpjP1GFZ2Y7Ga/shQ0vjnuKqedcUevriIxJdakKYN4SPB4fB1rJkGGRmAWPDJwBhahL08Ip6QDPq6mAFckEZ3Po/qfquyT2iVpKeTYOFGP9tuQuTJkXusgQ33jkDvjwTViaEmkQGTRKvrpQ1ti/h2aEqvzQGXzxj9/gO+iKf/7lzs8uteMDJOsKPz63oAjqDn2ROfxuwAbXnlwWXBNlQ7/RsSWXeU3l3M143rjdYnFUgfZhfcAYISVcwp80H6e11OL8F/0WV/s2+4HCBF3QJyjW1ec+I+8lbUw6sVYXcioizNkmsoEPy919NN3I48Becb0HcfiAS+DcOmTndN4wfmAsAcGwl7GqyLyQ0mTnEcnx1PGhp9pEsXprcvDdtuTljTmpuYb3+j+sylupmCfk+bxgYQkwuNMrszR9TPnaPFKuqnNIj0SQ0Fp7OY1U5f+fFfdeStyfWVaPC31SWvCLH9Z3T4vRT2YDKNsX3JrjYpvZZ0bzHosRbOCCCOPnb43j+RG6Fb+9r3d7bxN/QQa3T+6vsgLlcWdPEsaCe26CUAYo/uKiLjLiHGfeerTpKm2WRXMY20Lz836yIUzEr7dtTlSHPT4c5A+z35ykdMzK62TiRseIB8vA2qYZ1k4xRc3u85iRK3jXxemWMwlWuMfNduVdNXQ7iwXm5r4gmIdct1Ky9qSggS9bjg2nFWWZdrcjgoR8hCIGj0IHJRPiWikJc2OlUig2KG7iBEU/QsCau2AJYdJzwnGYS2vzVB4Uzdl25kpWSTxc1NtUpAe78dC5mor7m1vrdT+icL4QE6ZEcRfWRD9Tvfvsan4JW/pw3H4EGiwxbREjWV0NwB4AAooYdpx0y7+P+WLYb/jLd9pKH5p1F7rdBKxCGVBMaQRxCitYGqjAAAAAAAAAAACPiIVGFxQ5Cys0HxsQthQg3unAt8cLlgUiAzCIavAfAoFtk3SBw+mvdcHbfZKV70EHwF3aWU6FqvLaEW3pNT9y9jjzaxPpVFoPmkGWJVpcPhzXWGEQfySoKMCfLAsirkkAAUXdi2uwECoX0k0mrwZy7+ICGnTKmMcGUQftMdqgDlyjyXBSIeyRuvkeAJhHDson3p4vJtzeoiu831hWqVK8GMvmCPNnU5sgAKEhUWyeMVPtluPsHkRUvIueiOxC3B24sH40QNPZuP9gb5drO9KiWsercMgwnT7Iul3XKjRhiAAewe/Iu6qq4/enzFBCwwhPJWusWZTdzJ1I9zZJaM68KXF6EjAHtqkiab3nLsWWcMsNnSSZVkve/NFDijKUbEiMDJ82/+i4m5S0mff1FClYqVWfffwzNvJvcHDb8Y6wDn494sI+/fTCWP3khH96twS9r7ynlJwnpzwfLwIwSraSrPvv+sVBiM33WfVP0KQ3GZOxUQ0aUJQWBpctfGMdF7yOAslIgV5vy5tdMZPVcWWPM52YMqmDJMMG/EqC8YI5PQHOovyCP3S/iS7etTS5/prsgJASBbywU25UB/WcPaeqKr0rJEa/LQSfmHaDXzHgfd7Nb1aiFP0TQJFhotAxR7DMKUhXgy2NEBs0tVBK6jdGDV2P7bT4//kfLt8fDLNeueonfkTSCP2kwcW3itXEEkx+99CyoshYaB9X+K8S6qVRj4oFiAQZBlXHayx4yH2RcwT0dkWJuzxHDt7mwUBOp6pXzniIVDflib54/n0RjCNLbZtlNxBRk0Jz24mok3DjHNvQy8EUrRoi5BYUZKiDCXyjEhRpovN0FmkqfgwUW+KaqxMVXj4nv4pPF7BO/UyQ8t78n0NH3vqyvdBa8PGnwiolHV1ky/JrptKkGBal2Wr4s0EmhYvvso+R9fUQWMf4FzK9ZWgNNbIEx8iFnR2J05YBkzKdqTa6t3bgsTgQpPffjEKrOKCX2epNL3F4S9XUW9nO7M8nYOjHgpINFdomYCOEgDYaG/6TNEH5IyefojhSwlYnue4/ILUG1U6zl8OAmKzsKTY7M4+/LbM4OiyA74O46ymobEr/ibgl7LvrA9jp969VVG+rZT5CX7LRpOnsAJnukrEQqj17GTHl2TaxBuBd+4wxg/46P/G1cBK9tpG2A2NAJhwN9QS7CH0NFdiBL8qFXKvznQg9WVSUzG1EpJJOwDvTuRetnXW2+dU1+3Bqy4JA3k9HgcBsPX5f0OqPpwbUzCChOaFMpvYjajJ0zxyAaPwMmZE70U+3QsdebWyhqCQCsGqgA1AmDIaYkxBCx99lky2STe+was4jpRV8Q+JaBN2x8GSH0wtiwsteNmPhDMPCO9ODb0lNoIjuOl4IO/NV054+/plkSQpTGkbKLHoDS2laJhXyLoqV84Q2bADn4P+utBqvt4zZ9q2eM4OCOpTVw9otpZuatVBaKJfllHhwWjjS7T3e2i1Wf9Tw/F3wc3HdfUyEDEjCDt6K9ebf4O6JJx+DfCY341ajt+QBD6JCtrQeTSolhcwV2lKtm3NuGO+AGthyNJvijBQP/s8yi/9obRVvv+Hwyybg3mqR3jwBAdbCnktvtv+dz019piOiqHS9GiaiBH4F1c8akafa9tBOzpGdP5HBF/OAj0UTvMArfsRaFSnc3vD/PRATS4d64aVoNdzbXke7K8erXSI7SObr3qqH4V6Is+a7T+EvPDUWbsUH5LwLhJVXBY3sMVJxwh/pAW4aAdim0bxf0G6p/k3D7HIFjOyi46baAJU8NpCv7Uw8c2YAWUUdlMecZsbrT4NYwGQnWYBgWlqluYQ64TsJ+3qbsPO5PJepDFMpBR9OPA1Wls/eIdcKv037Mece8vz7dkatK26lhlyn1ATq2zO3QypW9QZnNAtobpLPLLcLjIkgdQ4gGOhmM9jg2oK3W7w/AeDCgivF7jcMdFy3rMiZ2eWXWVb8l8DPRkf1YP3QpT1XKIFHMwLCCBWqrM2iaIBgwy637FF4PvM0vFomXFyPsuj7W14dpsNhqhupx1/4PknC/gT66Q6xD5cNT0kF9HAmVcmSr1K3iJDla3T+G1xfOGwm2gOeZ/awoOcrjE6MTXxBOp5OqPoI5rTN3zYGf8nUSGchreTagLxzDnbyT+CkOp0U6U1RyeDuHVehJzq5yhra5uvjqijjGVyfLM2RclVQd7IXVPY2JufAxqVPd7jZt0SV3h2YH8L7fz7BsO57M8wHRFMEO1ZfVODSF6UXimlc3Ce37fvllVV2XLPQiFd86lJSK3f8Y4jeg/ubY49tOgiRUtHKm7thb7mdRjEK3VJmbrKLvIZ2z5WtbswMxH/2f46jvjaJ81j3yBs4PHFjjCAcevhl7wm6SgHcf3WN3Y3kXJkA2ZqpTWGBkl25mTNOYDcDZsG1Qw7LItXHGT91wlY06fBmC3k4YDbrogQ6uPIX7tJejqH4aMVTRtNt4tHbTC7Tr6CVTlA6DBBwVgkDRABlpoETCaGx0La83Mc/7FgKkR0leeKYkdMkFJrv3UMjrHxIxjyAnNYQ3X5JrtgT3r6eK2niR4PM27bGDY0TxW62/a+loZ3WpQ8p40AJv1lzsp+bHXl+MrCXAwovahQgf8El4eA0GB5uPkgzzMvi0uqWCSIRNfmFVA+V0yhd4Ux/fmkuKCHi9U08VWzB1tbt5uioTG7L6JMPnNhWhfNXDlxwTzkibDPdMbr4Tf4BokF5X5KTwejqvLbOM5AhflF4SjUXr9E/F++1Q9UUtHTdpjAd7MvXmHSfFTn5SA+X35m4GqNGJE6lnfHoWJ0zdbW3kAB6Y4CJk5myqR2Wp3brSW5KfYX42uqMHcN0Z/VjdlGfHqZM/BT1e8LmCG5gbsvTKtjebxpEwlrdHvzzMcx5dAk5/PwgtM/cLI80kMIeufQkTRXiws6Tev+Fypf4txbufnsqTeeH8wj2zZXH6Pq49w+sYE0OxsvBMauHWJnD1JpTwDZN5DTBj+0QliBl4Iu28ig2eDJFFN47ydpIWQ8qiKD6RBNiQzk6a7OFXl19iw3h2p46fFlkes1htOCSIe7dUHYNK1n+6aHQm41ggnl/+rGMz0wDK1WjLii8P4FkHpB/BvuJKXZ4AFYK15NfUh/jQwi40mQtna2X9T+UyvqmKyzk6XheUam38kqPm3eiJNqUkYzvK4WeNn53nzMSzKAScJN8K5c8zC7is0I99ta/CQCHU0p9pcO/F/UOwLlH01dvW6/DJqHfOdk1S5cjAG3aplJpVukql30WL5RoWcStgzWSFTFc3jg4CY9Uuk/jWu7dLh6mA4UlX4FOoEd6l+rKCAlG0Vxz4vDVeRpETrmB/cDNqboDiCAt1GIv6jTwxj+AF8NpIZQybYSFwdQ6SHE2MKyXKNmu0jiOHlYTqzRFALL0ZwelJyJXrzszMFmZ6b0ogbHJyQmgjW6s4OtwL4jF2VMTuV+wr7zkRNFEx7b5hiJdlieTJpOe1UEYYdhuRNAKgMeqTlZNNUEi7flLXDo9+Wj2nOCn7LfMrXLL1p4oKzczMg20CnRcKQ74wJi19NlEnxR4Bh3n03g/iZzKYTISb6ghvGsi5sUpS1tHquWaEiej/HkDlVROJ+BQAt6AQ/BHkkg+g25DzFiNgoxj1b+DK4RWWOLrATS4KT8CnLLyJykYifAkr0oi6WJkPuYCJpdPGjaxL4W1TrYREs8rg2zNvaz8guOZ836CAfrjq2BisD+gGYIeLe2hyHJ4D3HzlLqFTcse1s0gqwWKNqeTcuTB6gSYh+n8c/fa6MwomQUHKNyLaYdVPYQCf768daAiEgDmoVj/RhgXjbIF5wIkVsFFX0DFvnxDxW+71ifG9l3s/pFmPeUl80UKdBnU4RKxBxPMjSpGkvP25XGykb8ocvgkL+qsmHK0/niFOu5lG/y4cIpyUpcykFe4SB/ekAWhgDWlioeamqmiQGfNVaRLyIz/u731gsShp/8B8XQE1thjyrW2tDNkDooAdcFXXPZFDO+69kV733zEq+SVESoh+KidqiuLX4vroA/J1H/V/eakDSxDHvV0EYTN92Dm0YHHyiRQj7xOhjWrlQ59PVLrYr5KEbZmS1ZHb3T8Jfwyb1QJ9uOHOiuubtHyLqtx90XlWjY4QjRS8F3tn+gtN4oiFGsJcVxm4OKBJKDv3P6e+VljzYv/KC2LWAw9dQCLQo0B54h5Bz46pU/aglkDcbgm+xoModut/Oyy9dYW9TdkJcffNLCpg7sEfT5q5DPvMjaJgQIBVAAN748fvki4J95fIOVINLA6yiKFDXb678DDnPQ6KUnYEeiAianol0UhHsCZ1T6vPx4TFJZGU3Euc4BlCeC1Tz/GpSsdJ5jurOUaZMbV1vXQLYD+VvBo7wKQrXeY3CLNe2GtRXl50QMTakcoMV/xJqNFLIm5ZjQ8wxju4GExDh5eK/CIsSZokOgH5B/rEArs+UGRJ1Xkw6FNKx2OtP+nSY3pYzuPrL0LuTMHl+s2kVwVVwp5GvdpsUzMXmE7ri9OdCEMfrxJuVZTaqou9IK+Fwx53URClVwondKIjypwy84hHMArKywBSCwXyXuwro3nJ6eojhvQ4vibpOodkJ3sWqrFKfazivqpuls1n5Aqh7BRX+54hH/HkLPfmtfPyTNwG8gvYiH0WiEA8FEr4zDivYi/O2IC8vl9Vw6HQ5k8SYxSr71qofx9LO8K4E41wqBnkCvL3fdPGmaFq4N11EcwqM8F0Z4Q7Swoc92y2EBCMWVCj02wvj/TA1T2Zu0EAC6XR/zd3GZbvKBszlYWYPLvw6815d2PXmJZgnS08hyH9sxiguiavWk/0gGj4xZ701UHP9YCy6xFBy/04PLBK/hQfjoYzh7ZbJvBN6fIugk0Xk5UJ3fbitUL0KlmmGLqc1QfhBBf6U55nGAp7YxKveVAQuHN8nSkbGLKV+6PVcpYchqpXWIQNWBbiHvFclwUEdLqt70fRklyhTiOWnmoEJNy+pBAUzBepDqDGSZko47aGYO8Fm3968QOiElDT2CKf4KnJ5PW6sims+vMhuirMSjqVKa6mvA9dRFNWl1VI0sUohfg/4aDMxITfT53X5IRNSl1uAABgNqKETDGGU4XD+giB/6HrvRl+L4nqwgCuVcuPB9xr1pqrnP92P1zFXPVSxxLG/FlZaOwDzLznoyvJ9yqrT6nCUWaR8jsbs1gYqpLhDPeuDerofwwABfqGgQH1ZYnN9SiOASp67mEePHzRFxP3Q3XwXG2PBGFh61P3lY+sZMF8BdI9yYg5h4Z22804UKQA4PfEnrywAbVl13V1mFOJe7x25gOo6pszQe0ZEkrOMLpbGgzX64AAAWYXTIdWjxbrFPNX82/+04eEP2IDkX8SfH76cw46rZQQ9+tp/Hc8S385gZ3j6paOmsdPJp0UtBIQ3V1nF7wUI59b+wlk5mvBMBrHF4oXXX4vx2LHVtygDQZlwSCMmHBq2WrpyRUVmLy6b9jjm1TdL4NSQGSmZEmSVUZyTvi4j80osLd0dB4pbyIEO7Rgq6yFPa5GbAoRCAA4RYEnYdnc7W+bdA5QoLACo/TlnfBmV5h0SDdl5Z88QcrEHbM5pGinp++R3D1VvYWj7I3pD1PixZA6NeKdF3y3Oo2rGi+i+MRChDTfy/MF6TcQVJ3yiI0Yk6Cix3wfi/7ML2tv57BeFQvt4Ndg3T+w9fzfZDGnt1jVBurP75HyHFnAD7WlqZQE/twkHwEb2TBxHNWX8I5fAcSWmTAjd/9WWN/tKJDauQDsbMMtNb6syt7uvuzBMz/7/LAdKUtuetE5lKLw70xWrrFyJWwfcCLrWcCqEqorvMjPwaSMJm3iYtUQluUadPRCg2a20FvWOCsY1hqk8EweFrwSHUX7vTPUMxVdBiXrtbE3dbm1N8wxz/qr5f4RZTS8Lpwl4jWW+H9uyZH45hmPiSQMGSdMu/Nuttgb/MW4WBQots/gOhQuleerXFUP2eJ4WQs/MiQc0yv8yqPA4TVxjgG9yi+s2xrxnURUqjzSx1AzBejsXKXkTQgWVunTVxgJOgvyTIePKvC5sAN1pnAvF1+cq8cp+JFzMXSNtK7xgI5L/YvgHO42s8Y8O6k2qixbq3Kr51luNnZV5OaCYHdDsNHiFZZenK5wsFaFKn4QE+v1Dy7xrhLh2693RU6sY6ikwQLc7mRm2novNkWv2q84e4dl3CrNyny4RmVIRMkFHsVop1LapDdawxp055OaZfCHdbHpUabw9/bcpdNWSktiVIIRbCg+ULIdkVwKIMasGj2MzpQfXtmYH+y/NgUKPhwi2Ii/h/t7Tq3y03+6hOfaZ/V4ltEyFTI+8s4OHLfS/J+cMVNyVjl2rU6l+9y20NUAc4wQIXmb7nLHUt/Lal6odEC2DKNGidMBHhx3zfK0lQ9iP2zuj9WaOTubGLbOInVhWI0i6fsuHpyQQNBi4go1symcg5d6/GYH4sGnfnSugpF9v23QwtYwRUYPJzyzGUazjkTek2GZBabTVoPPeJ5LPI7Mc1sbVgZHvETphtljl+lg8CvyeQskuLcbOXDX8KZEMIlWQDfXnF51WrPbTPBP2jZ/WjnUNU3s5lUq/MRNA6l9gQ0ERf//zRf3cogr2tge/3CUSENNMKFVCCos5WNKRB8PcDnx07AuhTjkYaOqWBaoIItmA3gd4kOeVBbksNF03HIJ4F4gowj66c2KwezGSeAl2IgZTQBejYd4g7hpy4BzBB5KXvSdgpwF/RZiHBNFdm36/A65Dz0ZNSIlD17S+480gF18zOSMnaFBhae2T5n6o7Q0nIWmRHXlDeRsLUWhRf3ldESwuLwrhDCenkfKbOHBvdpc4GoRwmetD28/ZL9AGqcuYuYzHU803dtOK5h0Pf4f+MiQ5YqXYfKGRwMW5T2U9G5CX1SOYlImW4Lku5aJIpu0MyMps6eoZnoOBEyi8JJhqJvSGww/K0fPu5a39HVE3uO0ZvSFYgOnbO7xi9U3JO59PMZZT+XgJlhHuJjUl5cAbfc8IiW8lT40egXTkiHqPGPGi8/8nG5IAOWWlF214yp4AgWaBcox6YfEDZENW653J+gWPOCOHGKLuNQzCDS8EORmNeVQrLqWoAL0Ybm/xlGauwQfo2FHVhvkItIqQc1dwDDCjA8eTuhO7v8Ss9aA6/Kz7AnLfLiFd3g6wLEGYO7LG0pfHvHjUyJcfHrsXIYP8MPUQgWkc9fHVHje3LMQLukd2F/AXRHTc8zrTuVvmmgPWpR9ZLU3qNBKpU/Hm/DzPqXBVGAMRUGOndahwmUFtm7ZQpoowkP35mQUlwHqDLPeF9m66eF2jDDBvSUjKLn/AOcrLlVP2o/wxloJp/QJpmeqqVH/R/N8rkYDsdLCk36RTJqfQAsVY/YrXK5ZmnipCIAAxmSmCvyDdGS36X0Y3nlcKSiJmWSkuCyTmn1SFeZ+zXmTjDMCzXXtCZKFWx/xj3JoM8fRliTib5b/hAEA26UuReo33ELYK2PLWMi9RqQks2uVdfFEXQkf9+/IJwHsPK6dtLztdxgGrYoO1sl2DzoWU83qmcdYSavMTpdX2KxX75hiukhOaC5iwVaBP/+MdxXveuUrp2Pv1YUSCjWGLM3bJzY/d6Mi5nKGlJbNmi42X9XkcX8gyo/QjiQGzjTquadpZJhyUOUdsbiQeJ9QX0tX9sgovW983i5EjFXJaFyn/z3m0Xot+CPgnYljAw5QXEHxvVydoR+ieqQHgAHBIDiETLGdHBtqWVCucb2VUboP2kroA7301TdwLnHlbHAZk/JWPBTs0r994CyqEmmxUU6BEo+0SjJEC+NYILVF8YgAAk7xEV4Ty+qMRqO2yMMH+Yik9Fy+p9+dQMpo4jlH55x/6Owd67CmtHFFe46DNy3warIHqvvPczzNmZia27DCvLdldyjAALfcVJ2sqoBGOurSq3haNrslzVm7nQTHILVEYEdRUrf31Bs9PrRIv/GS1NEthIBuIqV11GiMtNrybktkaHdBndf6+jfGL0kphE2Y6cy4D3/zSALsyrfx/4juAAAAAAAAAAAAAAAAtubYB0AAdX4UkZbxMkAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAC9A1GoVlcq7rKZga5O3rrFP7G2u+fyS2AQAAC/9pADmi61/OIopaWo0T6kiSQ5F4jHFYFVedoQSng9UpPOdbZg+pykDbgWPM3OO/7Zv7b9qK13Bl2XpE8JKUQ9uL0B4vlxJI5vYjYQOqKF8S5MT1RSCSIRPz7RMBM10j78VLC0m/sNCtxOBtAkrSWrEh0PdfVqdN56BnkDkWh+nGcKkC+I7Ep8Wh/Hy0dTGhXiYPS3PVq7/Pm+R+zO4/yWLDyjfON6NrPJJoqWq5M/2KXtj88ph5ctJhUW7Qo/nhqtqaK4+2BaWWFwMUKHQjT9kic5iIOwuP5ncQAiyzzU7UXLc3KPW6fkzbkoTg7CachG7Mcl2ibgnAougriKdSOAZtCmVOYpas4Pb7WRufEXj8q3B6qHgqmUnIFs4/DrASPUhBS1JXdsQnHBjrUURUpYq/YAMotKnNcnetAsWa1o1Qvv6pW8zFiiTK8yZSOz+VNm/2+bKZ/em1peYeBKYI7UsN4dSLmyowSNg9xW3B9pgPqyPbJA9nWUgrThkTjpxBzoK0QakBL+jde1YLIJUc/cNpxU6tS6IXNj+PFI+W9DwjnD2WigauTG4De59zL/UJTZ39Ri1Rj0KZHzSp+BNJSOjtGFs9cE6p0mjxsXF8+ISf5uuOjg1vZEygO0ohdNnRXDP1DOsNe1YeI04J0oH6xBRNL18xifdwETqUv228CZffRTKZe5gI6a/DUFQV6bXir3bliN4gtb5zbkqXfLthkZMDXQg4N1CREIS3yY5DTR3Hs3w9C2yq+oGHEXEHaPPcCZZeufB/OTDlTecXvHD8/2LbP0yvJCIwMbVWHoCL4Z+r6uvRyr/NDD9lXMVRVLJVEMbwoTRVBoVymyrTFSrvuGGyavjswJZr6Nuci+Q21XcMmcwdRhe1CYXb6BJ/ICWFyIlNmzpjH8maJf8ek2NuI2pXGy9rFSLV9FlDeY5Zb9N0W/fAXhC79rWBq9UdengRcb4T2Dd9d1vl9ySNMzaq+8BwcQJ+Yc/EI2talMtLxBry9whReVXG+nr6txVBvgmuJZSgCXJQWt8ENZ+VCIGsGlyIVOEZ3Mwt4vhqgntAkX9+BrLBtTAeTwa6FrxpTuNScZDfVm8SlsH+Mpk2Ep22aTedswfF+fevCctSEEemOW7q51a6x8LbBdL1absfS9N0TX59vPXDc+xkBo4AHz0KgSswALDkfBWtBLMvyHHghfmMtFa6tnXttgDOorjZ3SFR5ijR+bRDIushV+KyR6ugljyuQ+SCKkIxsGWkwLkukiyhevLna3SGrZNyKkyeu9giMtdRCMJhNOKJ3dH7NyhzCH77x2pNYTiNxrpJpTs34y1Xx27wzica9ZtoKE5k2BMAm+8ii4UAbZGeHGd0texG3QE1DZJo6NssVANz3p4KclV+xZ4S/aWhcBUtY9Fn0/x/welPUjgP9ssBqpx3SVB/NF87JlYKZ5MqS2TClOj8U70GgzB0JF3shjEOuNmrL1h8N42lU1UlG44PgxfmNLbSA+ozyeW3kpvlucmthmBIBnjxPQ48Ti0RzMPbAABu3UrG4FfSHaHc/LmA9cHC3/z0fbvHPQnE3rmbIopYWpl4dU8Zm2fFKYEdhjjDejrWAvuI1uhWifa9AlGqpUL5nRgL7VZh00opI5jsSLWchEHJYn2GCo+n62QGZ8kZDRQCkORrcBFBubHMVFXqmOIk+2YVrpGJPOVJqoDb451ru4b2W3RRYxy1wsPbQ0c3pIu5C2A1BuXsJoAsmcmo3l8qmQRgEpk1UXv45FMpPqU/hVKo0NjiNmfO4KbBZbxi+y2LOyjWyygiz3vCh3bDkJqllHH+t4f//nEo5AIoabbUWy0Jl2xGsbzJawMmhFRECJ3trmwnBhlIk8h24Rv41FdVqC9VQuE5gMvXPrFrwJOhNid+5JIsgjDFHVX0hymNLCu0qkl/6zvA2Xceje6sv7wCEFl34toX5qjfotUMHwdruuLW+sxmcJudgx9L4/CebzeezOvaansTuz5HuDSZMfxBKP1/m/uMV2CYz6ZzCjfIK4x43cXm3WzO7XvCKq0d3Z3WkyZiT0AB4YlokO9Mz9chILctccR89cDzkPWxo0eUS+RkLLBR7v6qS/04WL3exKp8Kp/ixDL55eHBovRRFSZC66hLf1GeXGS5loFHH6PVYxQVz9NoZjVW9QNxxZEAl4LxkFoidfT/FnAtoFp3d60fjPRbLm0Wo038a3COUrRMuH3xNUw212Yoyd527cC/nd7dmON7L/3q7KRKFziYUxfxGAVr4ZnvfERHItaH0QK14LoHo1+wY0vl6nhIubKE4ngDU0BNcy+gRQh2ko0ZzkSTqHYCMrVrVEdAcdtIUB8u4KvXcd1BVzWeTxO8wRb8I42HKlRVTSlEqblS/bSNyejWHv95jzrJSeL27t1TtmbJOe6D/LPjgkjFg0B+MTeZlXLzGygZIpswvnOA34NaULW7QnpjCDBM2kKw6cWpDSUxTa/J/bgvWNercAfKR35FC0hukmnMjHif8u7JFWdgpLo3ZWltW6K5gGH00R1QJyPm09nN5p9Jz/VSANUFnusKULcCEREMCNyfvMECkX9Ghb6gNzPXwmc/bWPxIZV2sING9MzDOXkXdQV9ZC9X0vLBL1FhHa0DczdjIXEtFRlBUF/ixCkOmO8TLZvjl+h/9MBm2EcKy4sCGRTPvED5tJYlyYCdL3UUQhtTtqVOOFvr4pHPHlp8KBzTnEGAm7m3y09IXpKACSRQBuzu2Y4iiGv9V2AQD6H3Kw7d1h/nuGDpkWaYcD4c9AGVKfZC/6D311Z/rkoW2SUq8XUGGu4g6Yxb0u4VBqaLy+QGKc1l2Xlx4fIB+lQ3D78UuoOZn9ULuY4KaI8Oykgj6kjafZIyoxFzUe1py1iWcGsmBBp72iWE+ZTaaoGw2oEW06mg4jBFPhjQbnXfldSc8sMWLOeD3UVQhm6myPO89lYcq4VrxxnYWXTO9Ox6U4ycjdlYAJNeVHt3yJ4VUTrEghe22ynm9kLkbdA9Ah+E7zYhi++QX3mglRCk66rxtJdA4nkQg57WINrObveXOjC5iMxxUMduraJrNrqtLALd/+pte7n+/2hhTzL6x5QbEF1+t5IBA/+G74Bj33RUdL4VbvErcjR8fLmZgx0RIWHPK1tiuuhM1M6vm1tdBQUqixCSyynPyYEvmghvpPOHPzjESVyQHAq3lhnxRpbtBElGLm0aTc7S2qs0TV/8I7+j5D+KftLkdCC5jjVcWye29bJzzW3QozJJ1Tu+3vlp28cfN7Tg5AVOOkFBqswRNdy9QLZiR6/W6BfR4UfOBc0mw14J8N2lBqgzwce+UhX/asd351S8UXSqcrfuI1Wsf/jBQAOWP8a9AC5qRP9yqJUX+aKiXlnW4Goi4LskWwqQ312kDeY5dMxV1raH1BtgolPSMbuAPsi3mqZA2PTrcJ4vOQ9MqA0V9PH+FD5MGid6AWAzVs3a3qgyHoKOk4jyx/nh9664/mprM8wwGAJa2ddPvKdXiqAsUekkUs0kinRzRhuZzkHHMfDJAGL0gZwsxSlIWtTQmijAAAAAAAAAAAAAAAOnN2iRCjfMOVuAhtVZP879WsRTdYNwvnjT1xliW59yj0Lx+IdU716isGfU0kjkUtFi9K0MDXwSa0BGwMFsZTriLbylyp9ck5+tMLY7YntkL+ghq6XanJWL2bJE3k94AAIT4sby4MAA4XIS+e0wwqDLG2BfaKTlNf52/EdcFVrJc2/rAifq/coiFOiLwN/W6/V6yjzoZ7hhjQNjkrC6GI/QR64eA06y0N56f5x7Vdi4ZcO2Nt01e12uOmWJr/tHdQpkfjm/5/zUorxtuL0u7PC1uDOD/vblbmcpOFjP/gDFTecUhcyq4169gpBwAkrSTfMrWE408AnOngIXhqBbwNerI3ohaYT03zdvzmKPsAMKO0hLQLX4nx730gpAofN3Kfvz8cANSz+wfJYLwGxj3ZSavK5o09voE1Wcbl8TSIxi/Gv7B3s2uzPHoumC9AMCYurSgwJ0sC51g6pyGjl5rg9b19OwCPx53QfpmIC2ME5Y1UXmww3YOUxbjKoeXHe2BxUA2ZhX5kwMELJibyUbXZeLrfBZb6aQXu2mUjOwG/ScWdKAfee4I8iKjtAcuLGXjSodoCh0BZDNGDl1yE7a5e+L4HM/xYXLNtuYSuQ/kcnAcCvzPmSGLatyUXKhmO5T0NUmweKk3WZswsiqp1JJEf2v1l0p98NMD5L5Qef62aCl8zU9L3zyOPtNHwIp704F87IKSKu4MOmwUQUbTfDEsr3DsWUBoZ+ZevwdRHZ161N6MUOsuD2jctr5cZpBON2wW6D6/YKna+0pY5fmystpmP7V7qdA/t6Tt4jSyvbipq5OwSFSzWhRrQffOBA6qIDx8oBHw9n4ttnA1fbY1L8jy2sTTbozlM5kyPbDsoGb3aOfwb5xlGh3lWyhPcW0b70VSBJe3T6OqmB6RfcO5ljSk7EGpVA5YGNIEqnnirJShLOeUzFefJ3KtAjobi/48UruZaqaUdNN+P9Dm1Az8vhMwZWQptwAx/cn1KMft7SngoKlrwrPhiY5r77dpJ0IEDSAfG2iRUHPiKxgTbQoYl/8KbIk0Tj2AmqyL9UXY7b0f9AA6feBUa/4KUaKPbtTyyA4X7ephAm6qytH4caXxNvLVm2Gtx90ZlRVx8oZHabc5c1bBvhJls9YZkCYCd9ihH/6Md99zYW0jUQ+U+f6KNAwtLq8GWrTjTTQdMMGMnFHvRLAXDMKsst/SEZv/QG1LN3rptznarboz8AcwwD7rzF6lXvxbkvF7PAF6+F9lwbqoHazUQjg6VJIxbh5pUfd3nlpOJjszD6E5gu4FU1FMWPA0DHCB0UVqpjFB2nBD+gQ3faMfFKOUUOsyz7dii0bdwAQSjta04mfHL2lFLX6s7QumT1iFR4KkqFU9XMFEr+n2hGkNs3gMLIfXpMYyalLmuJOhQ75q7NLwW37GNvOunbQh5bDbV2T36AOrefCLt8/HPRKjS/U/CsqPYV6ywOPvJccco9AHeaK7pF3H3I0Pf05YGelBBVarczWW/Oxaqiu3eA6N9a76qXw4N6it4OVlj1A+MzvFA0Vx+dB/2Yh64d0+zD02n2lFvO2DtqXyqpgKTwtA+cA2wkwksc0hAxMevIwYLNPkP2mU3vjYa0UWBft0wZ5JCkRFooff8hfyUvrwnZ7rVEqvzaMI6fxfN2QPRIKp3X8WlNslEAHlC0Aot8aMxU8G05LyUwfWhAn6dA4dSkgv3kcJKKlIG35vXJQ23OUhSTwORpYMkpwrZtpOcO58XQh7t8CB1PEOIhiGecQGED3cNKpMFSR2YfeDirwrAC1aQxF9Hmqky/4PEhuKtYWelbqqJeFKNZtrlqeyVoa15PyvzV4DmWgcnBLOxK3idSVJdJo5KDDpdLYX+b9MXGtmopuYTTN7zD1I1sDHM7IyQELQ90h3qF3y0IBIe/3ZlOYHYqjQWn2MuS6D0UxalSxIeDzwqzamzwXeRJDjIoVGrrNC4xefW8JguRlKuKta1NB6RWib129wUhvsK8Ox0zX85wN4sWh4EqciCmG+fTJSqYPEC/h7xc3HL5NGFbPHFS0JyMMG7ZFvhkBmmtL1+Ugv0hbu/Lcb+pZULnOyzxBQxMrROylaYMddftaWIuc7L33XVWBzb1nLexgxbM9EXEtArR3O+RZ/xqdwYQMBPye4ZJl7FPQaOWkt1+aCjmYPCktZ35p0R1UJkg6oK4+nHSxeOEe/L/U4uEF82zp9E67ZJQI+YFQzrATpX0PZRXo6Pvz0RNI2cB3fR0kJC0qcBlm6oiYGttZZJnNzuJT9rfww6G7Mi4hkz66hB1lZIuwWFp45BB+OBWO2TSqq1aTO2pbWtl7jgyjosoZ2C1NpKfDYlwWu0O8AbLWy736YPO4/qZo8kJQrGbvJrtHeB9bq8HmqPQj9d79ICly8bYNNec7VzZdmvINLl0uP2iglphUV/uIfgsPSoNmGq8wGaUgL7DcnW5UneN/i04rsxZdCFPfYkwAWOSQvZ1vEV3nZitcEQLF7hLHiIrTtJw3qBe4UHAb1JCdOds3+RVnZbQGfQ44O3xdUDy8uocS5dR8TMakwWWw/5ez90vnqYEq2nocxPKVwpl2NbTtOSeKZDVZ09cX1+6RM/yW+9o/Yb/BJHYuu7AaMpynyPjuTi9wO4xr1RZ0PyvgQALLEQp8rOkNtAy9UC7akWH8G1R0deo1nTkZHLttbXy7eTRVA5Do00lD6yvFyLh+gqJLy86AKI5xRMwWXyNUEUuahnjVOd9uBwnT7ZjyZq0pXrs/JtyZxRKJIAAO0GlVM1dlp8wHJ4cMeU6+bY0M4h/r0im2K9m5DmxVpEIcu66pFr3gn4eKWakuaGegdejXc9F3dOdYUienGWg8mY5D5I9xu1lvUSki3MdvKVg6rRak3X//qTVdw0bJXb2GQrKOV1oWkBHAhIdfL6wy+tS5j4w0YOzMfW642ghLbjksKmgw7pXVDOrvXzpcBjMnSV9KZdEgTivDMjzKG2xIKGo/XjUjW8TieFQwcuoHTr0Z3S/VqyNZiEkMFjgbaNawHW1byJ4vwVjjHVODvCLGKnAr8Y1YpaobNr1V1BBGTtAcCGS1l9F5Iw01i1u/vH4U1fUWVCYQbAGi4CKxfZd5Ygi4PBIlkaJlRnSLQB9WwnoPe7oR9S3zPddhApGVoy2MJYbfXyP4WG4n5a8RdXK9nXh4PIm/Ht9c9wicAnp5MTUOUb5QfRlJ1gHzys+59VcpiyTI84GAaaGgu+omhLH04Y4n5J+zDJHKrnJ6kItsey/FHFz3k5YvHCSs2E9Zi2M3X3vVQOtEqHueLcR/G0m/Gz8tS+pHScI25LF9iPKaVpAJ0uFrgjJeoPeysrLVlf+ktLMfz7C+4FmbipnYYiG36oNj29tdInRcHZi4aEDXPVkaTDUBxNdmzHa9AvGZO/vfRwonlUwJf9blx7FoP9ahjDkrxg5eGAmuTdYxU1L/AdY4fAvsayx868J/rFTLhJ7T2q0LzbTDbpPtDr63WMzAmp84j9uH6D8kUj/wsnEjVxp3uvJ3IMK2LjKlI7MRpsAC7RkTS+Sg9xh6NS3TgGbBJfzmhTyBVlUvJvwhjVBWJnouW0BW42myphhCMNXwmBof0fUNAXY2+e2H7agTi7W/60Vh1SXSKIZ1Dp26JsnTnJLXNkbM8X5vULeR1Ve7e35H/mGPkaAwXoXs77Aerdk/C6VuBUXJ1HXZvSaQRrK1otYHLwHM9ZJT+0yZRLMgI2psQddo9dseYHbykdB9jQ5Wlyh5h1WZFbeRfmqZxvGFwdF6TJLEd5zhRcYKx4nNYqTyYzjBmoNqD6UAvLUy5vgRVkrQApDtS7gM/WQFdAt0MWL9W5LyQ6zBZTmi0ZsuYGUL/gR91P+c4eXYFFcso20Yw5fHOxnUmnwkQsHMZhPr7ewEHGoYrhC8Q8CpzXqSoicXENCwW0TrZCjMLjTSPQDRd+SF+M6PA82koCUwAJaEiq3hV8ElMkByMEuS0SBxQ1zpcA7GlX47ihae6AdeMGXxJloOt6q9xKm7EDBNWuwop+0moOkL0x8tK241wi0uwAAAAAAAAAAAAATAZvhWH6jiXUylzN1CQcYEyrN2n1eZtHobsAKTiWUNtZ5V80Ygq1n32zDO4OE1dgFiV+ullUTfgSYBYiIkg6tEiV+KtGADhKjQacccjFr3UHYIO+DewcAA0+j+7LJGnlUxDAk3dI85FFpCuz/X3MZPBmzdo90gvg7mhAf98geUCbbCSjNclR14/GkHG9NfYlVsdHIuR0csxgidVKSM+oZ/1T3yCGOHrmFmsaQa7vIk9MJQ2iUhHKo0h4MAELsV96dckNF+/l9H25AEd8btddeTquJAKC1xYx6RYxvZuzcXYjOn2C4bLLxtE63gAKkSKv4y3YbUEVsupnIZ0xVu4M/6Ai4x7j4Pm3jnGfjgAUKNXz55PtXlP2+UJmm67hUDKcOsZaEfr5DYJJ7Ou50NNnzwN7w/zCBUutYJt0WOOQ3w0fM0vFRokXAMsWkLkL851mFo+n/TMACfufjOsarBHY3DC6us0vvKUpObqFv/4piF0tY9VpFAvfV43JlWs4O8HnCVFYBHos8V/QlU0XI4qw3jKjK3hF10EH5iL4SD0t9QWHYcNL2PSEvCbofO465khK0jEssvAzV90NLgHFOnhvVOvJ12mbAAG5+tw4GirxhFTLhJkiJdB2ch0KsbalDJvI2sIjc1tG4Z5J6bcOatIc5rWO58YF1fwRVtxqdXFR1gBxS4Ypcam1/VneQgCFf4SEFPOuNpgf7eWuLzEvYF+BzpJwWPRO5d9gOVNSqb4PkVxGT6hpyFpZ/sZTLhVhFevXditMdeO+bl333JftUZMhRnaDmLPRjgmied58145GFBCdfe9/XKubXI7nqoAVS3lJTA7JwW3SDjeRGHP/qBEkr0f3kt3GYk1LpFqP7rRasZbtl9ZyzNo5Hjdy4zsN6BiZ05wrOVO7TfW8lLxZakNItv1hW9IyauvvQvwVVZ336Pn9E9z6RYc75xrHLJIi65ojpDtrslmpPNy/qzKlrbYf3ZbX3lOTFgOfxDb6lwoBqHnaEiJS3ZTafP84+v6k0wHee8nHVnqgyWeXpqV0Q9zH+HpEO4LLu1atzpa1K0QhssYJIRaU+ZkLaCiFfxRk2knbZepRWeDGZ7Tt0rpRC9eoV14eCwo8QHRr6clljnCE658AwTyEE4Sm8S5vF7Wda6F9x/yChkFNbYFaIFHsLLdrtgC3RUWllaxh7Wd1zT3vj6sciGjvwyyK76aCpDWl7lZXPOWY0U13mmOn/vDqridlcFXvK5FXLEM6m4E1/WSqEf/l08wuBYpPJBJ2UDr5qEYO7w3juPbcCtdriNwegrXCEOqXaw+IE1NFBqc979pXOXk8PMHnIrQHhX4Tg4mpnWkQpcZn8ZTJA0rlnPk17l5uDbtsN01+XlwQSImcmPZd80CTO8WogMMVdxNtjxRyJSXCUe3gI0eobxWqb8u7EK2UOfcF0XC7ZWoZ5MQivh6LW9N2Gf0McAkB7zHqAfZv50x1OJ4tnJ1JVP6pZjGmYI0Hkd7h2m594MPhMFqowwB6lmhe6pIN8ca9fcHiZ7tUTyR2FCKhedL8N/JmKezxVPvkNMfIr8Y2Cuw1N0DTsFb9izcEoiJ/M8mDHyfNZlaqBocE1zX+4iWDxdsOSFip7KYRB7f+u99IYdBr1KFOscWiYORwZlm6M07RWSG5k+Fm6BhCaG7YCf3hourIKuP0QS/wlaMZQuhcY5q2zMiJCoRAK8bjhusmkcviyDCeltWRM53nUt4nP8OKewgYurpgB2/24D8pRF7e+SjWj+kjaQew6nHx9Eae2gZvhAMY1KL54MmJ3aV1okHLtdFreWgPw2wLuBSIVc3x+pcJf0VbbwpjcjecHPOSybLO0CASgs+i5AUObFK9TqqX+o4pwVuW2l/Sr8DG+jZCelDMmdaGZMjQgt/aCXmibWAYQHOZd/gMcizF+ksZ6xOYsOK/S34bMGpZ2Yi8dHs5TkUh610koa1d23eZWHOJSHAH0SZEZpgV6BqoapU18iScVeuyM9BCpEoJMCY99zWNBeqnBNmEG/oTSJIRLIJKdj/ygosIuOT2nxJcXtJSw/wc1IQ+XQH3f9vIyWbRGXZVPr53WIw6jY0sSYi6SfluUo13ahUbKqq9AgjIsNH/FqSroaewLnyLIorLkVbpmBPTvqTWwgPRKWfq5Htp2KseTpETp1dIwWBqLzNQAttNH8kRqF6TMShpb32DfqKmABc1mbLLA33EMutXBmzZQhaz9R1RhTPT6ob5LQ3/tNsz9oMqbi8duROWKEABu/eJjDveErPr54ZZwKqIndQMEGaKe6bt0Ui2Dca6D2bfWdUVG2+gSvedGs7IXed6TyRqDNtoVBvueFxSXypVMfXR9HFo5TKMHXOLWMoqqg1pFJzPErpqPt4r3EMJtUZhBUYxQ/+VSg+P19kM/zNtbrqh3C758jbBpJMEcg4a8UaPMOPBRSTe70BmxgH0LfEGifrjHogsPa24DzES6JvgDLNByOiBZOQNC29J12NmKG9P4XtpiowZaS889ys/sP7nWOR93/GRwBUVCYaeEBMeGtpska9oC+Q4yLE6rQd3k15DeoAyhvHxagf5EWGuWdqwBbq4n2vEunEkkhxWCZtriaTsNsggCRUYXvGkErwEoBPVa5NY8wsBvPP1/XG34zxC83yykFyPTtYPEQ6Y1pTs1wC7MGznBEJuBWDvuwsEAxbjmZRbm81PgZjtzFnTpEgs0qQESTT4U1TixuyHUhFEgyk3rtmCy9iwq78WHauSHvCufIe8YdEPlQGl3rNKD6Nnl8egSFqISU9Idf5t1OMMq7D9tVwrke87sM+14Plzcl74VpM8RKpKX+ps6iGv+u3xdWko80I/gRcPXDblEAvt8e4lQp3bTaF7d1U184P3o4YwCmFvfOrVjdFnVyPPerisN1EfkkF47Aweye2cBsSFTFku42sCcTLNT8W3PYelTRy/J9BqZ1Em1vfOj4pi3RYz9eLiKkTFs+kIvrpFv1ar/pfur1mrgyxdA37RFOcBIjoAQGumwgqtd5V4C80lPjeeM2yHaMJ7sfgomgOyvwM7TE3t/iRSonEM0A2FQ/FkYa9Wr9JC3hEdO27eQjRWOldopbGXCkeVtYMRe9qKe93L3HuPz2h6VmnznEVWV8ODawDJZrpNCaJgorurVNJ4YCCbEHW6TJLTkyFwX9n7s1zyui536iAGEPHnt3ZHPO5yH1zwiCrnIfaAAAAMzFk9gAD8UQhG7HXE6c/nQRDvY1GrHjI+i4Jw/EhAAAAAAAAAAAAAAAAAAAMWtQ0uZYPACwOAkfdDpCfvhF9BPE19xXney9PGODpB01PvfxkwAAAAAAAAAAAAAAAB8opv1280pIDiqrWMxQXlTRybrwUYN8j3KiHMqYJkHSq3tODw0dpTVeLTDc270z7g2Z3xTz1xYPwrZZHubd6vws0YjYTivXHMv2x3yhSO8KGGFpBdYkJZ9xL+/HpH/bNKuzj+TTUgS5G75OLXeWyLkVb3u4H07ftH3hBp3p7iVbqhiEVOydx0CRplhrc5GUixPV33IUJC0wXscdXYNRQIrXRRttusGG5gjpDcLwVefIC+sfhCUcvhOiuvIkW1ZqNtY1KliUFJ+f1PA34O/rvJfN59jtWg9YSSEHJ2JWMwhvmNdg/KDV2z9SHPIz+/si5JnJHjvTgmF04DxdJQ0ooE2xpgieP9Y5FdfZsv+f5OOq1GNZTMvxBtWwHNNGQESXgkftft2YqerB8SMIAvopKKkv/0dDYC6isibjjBigS+DLAvUtkMyIBKlQ7Nrq4NPRdovoDGlPkO8TzBtoQtlz8T9fJdWQx1QCxV8JFucD39uSPfcZ5f4bh6h27W4JCL4OAiTNVYigizvFBUH2CuxZYFZBiiwgkF1iQmTgZRESSQg6Q7NJf7xOEG2thDUhvb7KGt9wbwxd95845b0P2q8KRvR9cYRyIT1agD3l/t5T33nbyhbKWWNxgan98neoVtK7g7QODLgCdU8mBevF4nCdq5vG/tvss7KRlvDp8tbqocU8FzicINrYNBLSKkn2B5X6aiUxgh3BXb/j+ktnxB1eawrsvO95rz8bA5ib3nScW2F+uL8drz8W4TI+zB5i9WysI2u4EgHI/HLyg6+Cyl03MT2N3EqWmlF0Yx7MvH3d0ppIe7DZ+0NDEmQKPuV2cggPUTD675VloOPYwbQo8H1KkvqttLqoDlF37csUDY+esACNiC1SZDdEgwkuyHz2LdTqz225amanCEJqrZi/lehclAQTwC6NIwdcYHSTF1qYOyTR0G6TFKema6s2a0hXB+SeS3hfMkhNiUFmc987D3bqXgrXxIop//dJeCEO4E8oP8sh7trHVWZremVMIZ2wtzP0DAywsW2q9sGhXfAZ0MC6wAKl/Wp8TokTxyLtqhWK3gLPFTxGtcGMzaxV3hykMeLA7hRXwnHG6bCVCMqiIWPYKv33teaahtc2VoUKIktzHt9VE+NxeXRTTmLBhofdFeTNfTQsB4SWEITgI8Jd2dIlsorv4ZdtqsnLl2E00Bk/GtVar6N1N1zte3gWwVcMUBK9TYf7DVIk9QMr/2u0+yBf9vmiblQkcLG8zWgdDNVmeEPqpw6KPDl88NsbqyzIZlejqrwnlc42rmuTVcjfXekwGmAoIazXG2QKvR/DTc2IQCtFuCnQbkl8AuiMC9JjEEhS0EYd9fyjKpss3bLRWP1u4o7l4EkL0oP0fh3W3zsCwvFFiFIj94mBylONJP65WxaDKlepDFNzToz/pNNrrPGAQYF3wRhIUIP6+RydR4X3d9+tjVvVYf1HzY0uyRkh426WL/PcTs+LrMWV382WMHg96LYD5RBNl8lgJm/IHjIbxuwJ0ATBLlUgA2IOVunZ35w+tjKFOBWQsSt2UPE2xZXfXyJzrFy4YmMKdGcX5RjhDveFzMgBokuEmnbBJinHG3Z2b4xgeb0tFIY7nmwkdjRvc/9muICe4+nGQRurO/sZg8NbEArlUFF6007IF6wTdVHISQnpPefWhzLQ9Fl2UHHgZMf9yRJeK8ltt5gd73p9+PBWbW/Ko9c/JFO4cdabYESCnQ/V7aoMEu5CEklMwDsRNgpqFCL08zWu7CKWXainN0rpC3b38AdBt2/QKxU3Tte6aFexLCM6CH6pehje7Z6+sfklKLNSKmixn92lCunYlrD3nOE+xeShe5aKkOc9Km0hSXrSTzwD44F5gUISX4c4XXWKYTXqE7L3BsNSACUuGhEQ+ho6gfn7lg7GTg4Ri899AmYhKIPhC/sSuQn/YnkLVpuwKE4irN8Adz2JqF5FaLwfJ3l/uwmKSw7NzKM8+10YOc1qzp9blv/6Cix1e2by1sZ5JAEGwovXWMHfGziJ1HFcHlpcwGjgKu1U2XGNPvLT0bT+6oqEv/DH2632CRd4sOuEs4UbxXXfjSpV4X3Rw1UbitVu+uvgqbaXzFg/y1o4H5dyda3R2xvPorccHpc9Tn30zgXphmJMOLxcK+sF975gXNaMsg4eS5umEhG/pjrl2O0GMLJH/FZ584nLzpMq/YJDnb3g/vydPpRxWaIihq5LApC57WIIpLIrAFl0CErJZjjJ/YFAzfHvzWeSqB3FD2QhDjYVIxkLQGAY5g+qhdBE0LU27wHe11Ym9LaDUUX/JqLQSzpvjfVC+7sfIW2vRe3QpO/0qxIaJiaMQdeo6cNzmuE8HjgZxFURag2wz6KfG8YuNBRn31E/McufipAcAv0LSQOa/P5U+tkgWyWSWQuFIQ0ju3BdvOY7GnWSlRyFWdwNI9dgS+WltYxGP5qmrXmIXLSXSxAFPG815kqrqi1mvLx64ksp3NC5Fn+wMngbHEgKIcdD5DqdeBJSspt/E044U72QyMTKFp/x6FlShy/UJxS9lOzsXjyLyFlTOOacToELICdWxHmJELUxTXChopamoejDvdFzujuefRkNYK4tXNFLjJ7+iJQ0O/jzQHyS3qzSRAKGKX/cE+zLyGXIOjNHNBXIdeRgh3Lxx2WOzFNlq6xX0KKvNr/+W6+KJJUDCqeES6wnKcFQl12v38erh2bMoIKlMeqNeqAEwlMH8DwSm1O/gIq4AosotZCVaa8idHmqVxMywu+2g3cfueGK4frp6Rsvjr5nSllFnFwemdEH745duwNKePclL1+alHlTcP3+mVbeoSNtHBYpPT60mONkZL9xH9xR1Iz/5v+UfzEbRaNTzyE+y8STcfeYD8SdN9ryR/heqgwbvq9poY3ECU8Ry0bb/KCrQ3I/Q8DAw9uFf4McbkOo4cMfPYbUY4d5oV139focuNVwJA6xzJ+8SeengU7lR7tRg6TYufi1tAI8KHr/0+aMThLVniiB42zTB5L9hTdlbaGLl48UWLIz9WbGFYlvRonDwzcMjk4Ha21BWbgRjnidExnpCBNdjtSuLell+lgC6cUpNqwBvDtg5W8OIWCTkWkZ62/myXx+aMcU0yirxRLfit0VbcRl6uO9FDUQicVz7LL5FUP2PXDS9p7ZSAilOKUioDAhnQUm4LHr2ucmlOvOyWr8MOwrZ2bIdC9PRo1G65R+QHeQiIwlw9fJzS9hTLlc2LZPn06VH/jL1TdWzCEtIJs7EqMb8bg1eXdVv5ng4eiM4Bkd/Msl8+qBbTN71164Dh+6gNEaGnrZzoIaErfXdBxhK3h7KIlcbLz7aze2jh+czu7esMixauqDSWFoJTMx/4tjsZ7wLA29qYa7lLf6MY/ADppJZd5eIGNLV4AaIRgZn6tJYD02KkgGpslc9w2671TpkreMi/4TKtLrpYug0303e8J6jk0HtHMpjS8Fc3F8Ks5GvcNEY/Uk/hJgufahQwFbq7+NYKEkywiiXtWBGCeL3a5sbzqWtTry8AggIUmCL1b+6VVomkUNant/WhedaAP8OGmyrz6ee1kxESOoROMcS/19hVFz/mWlSIvRvpEIdjStgQdDPanL9vRCVb3swKNfwO/Au1LqkhvjpfvFzd2swj3JEfUDxPaUqLgiRa2C6I2SE+ZAg2UxoNPCJOAPC3g+rvoENYRLZ6joEu5gDtqYtKjjxdIg1H85QZ2hLBc0sCeDeG3JUnL8xMG6d2Jxo6zFzngIsnMVKce033Sj2oQ1a8F7H8MgzsA39uXbK0MfyCiYtLB0Qw+q62CEfKv4eTP/VNXrXWX+La3K8bZ7qvLso62w4H5Mw/y2Rfap/klFWj5+HOZW5aJ3j5iT3EYmHmgEPEQPjTdIKOLyYgbfY0P1823bh9HJD+4Z2ZyP+ZYYvSA12QAtr7+qUSDCyoKPq9WL7UGtQlnVmGL4fuC2Cy9YFQnSU19W8WJwWRLhTnGEZ8kwLGaoM98xw+7rEWIUbaLAgp9OsRv7nfOLA0fIJnhFtXohDoLt+FSlu57DWlLJm8qBjFFd/IL39illCSAqraEaxaX/AaSlxrTljbWpgkn2DpB9YD02xs8bNXgEBI0LBdREAybV6eRMF4rViTkIPzEYLg56SC7ha8qeBAIRkV3WwVLNwVEPQ5w4ItMLe5pLZz79sa5wYFWsmWj2TbTjJEj89eVQUT4akkPFQ8MD9oxVlWCA4qPTUGjjhBYyBbuXa1+NcXbKMZ3YGRZv+UPO0jjQgY5Dj9iL5uiiw+IBRaJnEzeJU0DOFiPiWgSTsz5wj6VInOPhtirsv7jn6hJCzItuBNvHIXxTNl8M1qIa708m4YoQGFLY+U0RrVImdyeanYyvDwhfl5DTC7ScEZT36f4izP4+7xyK5ky101Nlh0IUriYDsC8qVv/SsLhFQCnAJ67PkwtwZkM5QMxrPVEaqQv+8RdMDNakZDusmW33TTb6uW8sWSEr4+fNEkDkjozG7gxWTx+2DWxEuHbMWK4HrnRZcbHXGNbDF0KJU5s1vpcXKckTcAHlTRVcuM0mJGLwjT4MNWYVeUy7xFxHHntdeZQY/kf8GgCCos9PSJyXdSNGxkqJsuILBFAEdpyHmT06YvFBndi7hbm0ePtP3V+epqxk5W7egDROmbLk0gQGF4HvgVXP/cDUWtHK/5Id7Ih7B3TfagscmSyq94OWh8YecuiuIHvoiwe7q0Ze3mld2FzIFa9Gm2rBECBVBTQ684SuwN+Eelmvdi4uRY880vbdHLhQeTgUHogx9+ff2TdGR579FddRs7/2ZqDW2RMvemcZ+PmwMDeiPS3tDX7f68vShdwBQt0vRIoF+9tJQXJj5rV8/Jg+H3sK8i4bCUr67iUQiPE4TljXpS3CQrLQ2Wb3u6mFH4QbQD7vb4a7qrHHaA1L+L58rV52grmMDy0T9yxU9R9eHi9l5POokUuA698YS50FBAEf6vGt6DhhLHv/GqaT43+XYcA6ZUKY265AQKmzULdbYx+4IXQaS9QZ1ZEb/Oej+jqEDdC5/5AOy8Kd/CBFJG/lIMg2tbA+2WF1y+uECPDE36QkI1WRz6qp6HFxfLnrK50gSmd4j4DyHrVkuIE14s3EJ6zdU2LA6+3ID2DlZXmBeUTVDSoQjJu98Tw+0O+adaUiEYMLABpek48cUB3sOrMn0ahRQ5XyjbPRgfucUHm6jpcKwJ9Uxw/7x0fdidSlqiN18FQbMmzJKAQ/P6aQhzhNvPhDAM6JPBZcXglHoNW9y1crBVME3mlC8dSOdhiMI8IohF7IY3Vo7ZCXI5qxKAxjKNdXbvwKaU26N2ZgPgFafwugKG9jfvBA3+OGf550PfRHECkQRWfAOrADAitKTmuJuyE58W9FyKsAM0tDfBeBoF2jC7EPyHXzT0w6Cq/taEFV8ayBGQ7cLqWZk7gEf3wAwPSFL2AdldG4bAdzgYE+l1jjxhFjB/eEuJv5cSFFF++btjFVaflHgAAAAzPH1mnJ/tI8HLiTCo68Dg6KoWzPhjW4iZ+uNwgPUz/BtJRCejDP8+/HepIN/rK0lGjiZD4MvDMwfoLsGg9KZN+lYAT6/VVyODlxGXn4/V9noriO+52AAAxJJlC74X1NdVaIvIIhxd9el3SMzVkAieCO8NulyexjYS213rDGBwslXMbO/OAwcyBU+PLmaHhhVKcN0Ot3c/DZOonY/2ZrBzbcGR0NdgDYKS60ud4PKu4Cdwtsdp+AIH2aq+mXqxwBAwzYqk7Pj09SSIKX+WPBd+Qszu50hkjpJNL25HEbvB/EcadUNufuFgxRpAWr7MbLtcmi4OE/WTZds6blCwmFrpIeNob9WGBNRaVAaZe0NlgarWiz0Pc3rGs38GQ+iFViQZaV2rCJmjSyzJtE+ZNpE9zbmjpz2pM8JxwMTs0gIMvhzeDBoBmFXcjtPrJBLhzdDcCREmHEM89VAhMvuHF09kHflOl2RF/Dn6ACAShIBd6Rqr0O+oDDQTh/dokRaDL6GPdNqMSWXzaahgj20u0igTbUtWZfwyAAAXMNgxfffIUhAQ0BsHrInI/Jp/2zi5TSBZE0QOUE1u9qFWQEnW4kV2SoNEQnRNcIl5gvUIAQn3IQBluIUBVLFoWzprqMiTwR8kxxLqWKjd8rPCpzEzMxBUDUBlnC+Z3Xypk0JXBm653jZYFqTA24Nc8E91MBttm5Cuk7b2PXYJ2xkSAlIzHL7RFw1EeqMIqP4drEJ0yM6ic9Krg0gxaU/DIKh8E+nz6E0RyEfwPN7yyv8BxyjWMJxEzhBRcdAj18XQ+CL8NltUYQVKi74XwTQR0NpBBAMAqqQZEM0qwGvOdg5NkOO8nBe+EYZQAAP9z38VpF3RsHO7DJ/hw0xb2hrbYDOQk1dnmoyda4KD1lBHWaVON+DOhTW5nksoNt6FwnGJ01xYVaCyVZwlYnatexLNvcNCp3RTgRWMR/7h9NzH91wf1vAr8pJK/WxixbCM2s4XZqnG/5O46olg1dP2IuU0y2hy+g/Vsx+Qyn0fhny5ny0jej2jHe0ADBug8G3v7ONW/xS3Uxhl1cbYVFuQr7Lo7Z1daiVQgIrNdZs//QkRl//JYF+dtSsAAAAAAVX7CTGeV/e+IAAaNeyfzshfEesoMW5zzZQAATgrK/iM9SNkRiBS9D9zlzoAAPK4BiiuqPwDg+HbLuCBK1XmVqozBv7v33IT0UPwwYAAMlAgQN4TgiVzNsd/JVcoD59XyZsBgsXsLaxx+7dubt5JSYAN3apSfKIAAAHNxAAAAAAAAAAAAAAA" />

The embedded reference may not render in Markdown viewers that block data URLs; the text wireframe is the fallback.

### 14.4 Custom icon browser

```text
Choose custom icon
[ Browse file ] [ Browse folder ]
[ C:\Windows\System32\imageres.dll                  ] [📁]
[folder] [monitor] [drive] [shield] [globe] [settings]
[printer][image]   [music] [video]  [file]  [recycle]
Selected: Icon 12                         [Cancel] [Select]
```

File mode enumerates embedded resources or previews an image; folder mode shows supported thumbnails. Double-click selects. These controls belong inside the separate browser, not Shortcut properties.

### 14.5 Appearance and grid settings

```text
Appearance:  ● Windows theme   ○ Light   ○ Dark
Grid:        Width [ Auto ]   Height [ Auto ]
             Columns [ 5 ]    Rows [ 3 ]    Icon size [ 48 ]
             Spacing [ 12 ]   Padding [ 16 ]
             ☑ Show labels
Arrangement: ● Manual  ○ A–Z  ○ Z–A
             Sort by [ Display name ▾ ]
             [ Live preview grid ]
```

### 14.6 Activation settings and tray

```text
Activation triggers                       [ Add trigger ]
☑ Alt → Alt          300 ms               [Test] [Edit]
☑ Mouse button 5                          [Test] [Edit]
Examples only — no trigger preconfigured on first run.

Tray menu: Open Quick Action Menu | Settings | Manage actions
           Pause triggers | Start with Windows | Open configuration folder
           About | Exit
```

## 15. Revision history

| Version | Date | Changes |
|---|---|---|
| 0.1.0 | 2026-12-14 | Consolidated design discussion, including activation, layout, actions, icons, sorting, filtering, custom/cloud configuration, tray and startup; added proposed architecture, schemas, native APIs, tests and milestones. |

| 0.2.0 | 2026-12-14 | Added QAM-017 groups/tabs, popup-local Alt+1–9, current/all-group filtering with automatic tab hiding/restoration; updated architecture, JSON examples, migration, tests, milestones and acceptance criteria. |

| 0.2.0 (living revision) | 2026-12-14 | Added fast popup requirements, simplified persistent and process-lifetime icon caching, optimised image import, individual/global icon refresh and live System/Light/Dark themes; updated architecture, configuration, tests, milestones and acceptance criteria. |

| 0.2.0 (living revision) | 2026-12-14 | Replaced manual icon refresh with default-only startup checkbox; moved accessible icon-cache into configuration root; added external PNG replacement, file/folder browser, UI wireframes and selected screenshot reference. |

| 0.2.0 (living revision) | 2026-12-14 | Agreed WinUI 3 instead of WPF; revised UI architecture, native window/tray APIs, image pipeline, theming, deployment, references and validation plan. |

| 0.2.0 (living revision) | 2026-12-14 | Agreed repository folder structure, root solution location, source and test project directories, documentation and root tooling files. |

Future revisions should retain requirement IDs, identify added/changed/deferred requirements, and update technical decisions and acceptance tests together. Keep the same specification version and filename until an explicit version change is requested. This document is the project baseline, not a frozen contract.
