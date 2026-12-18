using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Chat.Systems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Events;
using Robust.Shared.Random;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultBloodBoilRuneComponent : Component;

[RegisterComponent]
public sealed partial class CultBloodBoltComponent : Component;

public sealed class CultBloodBoilSystem : EntitySystem
{
    private static readonly SoundSpecifier Magic = new SoundPathSpecifier("/Audio/_Maid/Override/White/Cult/magic.ogg");

    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedBloodstreamSystem _blood = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly FlammableSystem _fire = default!;
    [Dependency] private readonly GunSystem _gun = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultBloodBoilRuneComponent, ActivateInWorldEvent>(OnInvoke);
        SubscribeLocalEvent<CultBloodBoltComponent, PreventCollideEvent>(OnCollide);
    }

    private void OnInvoke(Entity<CultBloodBoilRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !_cult.TryGetCult(args.User, out var cult))
            return;

        args.Handled = true;
        var members = _cult.GetRitualParticipants(rune, cult);
        if (!members.Contains(args.User) || members.Count < 3)
        {
            _popup.PopupEntity(Loc.GetString("maid-blood-cult-offering-more-cultists", ("count", 3)), rune, args.User);
            return;
        }

        var targets = _lookup.GetEntitiesInRange(rune.Owner, 50f, LookupFlags.Dynamic)
            .Where(uid => HasComp<HumanoidAppearanceComponent>(uid) && HasComp<FlammableComponent>(uid) &&
                !HasComp<BloodCultistComponent>(uid) && !EntityManager.IsQueuedForDeletion(uid)).ToList();
        if (targets.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-boil-no-targets"), rune, args.User);
            return;
        }

        var cost = 120 / members.Count;
        foreach (var member in members)
        {
            if (!TryComp<BloodstreamComponent>(member, out var blood))
                return;

            var capacity = blood.BloodMaxVolume;
            if (_blood.GetBloodLevelPercentage(member) * capacity.Float() < cost)
                return;
        }

        foreach (var member in members)
        {
            _blood.TryModifyBloodLevel(member, -cost);
            _chat.TrySendInGameICMessage(member, "Dedo ol'btoh!", InGameICChatType.Speak, hideChat: false);
        }

        var origin = _transform.GetMapCoordinates(rune.Owner).Position;
        for (var i = 0; i < 9; i++)
        {
            var target = _random.Pick(targets);
            _fire.AdjustFireStacks(target, _random.Next(1, 3), ignite: true);
            var direction = _transform.GetMapCoordinates(target).Position - origin + _random.NextVector2(0.5f);
            var bolt = SpawnAtPosition("CultBloodBolt", Transform(rune.Owner).Coordinates);
            _gun.ShootProjectile(bolt, direction == Vector2.Zero ? Vector2.UnitX : direction,
                Vector2.Zero, rune.Owner, args.User, 20f);
        }

        _audio.PlayPvs(Magic, rune.Owner);
    }

    private void OnCollide(Entity<CultBloodBoltComponent> bolt, ref PreventCollideEvent args)
    {
        if (HasComp<BloodCultistComponent>(args.OtherEntity) || HasComp<CultConstructComponent>(args.OtherEntity) ||
            HasComp<CultBloodAltarComponent>(args.OtherEntity))
            args.Cancelled = true;
    }
}
