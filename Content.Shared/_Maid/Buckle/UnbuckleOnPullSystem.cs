using Content.Shared._Maid.Pulling;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;

namespace Content.Shared._Maid.Buckle;

// This is required just to fix goob shit, so don't trunsfer that to new build
public sealed class UnbuckleOnPullSystem : EntitySystem
{
    [Dependency] private readonly SharedBuckleSystem _buckle = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BuckleComponent, PullStartRequestEvent>(OnPullStartRequest);
    }

    private void OnPullStartRequest(Entity<BuckleComponent> ent, ref PullStartRequestEvent args)
    {
        if (args.Handled
            || args.Puller == ent.Owner
            || !TryComp<StrapComponent>(ent.Comp.BuckledTo, out var strap)
            || strap.UnbuckleDoafterTime <= 0)
            return;

        // The pull itself is blocked by SharedBuckleSystem.OnBeingPulledAttempt either way.
        args.Handled = true;

        if (!_buckle.CanUnbuckle(ent!, args.Puller, false))
            return;

        var doAfter = new DoAfterArgs(EntityManager,
            args.Puller,
            TimeSpan.FromSeconds(strap.UnbuckleDoafterTime),
            new UnbuckleDoAfterEvent(),
            ent.Owner,
            target: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }
}
