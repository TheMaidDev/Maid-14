using Content.Shared.Inventory.Events;

namespace Content.Shared._Maid.MagneticGloves;

public sealed class SharedMagneticGlovesSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MagneticGlovesComponent, BeingUnequippedAttemptEvent>(OnUnequipAttempt);
    }

    /// <summary>
    /// Whether the entity's magnetic gloves currently stop others from taking items out of its hands.
    /// </summary>
    public bool PreventsTheft(EntityUid uid)
    {
        return TryComp<MagneticGripComponent>(uid, out var grip) && grip.PreventTheft;
    }

    private void OnUnequipAttempt(Entity<MagneticGlovesComponent> ent, ref BeingUnequippedAttemptEvent args)
    {
        if (!ent.Comp.Enabled || !ent.Comp.Advanced || args.Unequipee == args.UnEquipTarget)
            return;

        args.Reason = "magnetic-gloves-cant-strip";
        args.Cancel();
    }
}
