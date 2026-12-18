using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Stealth.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultBarrierRuneComponent : Component
{
}

[RegisterComponent]
public sealed partial class CultBarrierComponent : Component
{
    public bool Active = true;
}

public sealed class CultBarrierSystem : EntitySystem
{
    private static readonly EntProtoId Barrier = "CultBarrier";

    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultBarrierRuneComponent, ActivateInWorldEvent>(OnInvoke);
        SubscribeLocalEvent<CultBarrierComponent, ActivateInWorldEvent>(OnToggle);
        SubscribeLocalEvent<CultBarrierComponent, InteractUsingEvent>(OnDismantle);
    }

    private void OnInvoke(Entity<CultBarrierRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || TerminatingOrDeleted(rune.Owner) || !HasComp<BloodCultistComponent>(args.User))
            return;

        args.Handled = true;
        SpawnAttachedTo(Barrier, Transform(rune.Owner).Coordinates);
        Del(rune.Owner);
        _chat.TrySendInGameICMessage(args.User, "Khari'd! Eske'te tannin!", InGameICChatType.Speak, hideChat: false);
    }

    private void OnToggle(Entity<CultBarrierComponent> barrier, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<BloodCultistComponent>(args.User))
            return;

        args.Handled = true;
        var enable = !barrier.Comp.Active;
        if (enable)
        {
            RemComp<StealthOnMoveComponent>(barrier.Owner);
            RemComp<StealthComponent>(barrier.Owner);
        }
        else
        {
            EnsureComp<StealthComponent>(barrier.Owner);
            EnsureComp<StealthOnMoveComponent>(barrier.Owner);
        }

        _physics.SetCanCollide(barrier.Owner, enable);
        barrier.Comp.Active = enable;
    }

    private void OnDismantle(Entity<CultBarrierComponent> barrier, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<BloodCultistComponent>(args.User) || !HasComp<CultRuneDaggerComponent>(args.Used))
            return;

        args.Handled = true;
        Del(barrier.Owner);
    }
}
