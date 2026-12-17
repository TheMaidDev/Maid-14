using System.Linq;
using Content.Server.Body.Systems;
using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultOfferingRuneComponent : Component
{
}

public sealed class CultOfferingRuneSystem : EntitySystem
{
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> Burn = "Burn";
    private const float VictimRange = 0.3f;

    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultOfferingRuneComponent, ActivateInWorldEvent>(OnInvoke);
    }

    private void OnInvoke(Entity<CultOfferingRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<BloodCultistComponent>(args.User) || !_cult.TryGetCult(args.User, out var cult))
            return;

        args.Handled = true;
        var center = _transform.GetMapCoordinates(rune.Owner);
        var victim = _lookup.GetEntitiesInRange(rune.Owner, VictimRange, LookupFlags.Dynamic | LookupFlags.Sundries)
            .Where(target => HasComp<HumanoidAppearanceComponent>(target) &&
                !HasComp<BloodCultistComponent>(target) &&
                !EntityManager.IsQueuedForDeletion(target) &&
                _transform.GetMapCoordinates(target).InRange(center, VictimRange))
            .OrderBy(target => (_transform.GetMapCoordinates(target).Position - center.Position).LengthSquared())
            .FirstOrDefault();

        if (!Exists(victim))
            return;

        var participants = _cult.GetRitualParticipants(rune, cult);
        if (!participants.Contains(args.User))
            return;

        if (_mind.GetMind(victim) is { } mind && mind == cult.Comp.TargetMind)
        {
            var required = _mobState.IsDead(victim) ? 1 : 3;
            if (!HasEnoughCultists(rune, args.User, participants.Count, required) ||
                _body.GibBody(victim).Count == 0)
                return;

            cult.Comp.TargetOffered = true;
            cult.Comp.RevivalCharges++;
        }
        else
        {
            if (_mobState.IsDead(victim) || HasComp<MindShieldComponent>(victim) ||
                !TryComp<ActorComponent>(victim, out var actor) ||
                !HasEnoughCultists(rune, args.User, participants.Count, 2) ||
                !_cult.TryConvert(cult, actor.PlayerSession))
                return;

            _damage.TryChangeDamage(victim, new DamageSpecifier(_prototypes.Index(Brute), -40));
            _damage.TryChangeDamage(victim, new DamageSpecifier(_prototypes.Index(Burn), -40));
        }

        foreach (var member in participants)
            _chat.TrySendInGameICMessage(member, "Mah'weyh pleggh at e'ntrath!", InGameICChatType.Speak, hideChat: false);
    }

    private bool HasEnoughCultists(EntityUid rune, EntityUid user, int present, int required)
    {
        if (present >= required)
            return true;

        _popup.PopupEntity(Loc.GetString("maid-blood-cult-offering-more-cultists", ("count", required)), rune, user);
        return false;
    }
}
