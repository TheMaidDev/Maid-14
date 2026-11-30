# Hacking: pipe puzzle

Default game of `HackableComponent` (`Game = Pipes`). The player rotates tiles on an N x N grid until a pipe connects source A to sink B. Shared logic is `PipePuzzle`; drawing and input are `PipeGridControl`. Lifecycle, effects, lockout and the window are in `../hacking.md`.

## Board model
- Row-major grid, `index = y * size + x`, y grows down. Tile types: empty, straight, bend, T, cross (empty is no longer generated: every cell holds a pipe). A tile has a base side mask (N, E, S, W bit flags in clockwise order) and a rotation of 0-3 quarter-turns clockwise; `Mask(type, rot)` gives the open sides.
- Source A feeds the west side of cell (0,0); sink B leaves through the east side of the last cell. Solved means a depth-first walk from cell 0 reaches the last cell with its east side open (cell 0 must also have its west side open, since A feeds it), stepping only between tiles whose facing sides are both open (`IsSolved`).
- Grid size and default time come from per-difficulty lookups (`SizeFor`, `DefaultTime`).

## Generation
- A randomised DFS builds a self-avoiding path from the first to the last cell; path tiles get the type and rotation that fit their entry/exit sides (straight or bend only). All other cells get random decoy tiles, then every rotation is randomised (`Scramble`), re-rolling up to 32 times until the board is not already solved, then forcing the first tile off-axis. `GenerateWithSolution` also returns the solving rotations (for tests).
- On timeout the server scrambles again before pushing the locked state.

## Client behaviour
- Left click rotates a tile clockwise, right click counter-clockwise. The control applies the rotation locally at once (optimistic) and raises `Rotated` (tile index, direction); the window sends `HackRotateMessage`. The client never decides that the puzzle is solved.
- Every `SetPuzzle` call (each state push) replaces the local rotations with the server's, so a dropped or rejected move is undone by the next push and moves of other players appear as they happen. A state whose arrays do not match its size is drawn as an empty board.
- A live connectivity flood from A (same rules as `IsSolved`) tints connected tiles brighter and turns the A/B arrows green.
- Tile art comes from the atmos pipe RSI (`storage*` states); a per-type quarter-turn offset (`ArtOffset`) aligns the art with the base masks. Tile colours are drawn from a station pipe palette and are seeded from the board's tile types, so they stay stable across state pushes.

## Server flow (shared board)
- The server keeps the authoritative types and current rotations on `HackableComponent`; there is one board per entity, joined by everyone who opens it (see the lifecycle in `../hacking.md`), and a re-opened window shows the current progress, not the initial scramble.
- `OnRotate` ignores the message unless the attempt is a live pipes attempt and the index is in range. If the actor is out of reach it closes that actor's window. Otherwise it turns that tile one quarter in the requested direction and checks `IsSolved`: unsolved pushes the new state to all viewers; solved closes the UI for everyone, resets the board and applies the effect for the acting user.
- Two simultaneous clicks on the same tile are both applied in arrival order; nothing is rejected as stale.

## Known gaps
- The solution is derivable by the client (it holds the whole board); the server only guarantees that solving happens through rotations it applied.
- Every click is a round trip plus a full-state push to every viewer (whole types and rotations arrays); fine for the current sizes, never measured live.
