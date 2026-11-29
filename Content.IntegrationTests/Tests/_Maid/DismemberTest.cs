#nullable enable
using System.Linq;
using System.Numerics;
using Content.Goobstation.Maths.FixedPoint;
using Content.IntegrationTests.Tests.Movement;
using Content.Server._Maid.Dismember;
using Content.Shared._Maid.Dismember;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Tests for Dismember: a full channel bites, heals the caster, stuns and pulls the victim in;
///     moving away breaks it early.
/// </summary>
public sealed class DismemberTest : MovementTest
{
    private async Task<(EntityUid Caster, EntityUid Victim)> Cast(float victimOffset)
    {
        var caster = ToServer(Player);
        var victim = await SpawnEntity("MobHuman", SEntMan.GetCoordinates(PlayerCoords).Offset(new Vector2(victimOffset, 0f)));
        await RunTicks(5);

        await Server.WaitPost(() =>
        {
            var ability = SEntMan.EnsureComponent<DismemberAbilityComponent>(caster);
            var action = ability.ActionEntity;
            Assert.That(action, Is.Not.Null, "Dismember action was not granted");

            var ev = new DismemberActionEvent
            {
                Performer = caster,
                Target = victim,
                Action = (action!.Value, SEntMan.GetComponent<ActionComponent>(action.Value)),
            };
            SEntMan.EventBus.RaiseLocalEvent(caster, (object) ev);
            Assert.That(ev.Handled, "Dismember did not start");
        });
        return (caster, victim);
    }

    [Test]
    public async Task FullChannelTest()
    {
        var damageable = SEntMan.System<DamageableSystem>();
        var caster = ToServer(Player);

        await Server.WaitPost(() =>
            damageable.TryChangeDamage(caster, new DamageSpecifier(ProtoMan.Index<Content.Shared.Damage.Prototypes.DamageTypePrototype>("Blunt"), 40), true));

        var before = string.Join(",", SEntMan.GetComponent<DamageableComponent>(caster).Damage.DamageDict.Where(p => p.Value > 0).Select(p => $"{p.Key}={p.Value}"));
        var (_, victim) = await Cast(1.8f);
        var startDistance = Vector2.Distance(Transform.GetWorldPosition(caster), Transform.GetWorldPosition(victim));

        await RunSeconds(1f);
        Assert.That(SEntMan.HasComponent<DismemberChannelingComponent>(caster), "Channel ended too early");
        Assert.That(SEntMan.HasComponent<StunnedComponent>(victim), "Victim is not stunned");

        await RunSeconds(2.5f);
        Assert.That(SEntMan.HasComponent<DismemberChannelingComponent>(caster), Is.False, "Channel did not end");

        var victimDamage = SEntMan.GetComponent<DamageableComponent>(victim).TotalDamage;
        var casterDamage = SEntMan.GetComponent<DamageableComponent>(caster).TotalDamage;
        var endDistance = Vector2.Distance(Transform.GetWorldPosition(caster), Transform.GetWorldPosition(victim));

        Assert.Multiple(() =>
        {
            Assert.That(victimDamage, Is.GreaterThanOrEqualTo(FixedPoint2.New(60)), "Six bites should land");
            Assert.That(casterDamage, Is.LessThan(FixedPoint2.New(40)), $"Caster was not healed: before [{before}] after [{string.Join(",", SEntMan.GetComponent<DamageableComponent>(caster).Damage.DamageDict.Where(p => p.Value > 0).Select(p => $"{p.Key}={p.Value}"))}] victim [{string.Join(",", SEntMan.GetComponent<DamageableComponent>(victim).Damage.DamageDict.Where(p => p.Value > 0).Select(p => $"{p.Key}={p.Value}"))}]");
            Assert.That(endDistance, Is.LessThan(startDistance - 0.5f), "Victim was not pulled in");
            Assert.That(endDistance, Is.GreaterThan(0.85f), "Victim was pulled into the caster");
        });
    }

    [Test]
    public async Task MoveBreaksChannelTest()
    {
        var (caster, victim) = await Cast(1.2f);
        await RunSeconds(0.6f);
        Assert.That(SEntMan.HasComponent<DismemberChannelingComponent>(caster));

        await Server.WaitPost(() => Transform.SetWorldPosition(caster, Transform.GetWorldPosition(caster) - new Vector2(1f, 0f)));
        await RunSeconds(0.5f);
        Assert.That(SEntMan.HasComponent<DismemberChannelingComponent>(caster), Is.False, "Moving did not break the channel");

        var slash = SEntMan.GetComponent<DamageableComponent>(victim).Damage.DamageDict["Slash"];
        await RunSeconds(1.5f);
        Assert.That(SEntMan.GetComponent<DamageableComponent>(victim).Damage.DamageDict["Slash"], Is.EqualTo(slash), "Bites continued after the break");
    }
}
