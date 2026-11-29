# Hacking minigames (HackTubes)

Players hack a locked entity through a minigame window instead of using access or an emag. Two games exist and share all plumbing: the pipe puzzle (`hacking/pipes.md`) and Minesweeper (`hacking/minesweeper.md`). Code is Maid-owned, in the `_Maid/Hacking` folders of Shared, Client and Server (plus a unit-test folder under `Content.Tests/Shared/_Maid/Hacking`).

## Pieces
- `HackableComponent` marks a hackable entity and carries both configuration (`Difficulty`, `Game`, optional `TimeLimit`, `DoAfterDelay`) and server-only runtime state of the current attempt. Runtime fields are not networked; clients only see what `HackBuiState` carries. Fields used per game are listed in the game docs.
- `HackableSystem` (server) owns the whole lifecycle. `HackBoundUserInterface` / `HackWindow` (client) are one BUI and one window for both games; the window swaps between a `PipeGridControl` and a `MinesweeperGridControl`.
- `HackUiKey.Key` is the BUI key. An entity needs both `Hackable` and a `UserInterface` entry with `HackBoundUserInterface` for that key. Currently the airlock base prototype (`Airlock`, Medium) and the secure crate base (`CrateBaseSecure`, Easy) carry them; `Game` is left at its default (pipes), so Minesweeper is not placed on any prototype yet.
- Shared types: `HackBuiState` (server to client; fields for both games, `Game` selects which are meaningful), `HackSubmitMessage` (pipes), `HackMinesweeperActionMessage` (Minesweeper), `HackDoAfterEvent`, enums `HackDifficulty` (Easy/Medium/Hard) and `HackGame` (Pipes/Minesweeper).

## Attempt lifecycle
- Entry is an `AlternativeVerb` ("Hack"), offered when the user can interact and reach the target and `CanHack` holds: an entity with a `LockComponent` is hackable only while locked; anything else is always hackable. If `DoAfterDelay` is positive a do-after (break on move, needs a hand) runs first; `HackDoAfterEvent` re-checks `CanHack` and then opens the window.
- `StartHack` creates a new puzzle (`NewPuzzle`) only when none exists, the previous attempt is locked out, or its end time has passed; otherwise the open attempt is reused, so everybody who opens the entity joins the same attempt. It then opens the BUI for the user and pushes state.
- Each attempt has an `EndTime` (server `CurTime`-based; the client timer counts down to it from the pushed value). `TimeLimit` overrides the per-difficulty default from the game's `DefaultTime` lookup. The server `Update` loop locks out any attempt whose end time passed (`LockedOut`, pushes state; pipe boards are additionally re-scrambled).
- Lockout makes the window show a black "access restricted" panel of the last puzzle's size. Re-opening the entity after a lockout starts a fresh attempt immediately; there is no cooldown between attempts.
- Success runs `ApplyEffect` for the acting user: unlock a locked `LockComponent`; send `GotEmaggedEvent` with `EmagType.Access` if the entity has an `AccessReaderComponent` or `DoorComponent`; open a closed `WiresPanelComponent`; popup. It then closes the UI for everyone and resets the runtime state (size 0, no end time), so the next open generates a new puzzle.
- Every client message is range-checked with `InRangeUnobstructed` against the actor, and validated against the server state (game, not locked, not expired).

## Client window
- `HackWindow` is a `DefaultWindow` with the Maid styling classes (`StyleClassMaidTexturedBackground`, `StyleClassMaidTransparentBackground`) and a timer label above the board. Each non-lockout state push may change board type and size, so it resets `SetSize` and re-measures. The lock panel keeps the old board's size so the window does not jump.
- A lost Minesweeper board is displayed for a short fixed delay before the lock panel replaces it (window-side timer); the timer label is frozen during that delay.

## Localization
- `_Maid/hacking.ftl` exists for `en-US` and `ru-RU` (verb, window title, time left, access restricted, success, difficulty names; the `hack-difficulty-*` strings are defined but currently unused). Minesweeper adds no strings: numbers, flags and the face are drawn, not localized.

## Tests
- `PipePuzzleTest` and `MinesweeperPuzzleTest` cover only the shared logic (generation, solved check, solver). Server flow, client controls and multiplayer behaviour have no tests and were never run in a live game.

## Known gaps
- Hack difficulty/game is chosen only by prototype data; nothing picks Minesweeper automatically and no prototype uses it.
- The hack effect for non-door, non-lock, non-panel entities is only the popup.
- Lockout has no cooldown or penalty beyond the lost attempt.
