using Content.Client.Weapons.Ranged.Systems;
using Content.Shared._Maid.Weapons.Crossbow;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;

namespace Content.Client._Maid.Weapons.Crossbow;

public sealed class CrossbowSystem : SharedCrossbowSystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrossbowComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(GunSystem), typeof(ItemSlotsSystem)]);
        SubscribeLocalEvent<CrossbowComponent, UseInHandEvent>(OnUseInHand, before: [typeof(GunSystem)]);
    }
}
