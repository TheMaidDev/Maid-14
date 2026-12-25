using System.Linq;
using Content.Server.Hands.Systems;
using Content.Shared._Maid.CVars;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Item;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.RoundEndWeapons;

public sealed class RoundEndWeaponsSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    [Dependency] private readonly HandsSystem _hands = default!;
    [Dependency] private readonly AudioSystem _audio = default!;

    public static readonly ProtoId<WeightedRandomEntityPrototype> RangedWeapons = "EndOfRoundWeaponsRanged";
    public static readonly ProtoId<WeightedRandomEntityPrototype> MeleeWeapons = "EndOfRoundWeaponsMelee";

    public static readonly SoundSpecifier EndOfRoundSound =
        new SoundPathSpecifier("/Audio/_Maid/Misc/RoundEnd/rezniya.ogg");

    private bool _enabled;
    public override void Initialize()
    {
        base.Initialize();

        // Objectives are already counted at this point, so nobody fails a theft by dropping the loot
        SubscribeLocalEvent<RoundEndMessageEvent>(OnRoundEnd);
        Subs.CVar(_cfg, MaidCVars.RoundEndWeapons, x => _enabled = x, true);
    }

    private void OnRoundEnd(RoundEndMessageEvent ev)
    {
        if (!_enabled)
            return;

        // One list for everyone: either a shootout or a melee
        var proto = _proto.Index(_random.Prob(0.5f) ? RangedWeapons : MeleeWeapons);
        if (proto.Weights.Count == 0)
            return;

        var query =
            EntityQueryEnumerator<HumanoidAppearanceComponent, ActorComponent, HandsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out _, out var hands, out _))
        {
            RemCompDeferred<PacifiedComponent>(uid);
            GiveWeapon((uid, hands), proto.Pick(_random).Id);
        }

        _audio.PlayGlobal(EndOfRoundSound, Filter.Broadcast(), false);
    }

    /// <summary>
    /// Spawns a weapon and puts it into the active hand, dropping whatever is in the way.
    /// </summary>
    public EntityUid GiveWeapon(Entity<HandsComponent> ent, EntProtoId id)
    {
        var weapon = Spawn(id, Transform(ent).Coordinates);
        Entity<HandsComponent?> user = (ent, ent.Comp);

        _hands.TryDrop(user);

        // The minigun can't be picked up while the other hand is busy
        if (HasComp<MultiHandedItemComponent>(weapon))
        {
            foreach (var held in _hands.EnumerateHeld(user).ToList())
            {
                _hands.TryDrop(user, held);
            }
        }

        _hands.PickupOrDrop(ent, weapon, handsComp: ent.Comp);
        return weapon;
    }
}
