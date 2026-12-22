using Content.Server.Storage.EntitySystems;
using Content.Shared._Maid.Chemistry;
using Content.Shared.Emag.Systems;

namespace Content.Server._Maid.Chemistry;

public sealed class EmagDispenserContainersSystem : EntitySystem
{
    [Dependency] private readonly EmagSystem _emag = default!;
    [Dependency] private readonly StorageSystem _storage = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmagDispenserContainersComponent, GotEmaggedEvent>(OnEmagged);
    }

    private void OnEmagged(Entity<EmagDispenserContainersComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction) || _emag.CheckFlag(ent, EmagType.Interaction))
            return;

        args.Handled = true;

        // Anything that doesn't fit is left next to the dispenser.
        foreach (var container in ent.Comp.Containers)
        {
            _storage.Insert(ent, Spawn(container, Transform(ent).Coordinates), out _, playSound: false);
        }
    }
}
