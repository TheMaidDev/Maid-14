using Content.Server._EinsteinEngines.Traits.Assorted;
using Content.Shared.Cloning.Events;

namespace Content.Server._Maid.Cloning;

/// <summary>
///     Copies <see cref="ForeignerTraitComponent"/> to clones for cloning settings that list it in event components.
///     Adding the trait spawns a new translator in the clone's hands, so clones made without belongings
///     (cloning pod) only keep their language knowledge and get no translator.
/// </summary>
public sealed class ForeignerCloningSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ForeignerTraitComponent, CloningEvent>(OnCloning);
    }

    private void OnCloning(Entity<ForeignerTraitComponent> ent, ref CloningEvent args)
    {
        if (!args.Settings.EventComponents.Contains(Factory.GetComponentName<ForeignerTraitComponent>()))
            return;

        if (args.Settings.CopyEquipment == null)
            return;

        CopyComp(ent, args.CloneUid, ent.Comp);
    }
}
