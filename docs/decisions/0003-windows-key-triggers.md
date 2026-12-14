# 0003 — Windows-key triggers through a low-level keyboard hook

- **Status:** Accepted
- **Date:** 2026-12-14

## Context

Users want the Windows key in the global trigger: tapping it twice (Win+Win) or a Win chord such as Win+P.
Two things get in the way:

- Windows reserves most Win shortcuts for itself. `RegisterHotKey` fails for them (Win+P opens the Project
  panel), so the hotkey path used for other chords (QAM-002, §5.1) cannot register them.
- A Win tap on its own opens Start when Win is released. A double tap would open Start and then close it again,
  and a Win chord whose key is swallowed would still open Start, because Windows saw Win go down and come up with
  nothing in between.

Recording these triggers in Settings has the same problem: the shell acts on Win+P or a Win tap before the
Settings window sees the keys.

The specification's input conflict policy (§5.1) is to pass ordinary input through and not to claim transparent
suppression of every gesture.

## Decision

- **Which path:** `ActivationTrigger.UsesKeyboardHook` is true for every double tap and every chord that includes
  Win. Those triggers use a pass-through `WH_KEYBOARD_LL` hook on the listener thread. Other chords keep using
  `RegisterHotKey`, which also reports conflicts with other apps.
- **Win chords** (`ChordDetector` in Core): when the chord key goes down while exactly the chord's modifiers are
  held, the hook swallows that key press, its auto-repeats and its release, then activates. Held modifiers are
  read with `GetAsyncKeyState` rather than tracked from events, so a missed release (for example across Win+L)
  cannot leave Win stuck.
- **Start masking:** to stop Start opening, the hook sends an unassigned virtual key (`0xE8`) down and up while Win
  is still held. Windows then treats the Win press as part of a combination. Where the real Win release has to be
  swallowed, the hook re-sends it after the mask key. The hook ignores injected input, so it never sees its own
  events.
- **Win+Win:** the first quick tap's release is masked and a timer for the double-tap interval (300 ms) starts.
  - A second tap within the interval activates the launcher and masks its release.
  - If no second tap comes, the timer sends a Win tap so Start opens as normal.
  - If another key is pressed first, the pending Start is dropped rather than injected in the middle of typing.
- **Recording:** while the Settings shortcut box is focused and the Settings window is active, `KeyboardCapture`
  installs a hook that swallows every key press and its release, and passes them to `TriggerRecorder`. Releases
  of keys already down when capture started pass through. Capture stops when recording finishes, the box loses
  focus or the window is deactivated. If the hook cannot be installed, recording falls back to the window's own
  key events, without Win shortcuts.

## Consequences

- Win+Win and Win chords such as Win+P can be used and recorded.
- With Win+Win configured, a single Win tap opens Start about 300 ms late, and not at all if another key follows
  within that time. This is the cost of deciding the gesture before Windows acts on it.
- A Win chord overrides the matching Windows shortcut for as long as Quick Action Menu runs.
- Unlike `RegisterHotKey`, hooked triggers cannot detect that another app already uses the same combination.
- Win+L and Ctrl+Alt+Del cannot be captured or overridden. Like other low-level hooks, the hook does not see
  input sent to elevated windows unless Quick Action Menu also runs elevated.
- While recording, all keyboard input system-wide is swallowed. This is limited to the active Settings window
  with the shortcut box focused.
- The hook callbacks only queue work for the UI thread, to stay inside the system's low-level hook timeout.
- The masking and Start-timing behaviour is checked by hand on a real desktop. Automated tests cover the Core
  detectors and only install and remove the hooks, with no input.
