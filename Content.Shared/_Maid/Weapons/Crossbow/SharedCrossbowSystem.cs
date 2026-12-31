using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Shared._Maid.Weapons.Crossbow;

public abstract class SharedCrossbowSystem : EntitySystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] protected readonly SharedContainerSystem Container = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private const string AmmoContainer = "ballistic-ammo";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrossbowComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<CrossbowComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<CrossbowComponent, AttemptShootEvent>(OnAttemptShoot);
    }

    private void OnInserted(Entity<CrossbowComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != AmmoContainer || _timing.ApplyingState)
            return;

        // A thrown rod is not a gunshot.
        EnsureComp<AmmoComponent>(args.Entity).MuzzleFlash = null;
        UpdateVisuals(ent);
    }

    private void OnRemoved(Entity<CrossbowComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != AmmoContainer || _timing.ApplyingState || TerminatingOrDeleted(ent))
            return;

        ent.Comp.Drawn = false;
        Dirty(ent);
        UpdateVisuals(ent);
    }

    private void OnAttemptShoot(Entity<CrossbowComponent> ent, ref AttemptShootEvent args)
    {
        if (!ent.Comp.Drawn)
            args.Cancelled = true;
    }

    /// <summary>
    /// Takes a single piece out of a stack of rods or telecrystals: the gun and the slot would swallow it whole.
    /// Has to run before both of them.
    /// </summary>
    protected void OnInteractUsing(Entity<CrossbowComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<StackComponent>(args.Used, out var stack))
            return;

        if (stack.StackTypeId == ent.Comp.BoltStack.Id)
        {
            // Rods made in a full bundle are not recognised as ammunition even when a single one is left of them.
            var loaded = IsLoaded(ent);
            if (!loaded && stack.Count == 1 && _tag.HasTag(args.Used, ent.Comp.BoltTag))
                return;

            // Handled even if there is no place for the rod, otherwise it would be used on the floor behind the crossbow.
            args.Handled = true;
            if (!loaded)
                LoadBolt(ent, args.Used, args.User, args.ClickLocation);
        }
        else if (stack.StackTypeId == ent.Comp.CrystalStack.Id && stack.Count > 1)
        {
            if (Container.TryGetContainer(ent, ent.Comp.CrystalSlot, out var slot) && slot.ContainedEntities.Count > 0)
                return;

            args.Handled = true;
            InsertCrystal(ent, args.Used, args.User);
        }
    }

    /// <summary>
    /// Draws a loaded crossbow. Has to run before the gun, which unloads the bolt on the same press.
    /// </summary>
    protected void OnUseInHand(Entity<CrossbowComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || ent.Comp.Drawn || !IsLoaded(ent))
            return;

        args.Handled = true;
        ent.Comp.Drawn = true;
        Dirty(ent);
        _audio.PlayPredicted(ent.Comp.SoundDraw, ent, args.User);
        UpdateVisuals(ent);
    }

    protected virtual void LoadBolt(Entity<CrossbowComponent> ent, EntityUid stack, EntityUid user, EntityCoordinates click)
    {
    }

    protected virtual void InsertCrystal(Entity<CrossbowComponent> ent, EntityUid stack, EntityUid user)
    {
    }

    private bool IsLoaded(Entity<CrossbowComponent> ent)
    {
        return Container.TryGetContainer(ent, AmmoContainer, out var ammo) && ammo.ContainedEntities.Count > 0;
    }

    private void UpdateVisuals(Entity<CrossbowComponent> ent)
    {
        var state = CrossbowState.Base;
        if (IsLoaded(ent))
            state = ent.Comp.Drawn ? CrossbowState.Drawn : CrossbowState.Loaded;

        _appearance.SetData(ent, CrossbowVisuals.State, state);
    }
}
