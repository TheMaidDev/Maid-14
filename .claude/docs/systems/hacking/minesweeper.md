# Hacking: Minesweeper

Second game (`Game = Minesweeper` on `HackableComponent`). One shared board per hackable entity: the server holds all state, clients only draw it and send moves. Pure logic is in `MinesweeperPuzzle` and `MinesweeperSolver` (Shared); the UI is `MinesweeperGridControl`. Lifecycle, effects and lockout are in `../hacking.md`.

## Board state (server)
- `NewPuzzle` allocates the empty board: size and time from per-difficulty lookups (`SizeFor`, `DefaultTime`; `MinesFor` supplies the mine count at the first reveal and in the pushed state), a random `Seed`, revealed and mark arrays, no mine layout. Marks are 0 none, 1 flag, 2 question mark.
- The mine layout (`Mines`) does not exist until the first successful reveal by any player. That reveal calls `GenerateNoGuess` for the clicked cell; a click on a flagged or already revealed cell, a flag, or a chord never creates it (a chord needs the layout and a revealed number, so it cannot come first).
- Winning is checked after every move: all safe cells revealed (`IsSolved`). Then the success flow runs (final board under the success overlay, board reset, `ApplyEffect` for the acting user; see `../hacking.md`).
- Hitting a mine (directly or through a chord) records the hit cell, sets `LockedOut`, counts a failure toward `RetryCount` and ends the attempt for everyone; the next open creates a new board unless the entity is now hack-locked.

## Moves and replication
- One message type, `HackMinesweeperActionMessage` (cell + action): reveal, cycle mark (none -> flag -> question -> none), chord. Reveal flood-fills through zero cells and skips flagged cells; chord opens the unflagged neighbours of a revealed number when the neighbouring flags equal the number (a wrong flag can detonate).
- After each move the server pushes `HackBuiState` to all viewers. The board travels as one `Cells` byte array (`ToCells`): 0-8 revealed number, then constants for covered, flag, question, mine, hit mine and wrong flag. Mines are included only when the state is `Lost`; otherwise a client never receives the layout, and the solution cannot be read from the state.

## Generation (no forced guesses)
- `Generate` is deterministic from `(seed, first click)`: it keeps the clicked cell and its 8 neighbours mine-free and shuffles the rest (the clicked cell is therefore always a zero and flood-fills).
- `GenerateNoGuess` tries successive seeded candidates until `MinesweeperSolver.IsSolvable` accepts one, falling back to the last candidate after a bounded number of attempts. The solver simulates a player from the first reveal using only the single-cell rule and the subset rule (two numbers whose unknown-neighbour sets nest); it never guesses and ignores the global mine count. A layout that needs anything stronger is rejected, which also rules out forced 50/50s. Generation cost is small (the test only logs timing, it asserts none).

## Client behaviour
- Left click reveals a covered cell, or chords on a revealed number; right click cycles marks; middle click (`ContentKeyFunctions.MouseMiddle`) chords. Middle click only arrives where that key function is bound (the human/ghost input contexts), so left-click chord is the portable path.
- The control is a pure renderer of `Cells`: it draws bevelled covered cells, numbers with the classic palette (lightened for dark backgrounds), procedural flag/mine/question/face shapes (no textures), a red LCD-coloured mine counter drawn as monospace text (mines minus flags; negative shown as `-NN`, magnitude clamped to 99) and a face (smile, pressed "oh", dead). Fonts are cached per size. While a mouse button is held the face switches to "oh".
- On a `Lost` state the window shows the revealed mines and wrong flags for a short fixed time, then the normal lock panel. While lost the control accepts no input.

## Known gaps
- Never run in a live client or with two players; only the shared logic is unit-tested. The first things to check in a run: update flow of shared state to multiple open windows, middle click, lose-animation timing against the server lockout push.
- A mine hit costs every player the attempt; with shared boards one griefer can fail the hack for everybody (and, with a retry limit, hack-lock it).
- The solver is weaker than a strong human, so some solvable-by-advanced-logic boards are never generated (intended: no-guess is guaranteed only for the two rules).
- A winning move by one player applies the effect to that player only.
