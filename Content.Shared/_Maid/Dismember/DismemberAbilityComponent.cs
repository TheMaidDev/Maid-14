using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Actions;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Dismember;

/// <summary>
/// Grants the Dismember action, a port of Pudge's ultimate from Dota 2 (patch 7.42, values of the maxed ultimate).
/// The caster channels on an adjacent living creature: the victim is stunned, pulled up close,
/// chewed every <see cref="TickInterval"/> and the caster heals for the damage dealt.
/// Moving, being stunned or losing the victim breaks the channel.
/// </summary>
[RegisterComponent]
public sealed partial class DismemberAbilityComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionDismember";

    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// Channel length. Dota: 2.75 s on heroes.
    /// </summary>
    [DataField]
    public TimeSpan ChannelDuration = TimeSpan.FromSeconds(2.75);

    /// <summary>
    /// Dota: damage ticks every 0.5 s. The first bite lands right on cast.
    /// </summary>
    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// Damage of one bite. Six bites per channel; the default totals 66 brute,
    /// about a third of a human's way to death, like a maxed Dismember on a mid-game hero.
    /// </summary>
    [DataField]
    public DamageSpecifier DamagePerTick = new()
    {
        DamageDict = new()
        {
            { "Slash", 6 },
            { "Piercing", 5 },
        },
    };

    /// <summary>
    /// Fraction of the dealt damage the caster heals (Dota: 100%), taken from the Brute group.
    /// </summary>
    [DataField]
    public float HealFraction = 1f;

    /// <summary>
    /// Pull speed in tiles per second (Dota: 75 units/s, 100 units taken as one tile).
    /// </summary>
    [DataField]
    public float PullSpeed = 0.75f;

    /// <summary>
    /// The pull stops at this distance from the caster (Dota: 125 units).
    /// </summary>
    [DataField]
    public float PullMinDistance = 0.9f;

    /// <summary>
    /// The channel breaks when the victim ends up farther than this (teleports, shoves).
    /// </summary>
    [DataField]
    public float BreakDistance = 3f;

    /// <summary>
    /// The channel breaks once the caster moves this far from where it started (like a move order in Dota).
    /// </summary>
    [DataField]
    public float MoveBreakThreshold = 0.3f;

    [DataField]
    public SoundSpecifier CastSound = new SoundPathSpecifier("/Audio/Effects/gib1.ogg");

    [DataField]
    public SoundSpecifier BiteSound = new SoundCollectionSpecifier("MaidDismemberBite");

    [DataField]
    public SoundSpecifier EndSound = new SoundCollectionSpecifier("eating");

    [DataField]
    public EntProtoId BiteEffect = "WeaponArcBite";

    /// <summary>
    /// Localization ids of the lines the caster shouts on cast; one is picked at random.
    /// </summary>
    [DataField]
    public List<LocId> Shouts = new()
    {
        "dismember-shout-1",
        "dismember-shout-2",
        "dismember-shout-3",
        "dismember-shout-4",
    };
}

public sealed partial class DismemberActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class DismemberDoAfterEvent : SimpleDoAfterEvent;
