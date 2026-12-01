# Hacking

Players break the access of an entity by playing its minigame (`minigames.md`) instead of using an ID or an emag. The layer is thin: the game itself knows nothing about locks. Code is Maid-owned in the `_Maid/Hacking` folders (Shared, Server).

## Pieces
- `HackableComponent` marks the entity: `DoAfterDelay` before the window opens and `WinMood` (mood effect for the winner). It needs a `MiniGameComponent` and the minigame BUI entry on the same entity; the Airlock and CrateBaseSecure prototypes get all three from a partial prototype under `_Maid/Entities/Structures` (Airlock Medium, crates Easy, pipes, Nanotrasen style). Test crates `CrateHackTest*` (Central Command access only; every game and difficulty, a retry-limited one, a 50/50 one, an explosive one) set `MiniGame` fields.
- `HackableSystem` (server): the "Hack" alternative verb, do-after, examine hints, `CanHack`, `TryStartHack`, `ForceHack`, the win effect and the explosive variant.
- `IceBreakerSystem` / `IceBreakerComponent`: the I.C.E. Breaker item.

## Starting
- `CanHack` is false while a failure detonation is pending. Otherwise: an entity with a `LockComponent` is hackable while locked; one with an access reader but no lock while its access lists are non-empty (an already opened airlock offers nothing); one with neither always.
- The verb needs interaction, complex interaction, hands, reach and `CanHack`; retries exhausted shows it disabled. A positive `DoAfterDelay` runs a do-after first. `HackableSystem` cancels `MiniGameStartAttemptEvent` when `CanHack` fails, so the same rule applies to every start path.
- The lock opening by other means closes every window and resets the board (`CloseAndReset`); the failure counter stays.

## Win effect
- On `MiniGameWonEvent` (or `ForceHack`): write an admin log `LogType.MiniGameHack` (High) naming the winner, the target and all participants; unlock a locked `LockComponent`; clear the main access reader's `AccessLists` (open access; the reader stays, the door is not opened or bolted); open a closed wires panel; apply `WinMood` to the winner (the player who made the last move); popup.
- `ForceHack` refuses while the previous win overlay is showing and otherwise goes through `ForceWin`, so windows show the same overlay and the counter resets.

## Explosive variant
- `HackFailureExplosionComponent` (Shared, behaviour server-only) on a hackable: every `MiniGameLostEvent` schedules `ExplodeAt` after the event's delay (mine hit: after the loss animation; timeout: next update). Pending detonation blocks hacking. The detonation closes windows, ejects mobs from containers, deletes other contents, queues a small explosion (fields for type and intensities) and destroys the entity; `HackableSystem.Update` scans only entities with the component. The delay is the shared constant, not a client signal.

## I.C.E. Breaker
- `IceBreaker` / `IceBreakerLimited` (`Charges`, null = unlimited; `Delay`). `AfterInteractEvent` on a reachable hackable: refused with a popup without charges or when `CanHack` is false; otherwise a do-after ends in `ForceHack`, bypassing the game and the retry lock. A charge is spent only if `ForceHack` succeeded.

## Tests
- `HackingTest` (integration): unlocking mid-attempt closes the window and resets the board while keeping the counter; timeouts on the retry-limited crate until it is locked; `ForceHack` unlocks it, clears the access lists, resets the counter and shows the win overlay; pipe moves through the real BUI path; a mine hit keeps the lost board for viewers who join; the explosive crate destroys itself and its contents. The I.C.E. Breaker interaction, the verb and a timeout detonation have no tests.

## Known gaps
- Difficulty and game are chosen only by prototype data.
- The effect applies to the winner only; participants appear in the log, not in the effect.
- `DoAfterDelay` is set by no prototype.
- An explosive crate has no examine hint.
