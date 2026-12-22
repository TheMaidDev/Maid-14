using Content.Server.Storage.EntitySystems;
using Content.Shared._Maid.Chemistry;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Interaction;

namespace Content.Server._Maid.Chemistry;

public sealed class EmagDispenserContainersSystem : EntitySystem
{
    [Dependency] private readonly EmagSystem _emag = default!;
    [Dependency] private readonly StorageSystem _storage = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmagDispenserContainersComponent, GotEmaggedEvent>(OnEmagged);
        SubscribeLocalEvent<EmagDispenserContainersComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(StorageSystem), typeof(ItemSlotsSystem)]);
    }

    /// <summary>
    /// The storage swallows every click with an item, so the emag has to be used before it.
    /// </summary>
    private void OnInteractUsing(Entity<EmagDispenserContainersComponent> ent, ref InteractUsingEvent args)
    {
        if (!args.Handled && HasComp<EmagComponent>(args.Used))
            args.Handled = _emag.TryEmagEffect(args.Used, args.User, ent);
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
