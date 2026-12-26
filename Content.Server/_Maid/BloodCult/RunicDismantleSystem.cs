using Content.Shared._Maid.BloodCult;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class RunicDismantleComponent : Component
{
    [DataField]
    public EntProtoId? Replacement;
}

public sealed class RunicDismantleSystem : EntitySystem
{
    private static readonly EntProtoId Dagger = "RitualDagger";
    private static readonly EntProtoId RunicSheet = "CultRunicMetal1";

    [Dependency] private readonly SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RunicDismantleComponent, AfterInteractUsingEvent>(OnDismantle);
    }

    private void OnDismantle(Entity<RunicDismantleComponent> ent, ref AfterInteractUsingEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target != ent.Owner || TerminatingOrDeleted(ent.Owner)
            || !HasComp<BloodCultistComponent>(args.User) || MetaData(args.Used).EntityPrototype?.ID != Dagger.Id)
        {
            return;
        }

        args.Handled = true;
        var coordinates = Transform(ent.Owner).Coordinates;
        Del(ent.Owner);
        var sheet = SpawnAttachedTo(RunicSheet, coordinates);
        if (ent.Comp.Replacement is { } replacement)
        {
            SpawnAttachedTo(replacement, coordinates);
            _hands.PickupOrDrop(args.User, sheet, checkActionBlocker: false);
        }
    }
}
