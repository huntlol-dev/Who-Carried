# 13. Controller input

- Status: Accepted
- Date: 2026-11-21

## Context

The recap and the history page must work with a pad through the game's own bindings, without presses leaking to the game underneath.

## Decision

The panel takes key focus and translates every non-mouse press through the game's bindings into a PadCommand, then swallows it. Focus the game takes on a mode switch is taken back. Spec: docs/design/specs/2026-09-13-controller-support-design.md.

## Consequences

If the bindings can't be read, controller support is off for the session and the mouse still works.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`internal sealed class PadInput`** (`src/WhoCarried/UI/PadInput.cs`)

  Controller (and keyboard) input for the open recap. The panel takes key focus, so every non-mouse press reaches its GuiInput before the game's input manager, hotkeys and focus navigation. Each is translated through the game's own bindings into a `PadCommand`, acted on, and swallowed whether it meant anything or not. Mouse input and the recap's hotkey (polled; F8 by default) are untouched. docs/design/specs/2026-09-13-controller-support-design.md.

- **`private static readonly (StringName Action, PadCommand Command)[] Stick = Present(`** (`src/WhoCarried/UI/PadInput.cs`)

  The left stick moves the selection too; the game keeps it out of its rebindable map.

- **`public static PadInput? Attach(Control root, Action<PadCommand> onCommand, Action? onMouseMode = null)`** (`src/WhoCarried/UI/PadInput.cs`)

  Listens on `root`: takes key focus, translates every non-mouse press into a `PadCommand` and hands it to `onCommand`. `onMouseMode` runs when the game switches back to the mouse. If the game's controller bindings can't be read, controller support is off for the session (one log line), the page works as before with the mouse, and this returns null.

- **`var signals = new[]`** (`src/WhoCarried/UI/PadInput.cs`) · also a comment in the code

  Switching to controller mode moves focus to the game's default control: take it back at once, so a press in the same frame can't reach the game.

- **`private void OnFocusLost()`** (`src/WhoCarried/UI/PadInput.cs`)

  The game takes focus away when it switches input mode (to its default control, or to nothing): take it back, so presses keep coming here and never reach the game underneath.

- **`if (_panel.Root.FindChild(command == PadCommand.History ? "RecapRunHistory" : "RecapLatestRun", true, false...`** (`src/WhoCarried/UI/PadInput.cs`)

  The stone's own press, so the controller does exactly what a click does (and nothing on a recap without that stone). Deferred: the press can close this recap, and its input with it.

- **`hints.MouseOnly(copy);`** (`src/WhoCarried/UI/RecapPanel.cs`)

  No pad button presses Copy, so in controller mode it steps aside and the stones after it move up: with their button pictures, an older run's four stones ran past the right edge.

- **`private static void GiveGameFocusBack()`** (`src/WhoCarried/UI/RecapUi.cs`)

  The recap and the page each give focus back to what had it when they opened; once one has opened the other, that is a root that's gone. So the game's control gets it back here, if focus is nowhere by then.

- **`public static void JoinNavigation(NTopBar bar)`** (`src/WhoCarried/UI/TopBarButton.cs`)

  Puts the podium at the right-hand end of the top bar's controller navigation, after the game has linked the rest (it relinks whenever potion slots, modifiers or the screen change). Left goes back to where the chain ended, down to the relics like the other top-bar items.

