# 0001 — Use WinUI 3 with the stable Windows App SDK

- **Status:** Accepted
- **Date:** 2026-12-14

## Context

Quick Action Menu needs a modern Windows 11 look (Fluent controls, rounded corners, acrylic/mica backdrops,
light/dark/system themes), fast warm activation of a pre-initialised popup, and tight Win32 integration
(hotkeys, hooks, tray, DPI). Candidates were WinUI 3 and WPF; Electron/WebView-based stacks were excluded.

## Decision

Use WinUI 3 on the stable Windows App SDK, unpackaged and self-contained, targeting .NET 10.
Not WPF. See specification §2 and §4.0.

## Consequences

- Native Fluent controls, theme resources and system backdrops are available without custom theming.
- Warm activation, focus handling, taskbar/Alt+Tab exclusion, tray integration, mixed DPI and deployment
  must be validated early with spikes (milestone 0). Prototype results inform implementation, not an
  automatic change of framework.
- Rider XAML designer support is limited; builds and debugging go through MSBuild / .NET CLI.
- Tray integration uses direct Win32 (`Shell_NotifyIconW`); no Windows Forms dependency.
