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
- Left click rotates a tile clockwise, right click counter-clockwise. A live connectivity flood from A (same rules as `IsSolved`) tints connected tiles brighter and turns the A/B arrows green.
- Tile art comes from the atmos pipe RSI (`storage*` states); a per-type quarter-turn offset (`ArtOffset`) aligns the art with the base masks. Tile colours are drawn from a station pipe palette and are seeded from the board's tile types, so they stay stable across state pushes.
- When the local board becomes solved the control fires `Solved` once and ignores further clicks; the window sends `HackSubmitMessage` with the rotations.

## Server flow
- The server stores types and the initial scrambled rotations and pushes them in `HackBuiState`. `OnSubmit` ignores everything unless the attempt is a live pipes attempt, the array length matches, `IsSolved` accepts the submitted rotations and the actor is in range; then it applies the effect.

## Known gaps
- Progress is not shared: rotations live only on each player's client; the server never learns intermediate states. Two players see the same starting board but turn their own copies, and a re-opened window shows the initial scramble again. Minesweeper does it the other way (server-authoritative shared board); aligning the pipes with that model is the open design question.
- The client is trusted to report a solution only in the sense that the server re-verifies it; the solution is derivable by the client (it holds the whole board).
