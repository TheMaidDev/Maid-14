# Hacking minigames (HackTubes)

Players hack a locked entity through a minigame window instead of using access or an emag. Two games exist and share all plumbing: the pipe puzzle (`hacking/pipes.md`) and Minesweeper (`hacking/minesweeper.md`). Code is Maid-owned, in the `_Maid/Hacking` folders of Shared, Client and Server (plus a unit-test folder under `Content.Tests/Shared/_Maid/Hacking`).

## Pieces
- `HackableComponent` marks a hackable entity and carries both configuration (`Difficulty`, `Game`, optional `TimeLimit`, `DoAfterDelay`, `RetryCount`) and server-only runtime state of the current attempt plus the failure counter (`Failures`, `HackLocked`). Runtime fields are not networked; clients only see what `HackBuiState` carries. Fields used per game are listed in the game docs.
- `HackableSystem` (server) owns the whole lifecycle; its public `CanHack` and `ForceHack` are what other systems use. `IceBreakerSystem` (server) drives the I.C.E. Breaker item (see below). `HackBoundUserInterface` / `HackWindow` (client) are one BUI and one window for both games; the window swaps between a `PipeGridControl` and a `MinesweeperGridControl`.
- `HackUiKey.Key` is the BUI key. An entity needs both `Hackable` and a `UserInterface` entry with `HackBoundUserInterface` for that key. The airlock base prototype (`Airlock`, Medium) and the secure crate base (`CrateBaseSecure`, Easy) carry them with the default game (pipes). Debug-category test crates in the Maid crate prototypes (`CrateHackTest*`, Central Command access only) cover every game/difficulty pair plus one Minesweeper crate with a retry limit (`CrateHackTestRetryLimited`).
- Shared types: `HackBuiState` (server to client; fields for both games, `Game` selects which are meaningful, `HackLocked` flags the retry lock), `HackRotateMessage` (pipes), `HackMinesweeperActionMessage` (Minesweeper), `HackDoAfterEvent`, `IceBreakerDoAfterEvent`, enums `HackDifficulty` (Easy/Medium/Hard) and `HackGame` (Pipes/Minesweeper).

## Attempt lifecycle
- Entry is an `AlternativeVerb` ("Hack"), offered when the user can interact and reach the target and `CanHack` holds: an entity with a `LockComponent` is hackable only while locked; anything else is always hackable. On a hack-locked entity the verb is shown disabled with a reason, and starting is refused with a popup. If `DoAfterDelay` is positive a do-after (break on move, needs a hand) runs first; `HackDoAfterEvent` re-checks `CanHack` and the hack lock and then opens the window.
- Both games are server-authoritative and shared per entity: the board lives only in the server-side runtime fields, clients send single moves, and after every accepted move the server pushes the new `HackBuiState` to every open window of that entity.
- `StartHack` creates a new puzzle (`NewPuzzle`) only when none exists, the previous attempt is locked out, or its end time has passed; otherwise the open attempt is reused, so everybody who opens the entity joins the same attempt. It then opens the BUI for the user and pushes state.
- Each attempt has an `EndTime` (server `CurTime`-based; the client timer counts down to it from the pushed value). `TimeLimit` overrides the per-difficulty default from the game's `DefaultTime` lookup. The server `Update` loop locks out any attempt whose end time passed (`LockedOut`, pushes state; pipe boards are additionally re-scrambled).
- Lockout makes the window show a black "access restricted" panel of the last puzzle's size. Re-opening the entity after a lockout starts a fresh attempt immediately; there is no cooldown between attempts.
- Retry limit: every failed attempt (timeout lockout in `Update`, or a Minesweeper mine hit) increments `Failures` when `RetryCount` is positive (0 = unlimited, nothing counted). When `Failures` reaches `RetryCount` the entity is hack-locked: a popup is shown at the entity, the pushed state carries `HackLocked` so every open window shows the lock panel with "security lockdown" text instead of "access restricted", and no new attempt can start. Examine (details range) shows the remaining attempts after a failure, or the lockdown. The counter is runtime-only (not saved) and survives the lock being opened and re-locked with an ID; only a successful hack resets it, so in practice only the I.C.E. Breaker lifts a hack lock.
- Success (`Succeed`) closes the UI for everyone, resets the runtime board and `Failures`, then runs `ApplyEffect` for the acting user: unlock a locked `LockComponent`; send `GotEmaggedEvent` with `EmagType.Access` if the entity has an `AccessReaderComponent` or `DoorComponent`; open a closed `WiresPanelComponent`; popup. The reset board (size 0, no end time) makes the next open generate a new puzzle.
- Every client message is range-checked with `InRangeUnobstructed` against the actor, and validated against the server state (game, not locked, not expired, index in bounds). Messages for the other game are ignored.

## I.C.E. Breaker
- Item `IceBreaker` (contraband, emag art tinted blue; `IceBreakerLimited` has 3 charges) with `IceBreakerComponent`: optional `Charges` (null = unlimited) and a short `Delay`. Spawnable from the admin menu only; no loot table includes it.
- `AfterInteractEvent` on a reachable entity with `HackableComponent`: refused with a popup if out of charges or if `CanHack` is false (e.g. the lock is already open, no charge spent). Otherwise a do-after (break on move, needs a hand; skipped when `Delay` is 0) ends in `ForceHack`, which re-checks `CanHack` and runs the same `Succeed` path as a solved minigame: bypasses the minigame and the retry lock, closes every open window, resets the failure counter, applies the effect. A charge is spent only if `ForceHack` succeeded. Remaining charges show on examine.

## Client window
- `HackWindow` is a `DefaultWindow` with the Maid styling classes (`StyleClassMaidTexturedBackground`, `StyleClassMaidTransparentBackground`) and a timer label above the board. Because every move triggers a push, the window resets `SetSize` and re-measures only when the board's game or size changes or when it comes back from the lock panel (otherwise a user-resized window would snap back on every move). The lock panel keeps the old board's size so the window does not jump.
- A lost Minesweeper board is displayed for a short fixed delay before the lock panel replaces it (window-side timer); the timer label is frozen during that delay.

## Localization
- `_Maid/hacking.ftl` exists for `en-US` and `ru-RU` (verb, window title, time left, access restricted, success, retry-lock texts, I.C.E. Breaker popups/examine, difficulty names; the `hack-difficulty-*` strings are defined but currently unused). Russian entity names for the I.C.E. Breaker and test crates are in the ru-RU Maid prototype locale (`entities/hacking.ftl`). Minesweeper adds no strings: numbers, flags and the face are drawn, not localized.

## Tests
- `PipePuzzleTest`, `MinesweeperPuzzleTest` and `HackRetryTest` (Content.Tests) cover the shared logic (generation, solved check, solver, retry-lock rule). `HackingTest` (integration, `Tests/_Maid`) drives timeouts on `CrateHackTestRetryLimited` until it is hack-locked, then checks that `ForceHack` unlocks it and resets the counter. Client controls, the I.C.E. Breaker interaction and multiplayer behaviour (shared boards with several viewers) have no tests and were never run in a live game.

## Known gaps
- Hack difficulty/game is chosen only by prototype data; only the debug test crates use Minesweeper or a retry limit.
- The hack effect for non-door, non-lock, non-panel entities is only the popup.
- Without `RetryCount` a lockout has no cooldown or penalty beyond the lost attempt. With it, one griefer on a shared board can burn every attempt.
- Shared boards let any player in range undo or sabotage another's progress; there is no per-player ownership of an attempt.
- The success effect applies to the player whose move finished the puzzle only.
