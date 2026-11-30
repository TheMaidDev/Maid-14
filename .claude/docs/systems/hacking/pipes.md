# Hacking: pipe puzzle

Default game of `HackableComponent` (`Game = Pipes`). The player rotates tiles on an N x N grid until a pipe connects source A to sink B. Shared logic is `PipePuzzle`; drawing and input are `PipeGridControl`. Lifecycle, effects, lockout and the window are in `../hacking.md`.

## Board model
- Row-major grid, `index = y * size + x`, y grows down. Tile types: empty, straight, bend, T, cross (empty is no longer generated: every cell holds a pipe). A tile has a base side mask (N, E, S, W bit flags in clockwise order) and a rotation of 0-3 quarter-turns clockwise; `Mask(type, rot)` gives the open sides.
- Source A and sink B (`PipeEnds`) are each a border cell plus the outer side facing out of the grid. A feeds its cell through that side; B is reached when its cell's outer side is open. Solved means a flood from A's cell (whose outer side must be open) reaches B's cell with B's side open, stepping only between tiles whose facing sides are both open (`Flood` / `IsSolved`; the client uses the same flood for highlighting). An overload without ends uses the old fixed layout (west of the first cell to east of the last), kept for tests.
- Grid size and default time come from per-difficulty lookups (`SizeFor`, `DefaultTime`).

## Generation
- `RandomEnds` picks two different sides and a random cell along each, re-rolling until the two cells are at least `size - 1` steps apart (Manhattan), so A and B appear anywhere on the border and the path is never trivial.
- A randomised DFS builds a self-avoiding path from A's cell to B's cell; path tiles get the type and rotation that fit their entry/exit sides, the outer sides at the two ends (straight or bend only). All other cells get random decoy tiles, then every rotation is randomised (`Scramble`), re-rolling up to 32 times until the board is not already solved, then turning A's tile until it no longer accepts A (always possible for straight and bend). `GenerateWithSolution` also returns the solving rotations and the ends (for tests).
- On timeout the server scrambles again before pushing the locked state.

## Client behaviour
- Left click rotates a tile clockwise, right click counter-clockwise. The client never decides that the puzzle is solved.
- Prediction: each click gets a sequence number (unique per client process), is applied locally at once and kept as a pending move; `HackRotateMessage` carries the tile, direction, sequence number and attempt. The server records, per player, the last sequence number it applied and pushes these acks in the state. On every state the control takes the server rotations as the base, drops its pending moves up to its own ack and re-applies the rest on top. Previously each push simply replaced the local rotations, so with fast clicks (or any push that predated the latest click) tiles visibly turned back and then forward again, which read as server lag. Other players' moves still appear as they happen; a new board (attempt) or the final solved state drops all pending moves. A move the server rejects without acking (practically only on an expired or other board) stays predicted until the board changes.
- A state whose arrays do not match its size, or whose ends are not on the border, is drawn as an empty board.
- The control reserves a padding strip on all four sides for the A/B arrows (A points into its cell, B out of its cell, each with a letter beside it). A live connectivity flood from A tints connected tiles brighter and turns the arrows green.
- Tile art comes from the atmos pipe RSI (`storage*` states); a per-type quarter-turn offset (`ArtOffset`) aligns the art with the base masks. Tile colours are drawn from a station pipe palette and are seeded from the board's tile types, so they stay stable across state pushes.

## Server flow (shared board)
- The server keeps the authoritative types and current rotations on `HackableComponent`; there is one board per entity, joined by everyone who opens it (see the lifecycle in `../hacking.md`), and a re-opened window shows the current progress, not the initial scramble.
- The ends are stored with the board on `HackableComponent` and replicated in `HackBuiState`.
- `OnRotate` ignores the message unless the attempt is a live pipes attempt, the message's attempt matches and the index is in range. If the actor is out of reach it closes that actor's window. Otherwise it turns that tile one quarter in the requested direction, records the actor's sequence number as acked and checks `IsSolved`: unsolved pushes the new state to all viewers; solved runs the success flow (overlay, effect for the acting user; see `../hacking.md`).
- Two simultaneous clicks on the same tile are both applied in arrival order; nothing is rejected as stale.

## Known gaps
- The solution is derivable by the client (it holds the whole board); the server only guarantees that solving happens through rotations it applied.
- Every click is a round trip plus a full-state push to every viewer (whole types and rotations arrays); fine for the current sizes, never measured live.
