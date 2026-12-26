using Content.Shared.ActionBlocker;
using Content.Shared.Interaction;
using Content.Shared.Movement.Events;

namespace Content.Shared._Maid.Weapons.Crossbow;

public abstract class SharedImpaledSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ImpaledComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ImpaledComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ImpaledComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
        SubscribeLocalEvent<ImpaledComponent, InteractHandEvent>(OnInteractHand, before: [typeof(InteractionPopupSystem)]);
    }

    private void OnStartup(Entity<ImpaledComponent> ent, ref ComponentStartup args)
    {
        _blocker.UpdateCanMove(ent);
    }

    private void OnShutdown(Entity<ImpaledComponent> ent, ref ComponentShutdown args)
    {
        _blocker.UpdateCanMove(ent);
    }

    private void OnUpdateCanMove(Entity<ImpaledComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }

    private void OnInteractHand(Entity<ImpaledComponent> ent, ref InteractHandEvent args)
    {
        // Not the time for hugs.
        if (!args.Handled && TryPullOut(ent, args.User))
            args.Handled = true;
    }

    /// <summary>
    /// Clicking the victim or its attempts to walk away start pulling the bolt out, the same way as clicking the bolt itself.
    /// </summary>
    protected virtual bool TryPullOut(Entity<ImpaledComponent> ent, EntityUid user)
    {
        return ent.Comp.Bolt != null;
    }
}
