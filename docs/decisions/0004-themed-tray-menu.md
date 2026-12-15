# 0004 — Themed notification-area menu through uxtheme

- **Status:** Accepted
- **Date:** 2026-12-15

## Context

The notification-area menu is a native Win32 popup menu (`TrackPopupMenuEx`), so it works while the launcher is
hidden and dismisses correctly on outside clicks (spec §5.5). Win32 menus are always drawn in the light theme unless the
process opts in to dark mode, so in dark mode the tray menu looked out of place next to the rest of the app.

Windows offers no public API for dark Win32 menus. The alternatives were:

- Show a WinUI `MenuFlyout` from a hidden XAML window at the pointer. This needs a window to activate first, which
  steals focus, flickers, and makes dismissal on outside clicks unreliable.
- Owner-draw every menu item. This means reimplementing Windows 11 menu visuals, including rounded corners, focus
  rectangles and high contrast.
- Call the undocumented but long-stable `uxtheme.dll` exports that Explorer, Notepad, Task Manager and many open-source
  apps use.

## Decision

Before showing the menu, call `uxtheme.dll` ordinal 135 (`SetPreferredAppMode`) with *force dark* or *force light* to
match the launcher's resolved theme, then ordinal 136 (`FlushMenuThemes`). This lives in `QuickActionMenu.Windows.MenuTheme`.
If the exports are missing, the menu stays light; nothing else fails. The minimum supported OS is Windows 11, where both
ordinals exist with these signatures.

The menu's first item, *Open Quick Action Menu*, is the bold default item (`SetMenuDefaultItem`), as is conventional
for the double-click action.

## Consequences

- The tray menu matches Auto, Light and Dark, including live Windows theme changes, because the mode is set each time
  the menu opens.
- The code relies on undocumented exports. A future Windows release could change them; the failure is cosmetic and
  contained to one class.
- `SetPreferredAppMode` affects every Win32 menu in the process. The app has no other Win32 menus.
