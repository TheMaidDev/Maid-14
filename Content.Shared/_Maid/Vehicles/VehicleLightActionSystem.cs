using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Light.Components;

namespace Content.Shared._Maid.Vehicles;

/// <summary>
///     Gives the headlight button to whoever sits on a vehicle that has a headlight.
/// </summary>
public sealed class VehicleLightActionSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UnpoweredFlashlightComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<UnpoweredFlashlightComponent, UnstrappedEvent>(OnUnstrapped);
    }

    private void OnStrapped(Entity<UnpoweredFlashlightComponent> ent, ref StrappedEvent args)
    {
        if (ent.Comp.ToggleActionEntity is { } action)
            _actions.GrantContainedAction(args.Buckle.Owner, ent.Owner, action);
    }

    private void OnUnstrapped(Entity<UnpoweredFlashlightComponent> ent, ref UnstrappedEvent args)
    {
        // The client may leave the seat before it learns that it was given the button.
        if (ent.Comp.ToggleActionEntity is not { } uid
            || !TryComp<ActionComponent>(uid, out var action)
            || action.AttachedEntity != args.Buckle.Owner)
            return;

        _actions.RemoveProvidedAction(args.Buckle.Owner, ent.Owner, uid);
    }
}
