# Minigames (pipes, Minesweeper)

Server-authoritative puzzle windows on an entity, independent of what a win means. Two games share all plumbing: the pipe puzzle (`minigames/pipes.md`) and Minesweeper (`minigames/minesweeper.md`). Consumers listen to the events below: the hacking layer (`hacking.md`) and the arcade cabinet (`MiniGameArcadeComponent`). Code is Maid-owned, in the `_Maid/MiniGames` folders of Shared, Client and Server (unit tests under `Content.Tests/*/_Maid/MiniGames`).

## Pieces
- `MiniGameComponent` (Shared, networked with empty state so clients can read prototype data) holds configuration (`Game`, `Difficulty`, window `Style`, optional `TimeLimit`, `RetryCount`, Minesweeper-only `FiftyFifty`) and server-only runtime state of the current board, the failure counter (`Failures`, `RetriesExhausted`) and the players who moved on the board (`Participants`, `LastPlayer`). Clients only see `MiniGameBuiState`.
- `MiniGameSystem` (server) owns the lifecycle. Its public API: `TryStart` (opens the window, joins or creates a board), `CanStart`, `CloseAndReset`, `CloseUi`, `ForceWin`. A server-only `ActiveMiniGameComponent` marks entities with a running attempt so the update loop skips idle ones.
- `MiniGameUiKey.Key` is the BUI key; an entity needs `MiniGame` plus a `UserInterface` entry with `MiniGameBoundUserInterface` for it. `MiniGameBoundUserInterface` / `MiniGameWindow` (client) are one BUI and one window for both games; the window swaps between `PipeGridControl` and `MinesweeperGridControl`.
- Shared types: `MiniGameBuiState` (server to client; `Game` selects the meaningful fields, `RetriesExhausted`, `Solved`, `Attempt`, `LossStart`; constants `SuccessDisplayTime` and `LossDisplayTime`), the move messages `MiniGameRotateMessage` and `MiniGameMinesweeperActionMessage`, enums `MiniGameType`, `MiniGameDifficulty`, `MiniGameStyle`.

## Events (raised on the entity, by ref)
- `MiniGameStartAttemptEvent`: before a new attempt can start; a handler sets `Cancelled` to refuse (hacking: nothing left to hack; arcade: no power). Open windows are not affected.
- `MiniGameWonEvent(Winner, Participants)`: the board was solved. `Winner` made the last move; `Participants` is everybody who moved on the board, winner included. `ForceWin` raises it with the given user as the only participant.
- `MiniGameLostEvent(DisplayDelay)`: a timeout (delay zero) or a Minesweeper mine hit (delay `LossDisplayTime`, the loss animation).
- `MiniGameRetriesExhaustedEvent`: `Failures` just reached a positive `RetryCount`.

## Attempt lifecycle
- `TryStart` refuses while the previous win overlay is showing, when retries are exhausted, or when a start-attempt handler cancels. It opens the BUI first (if the engine refuses, nothing starts, so no attempt runs unseen). A new board is created only when none exists, the previous attempt is locked out or its end time passed; otherwise everybody joins the same board. During the loss animation after a mine hit the lost board is reused too.
- The board lives only in server runtime fields; clients send single moves, and every accepted move pushes a new state to every open window. Each attempt has an `EndTime` (server `CurTime`); `TimeLimit` overrides the per-difficulty default. The update loop locks out expired attempts (`LockedOut`; pipe boards are re-scrambled) and counts the failure exactly once; a closed window or a disconnected player does not dodge it.
- Lockout shows a black panel of the last board's size; re-opening starts a fresh board at once, there is no cooldown. With a positive `RetryCount`, every failure increments `Failures`; at the limit new attempts are refused and windows show the lock panel with a different text. The counter is runtime-only and reset only by a win.
- Win: the board and `Failures` reset, then `MiniGameWonEvent` is raised. If a window is open, a final `Solved` state keeps it open with a green overlay for `SuccessDisplayTime`; the server closes the UI at the same time (`SuccessCloseAt`). No new attempt starts until then.
- Move handlers validate against server state (game, not locked out, not expired, bounds, attempt id for pipes), require `CanComplexInteract` (the engine only checks plain interaction for BUI messages) and `InRangeUnobstructed`; an actor out of reach gets their window closed. Players are recorded in `Participants` only after passing these checks. There is no rate limit.

## Client window
- `MiniGameWindow` is a `DefaultWindow` with a timer panel above a board panel. When the game or size changes, or the window returns from the lock panel, it fits itself to its content (clears `SetSize` to NaN, measures, makes that the minimum size). The very first fit, before any layout, keeps the position the engine restored. The timer label is set only when the shown second changes; the lock panel shows 00:00.
- Style: `MiniGameStyle` (Nanotrasen navy/white, Syndicate black/red) is sent in every state and read from the networked component when the BUI opens. `MiniGameStylePalette` holds one colour set per style; `ApplyStyle` recolours with code overrides, not stylesheet rules.
- Texts are in `_Maid/minigames.ftl` (en-US, ru-RU): neutral wording (game over, solved, no attempts left).
- The success overlay swallows clicks; a lost Minesweeper board plays the loss animation (see the game doc) before the lock panel.

## Arcade cabinet
- `MiniGameArcadeComponent` lists `Games` and a `WinMood`. `MiniGameArcadeSystem` (server): activating plays the current game, an alternative verb per game switches to it (refused while someone is mid-game on the other one), `MiniGameStartAttemptEvent` is cancelled without power, a win shows a popup and applies the mood. Prototype `MiniGameArcade` (parent `ArcadeBase`, Pipes Easy) is the test cabinet. It uses no hacking components.

## Tests
- `PipePuzzleTest`, `MinesweeperPuzzleTest` (including chord cases), `MiniGameRetryTest` and `MiniGameStylePaletteTest` (Content.Tests); `MiniGameTest` (integration: arcade power gate, participants, solve through the BUI path). Hacking-side integration tests are in `hacking.md`. Client rendering, prediction, the loss animation with sound and multi-player behaviour were never run in a live client.

## Known gaps
- Shared boards let any player in range undo or sabotage another's progress; a mine hit costs everyone the attempt.
- Minesweeper moves carry no attempt id, so a move in flight when a new attempt starts applies to the new board.
- A viewer who becomes unable to interact keeps the window open; a predicted pipe click stays shown until the next new board.
- Wording of the lock/win texts is neutral for every consumer; hacking has no themed text.
