# Dismember

Port of Pudge's ultimate from Dota 2 (patch 7.42, maxed-ultimate values) as an entity-target action. Any mob gets it by adding `DismemberAbilityComponent` (`addcomp <uid> DismemberAbility`); the component grants `ActionDismember` on map init and removes it on shutdown.

## Flow
- Cast on a living or critical mob within 2 tiles (dead targets are refused). Cooldown 20 s.
- The channel is a do-after on the caster (progress bar, `RequireCanInteract` so stuns and crit break it, distance threshold breaks it if the victim gets teleported away). A runtime `DismemberChannelingComponent` lives on the caster while it runs.
- The do-after's own `BreakOnMove` is off on purpose: it also trips when the victim moves, and the pull always moves the victim. Caster movement is checked in the system's update against the cast position instead (`MoveBreakThreshold`).
- Every 0.5 s, starting on cast, a bite stuns the victim until shortly after the next bite, deals `DamagePerTick` and heals the caster for the amount dealt. A full channel is 6 bites (2.75 s).
- Each frame the victim is pulled toward the caster at `PullSpeed` (stops at `PullMinDistance`, skipped while buckled).
- Flavour: random shout from `Shouts` on cast, bite arc effect and gore sounds per bite, jitter on the victim, caster turns to face it, popups for caster, victim and onlookers, special popup if the victim dies mid-channel.

## Shitmed pitfalls
- `TryChangeDamage` on a body returns a per-part delta that doesn't reflect what was dealt; the dealt amount is measured as the change in the victim's `TotalDamage`.
- Healing a body with `targetPart: null` lands on one random part, usually an undamaged one, so the heal does nothing. The caster heal uses `TargetBodyPart.All` with `SplitEnsureAllDamaged`, weighted by the caster's existing brute types.

## Not ported
Linken's Sphere, spell immunity, Scepter/Shard, facets, Strength scaling (damage is a flat `DamagePerTick`).
