using System.Linq;
using Content.Shared._Maid.Weapons.Prod;
using Content.Shared._Shitcode.Weapons.Misc;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory.VirtualItem;

namespace Content.Server._Maid.Weapons.Prod;

public sealed class SnatcherprodSystem : EntitySystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SnatcherprodComponent, StaminaDamageMeleeHitEvent>(OnHit);
    }

    /// <remarks>
    /// The event only comes after the prod spent its charge on the hit, so there is no need to check whether it is
    /// switched on: the last hit of the cell switches it off, but still has to snatch.
    /// </remarks>
    private void OnHit(Entity<SnatcherprodComponent> ent, ref StaminaDamageMeleeHitEvent args)
    {
        var user = Transform(ent).ParentUid;
        if (args.HitEntities.Count == 0 || !HasComp<HandsComponent>(user))
            return;

        var victim = args.HitEntities[0].Entity;
        if (victim == user || !TryComp<HandsComponent>(victim, out var hands))
            return;

        foreach (var held in _hands.EnumerateHeld((victim, hands)).ToArray())
        {
            // A hand that pulls someone or holds a two-handed item holds a placeholder, not a thing to snatch.
            if (HasComp<VirtualItemComponent>(held))
                continue;

            if (!_hands.TryDrop((victim, hands), held, checkActionBlocker: false, doDropInteraction: false)
                || TerminatingOrDeleted(held))
                continue;

            _hands.PickupOrDrop(user, held, checkActionBlocker: false);
            break;
        }
    }
}
