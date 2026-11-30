using Content.Shared._Maid.Hacking;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;

namespace Content.Server._Maid.Hacking;

/// <summary>
/// I.C.E. Breaker: a hacker key that, used on a hackable entity, applies the successful-hack effect directly
/// (<see cref="HackableSystem.ForceHack"/>), bypassing the minigame and the retry lock.
/// </summary>
public sealed class IceBreakerSystem : EntitySystem
{
    [Dependency] private readonly HackableSystem _hackable = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    private EntityQuery<HackableComponent> _hackableQuery;

    public override void Initialize()
    {
        base.Initialize();

        _hackableQuery = GetEntityQuery<HackableComponent>();

        SubscribeLocalEvent<IceBreakerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<IceBreakerComponent, IceBreakerDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<IceBreakerComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<IceBreakerComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Charges is { } charges)
            args.PushMarkup(Loc.GetString("ice-breaker-examine-charges", ("charges", charges)));
    }

    private void OnAfterInteract(Entity<IceBreakerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target
            || !_hackableQuery.TryComp(target, out var hackable))
            return;

        args.Handled = true;
        var user = args.User;

        if (ent.Comp.Charges <= 0)
        {
            _popup.PopupEntity(Loc.GetString("ice-breaker-no-charges"), ent, user);
            return;
        }

        if (!_hackable.CanHack((target, hackable)))
        {
            _popup.PopupEntity(Loc.GetString("ice-breaker-nothing"), target, user);
            return;
        }

        if (ent.Comp.Delay <= 0f)
        {
            Breach(ent, (target, hackable), user);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.Delay, new IceBreakerDoAfterEvent(),
            ent, target: target, used: ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnDoAfter(Entity<IceBreakerComponent> ent, ref IceBreakerDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target
            || !_hackableQuery.TryComp(target, out var hackable))
            return;

        args.Handled = true;
        if (ent.Comp.Charges <= 0 || !_interaction.InRangeUnobstructed(args.User, target))
            return;

        Breach(ent, (target, hackable), args.User);
    }

    private void Breach(Entity<IceBreakerComponent> ent, Entity<HackableComponent> target, EntityUid user)
    {
        // ForceHack re-checks the lock state (it may have changed during the do-after) and pops "access gained".
        if (!_hackable.ForceHack(target, user))
            return;

        if (ent.Comp.Charges is { } charges)
            ent.Comp.Charges = charges - 1;
    }
}
