using Content.Server.Construction;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Interaction;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class RunicMetalComponent : Component
{
}

public sealed class RunicConstructionSystem : EntitySystem
{
    private static readonly ProtoId<ConstructionPrototype> Girder = "CultGirder";

    [Dependency] private readonly ConstructionSystem _construction = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RunicMetalComponent, AfterInteractEvent>(OnMetalUsed);
    }

    private void OnMetalUsed(Entity<RunicMetalComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not null ||
            !HasComp<BloodCultistComponent>(args.User))
            return;

        args.Handled = true;
        BuildGirder(args.User, ent.Owner, args.ClickLocation);
    }

    private async void BuildGirder(EntityUid user, EntityUid material, EntityCoordinates location)
    {
        await _construction.TryStartStructureConstruction(user, Girder.Id, location, Angle.Zero,
            with: GetNetEntity(material));
    }
}
