using Content.Shared._Maid.Weapons.Crossbow;
using Content.Shared.Interaction;
using Content.Shared.Movement.Events;
using Robust.Shared.Timing;

namespace Content.Server._Maid.Weapons.Crossbow;

public sealed class ImpaledSystem : SharedImpaledSystem
{
    [Dependency] private readonly CrossbowBoltSystem _bolt = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ImpaledComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<ImpaledComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<ImpaledComponent, EntityTerminatingEvent>(OnTerminating);
    }

    public bool IsImpaled(EntityUid uid)
    {
        return HasComp<ImpaledComponent>(uid);
    }

    public void Impale(EntityUid victim, EntityUid bolt)
    {
        var impaled = EnsureComp<ImpaledComponent>(victim);
        impaled.Bolt = bolt;
        Dirty(victim, impaled);
    }

    public void Release(EntityUid victim)
    {
        RemComp<ImpaledComponent>(victim);
    }

    private void OnMoveInput(Entity<ImpaledComponent> ent, ref MoveInputEvent args)
    {
        if (!args.HasDirectionalMovement || _timing.CurTime < ent.Comp.NextEscape)
            return;

        if (TryPullOut(ent, ent))
            ent.Comp.NextEscape = _timing.CurTime + ent.Comp.EscapeDelay;
    }

    private void OnParentChanged(Entity<ImpaledComponent> ent, ref EntParentChangedMessage args)
    {
        // Teleported, put into a locker and so on.
        if (ent.Comp.Bolt is { } bolt && args.Transform.ParentUid != bolt)
            _bolt.FreeVictim(bolt);
    }

    private void OnTerminating(Entity<ImpaledComponent> ent, ref EntityTerminatingEvent args)
    {
        if (ent.Comp.Bolt is { } bolt)
            _bolt.FreeVictim(bolt);
    }

    protected override bool TryPullOut(Entity<ImpaledComponent> ent, EntityUid user)
    {
        if (ent.Comp.Bolt is not { } bolt || !_bolt.IsPinned(bolt))
            return false;

        var ev = new ActivateInWorldEvent(user, bolt, true);
        RaiseLocalEvent(bolt, ev);
        return ev.Handled;
    }
}
