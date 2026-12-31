using System.Linq;
using Content.Goobstation.Common.Traits;
using Content.Server.Body.Systems;
using Content.Shared._Maid.Body;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Cybernetics;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
[TestOf(typeof(LimbCrawlSystem))]
public sealed class LimbCrawlTest
{
    /// <summary>
    /// Takes the given number of parts away from a human and checks how fast they can crawl after that.
    /// </summary>
    [Test]
    [TestCase(2, 0, 0, 0, LimbCrawlSystem.TwoLimbsLostModifier)]
    [TestCase(0, 2, 0, 0, LimbCrawlSystem.TwoLimbsLostModifier)]
    [TestCase(1, 1, 0, 0, LimbCrawlSystem.TwoLimbsLostModifier)]
    [TestCase(2, 0, 1, 0, LimbCrawlSystem.ThreeLimbsLostModifier)]
    [TestCase(2, 0, 0, 1, LimbCrawlSystem.ThreeLimbsLostModifier)]
    [TestCase(0, 2, 0, 2, 0f)]
    [TestCase(2, 0, 2, 0, 0f)]
    public async Task CrawlsWithoutLimbs(int legs, int feet, int arms, int hands, float modifier)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);

            Detach(entMan, human, BodyPartType.Leg, legs);
            Detach(entMan, human, BodyPartType.Foot, feet);
            Detach(entMan, human, BodyPartType.Arm, arms);
            Detach(entMan, human, BodyPartType.Hand, hands);

            Assert.That(entMan.TryGetComponent(human, out LimbCrawlComponent crawl));
            var speed = entMan.GetComponent<MovementSpeedModifierComponent>(human);

            Assert.Multiple(() =>
            {
                Assert.That(crawl.SpeedModifier, Is.EqualTo(modifier));
                Assert.That(entMan.HasComponent<KnockedDownComponent>(human));
                Assert.That(server.System<StandingStateSystem>().IsDown(human));
                Assert.That(speed.BaseSprintSpeed, Is.EqualTo(MovementSpeedModifierComponent.DefaultBaseSprintSpeed));
            });
            AssertCrawlingSpeed(entMan, human, modifier);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Losing a leg knocks down, but the other one is enough to stand up and limp.
    /// </summary>
    [Test]
    public async Task StandsOnOneLeg()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            Detach(entMan, human, BodyPartType.Leg, 1);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            Assert.That(entMan.HasComponent<KnockedDownComponent>(human));
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.OneLimbLostModifier);

            entMan.RemoveComponent<KnockedDownComponent>(human);
            Assert.That(server.System<StandingStateSystem>().IsDown(human), Is.False);
            AssertLimping(entMan, human);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Nobody limps or crawls from the start.
    /// </summary>
    [Test]
    public async Task SpawnsWithWorkingLegs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var species in server.ProtoMan.EnumeratePrototypes<SpeciesPrototype>())
                {
                    var mob = entMan.SpawnEntity(species.Prototype, map.GridCoords);

                    if (entMan.HasComponent<CrawlerComponent>(mob)
                        && entMan.TryGetComponent(mob, out BodyComponent body)
                        && body.RequiredLegs > 0)
                    {
                        var expected = body.LegEntities
                            .Sum(x => entMan.TryGetComponent(x, out MovementBodyPartComponent leg) ? leg.SprintSpeed : 0f) / body.RequiredLegs;

                        var speed = entMan.GetComponent<MovementSpeedModifierComponent>(mob);
                        Assert.That(entMan.HasComponent<LimbCrawlComponent>(mob), Is.False, species.ID);
                        Assert.That(speed.BaseSprintSpeed, Is.EqualTo(expected).Within(0.01f), species.ID);

                        // All their arms and legs are in place, so nothing but lying itself slows them down
                        server.System<MovementSpeedModifierSystem>().RefreshMovementSpeedModifiers(mob);
                        var standing = speed.CurrentSprintSpeed;
                        entMan.EnsureComponent<KnockedDownComponent>(mob);
                        Assert.That(speed.CurrentSprintSpeed,
                            Is.EqualTo(standing * entMan.GetComponent<CrawlerComponent>(mob).SpeedModifier).Within(0.01f),
                            species.ID);
                    }

                    entMan.DeleteEntity(mob);
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Those who can stand crawl slower without arms too, as slow as those who have lost as many legs.
    /// </summary>
    [Test]
    [TestCase(0, 1, LimbCrawlSystem.OneLimbLostModifier)]
    [TestCase(0, 2, LimbCrawlSystem.TwoLimbsLostModifier)]
    [TestCase(1, 1, LimbCrawlSystem.TwoLimbsLostModifier)]
    [TestCase(1, 2, LimbCrawlSystem.ThreeLimbsLostModifier)]
    public async Task CrawlsSlowerWithoutArms(int legs, int arms, float modifier)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            Detach(entMan, human, BodyPartType.Leg, legs);
            entMan.EnsureComponent<KnockedDownComponent>(human);
            Detach(entMan, human, BodyPartType.Arm, arms);

            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            AssertCrawlingSpeed(entMan, human, modifier);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// One foot is enough to stand, and the legs hold again once the lost foot is back.
    /// </summary>
    [Test]
    public async Task StandsOnOneFoot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var body = server.System<BodySystem>();
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            Detach(entMan, human, BodyPartType.Foot, 1);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            Assert.That(server.System<StandingStateSystem>().IsDown(human), Is.False);

            // They limp at once, and crawl slower than the healthy ones when they lie down
            AssertLimping(entMan, human);
            entMan.AddComponent<KnockedDownComponent>(human);
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.OneLimbLostModifier);
            entMan.RemoveComponent<KnockedDownComponent>(human);
            Assert.That(server.System<StandingStateSystem>().IsDown(human), Is.False);

            var foot = body.GetBodyChildrenOfType(human, BodyPartType.Foot).Single();
            var leg = body.GetBodyChildrenOfType(human, BodyPartType.Leg, symmetry: foot.Component.Symmetry).Single();
            var slot = leg.Component.Children.Single(x => x.Value.Type == BodyPartType.Foot).Key;

            Detach(entMan, human, BodyPartType.Foot, 1);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human));

            Assert.That(body.AttachPart(leg.Id, slot, foot.Id));
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Completely broken legs are as good as lost ones, until they are healed.
    /// </summary>
    [Test]
    public async Task CrawlsWithBrokenLegs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var trauma = server.System<TraumaSystem>();
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var bones = server.System<BodySystem>()
                .GetBodyChildrenOfType(human, BodyPartType.Leg)
                .Select(x => entMan.GetComponent<WoundableComponent>(x.Id).Bone.ContainedEntities[0])
                .ToArray();
            Assert.That(bones, Has.Length.EqualTo(2));

            trauma.SetBoneIntegrity(bones[0], 0);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            AssertLimping(entMan, human);

            trauma.SetBoneIntegrity(bones[1], 0);
            Assert.That(entMan.TryGetComponent(human, out LimbCrawlComponent crawl));
            Assert.That(crawl.SpeedModifier, Is.EqualTo(LimbCrawlSystem.TwoLimbsLostModifier));

            trauma.SetBoneIntegrity(bones[0], 60);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The worse the bones, the slower they walk and crawl. Arms matter only for crawling.
    /// </summary>
    [Test]
    [TestCase(BodyPartType.Leg, 30, 30, 0.8f, 0.9f)]
    [TestCase(BodyPartType.Leg, 15, 15, 0.5f, 0.7f)]
    [TestCase(BodyPartType.Leg, 30, 15, 0.65f, 0.8f)]
    [TestCase(BodyPartType.Leg, 0, 30, 0.4f, 0.67f)]
    [TestCase(BodyPartType.Leg, 0, 15, 0.25f, 0.57f)]
    [TestCase(BodyPartType.Leg, 30, null, 0.9f, 0.95f)]
    [TestCase(BodyPartType.Leg, 15, null, 0.75f, 0.85f)]
    [TestCase(BodyPartType.Leg, 0, null, 0.5f, 0.72f)]
    [TestCase(BodyPartType.Foot, 30, null, 0.9f, 0.95f)]
    [TestCase(BodyPartType.Foot, 15, null, 0.75f, 0.85f)]
    [TestCase(BodyPartType.Foot, 0, null, 0.5f, 0.72f)]
    [TestCase(BodyPartType.Arm, 15, null, 1f, 0.85f)]
    [TestCase(BodyPartType.Hand, 15, null, 1f, 0.85f)]
    [TestCase(BodyPartType.Arm, 0, null, 1f, 0.72f)]
    public async Task DamagedBonesSlowDown(BodyPartType type, int first, int? second, float walking, float crawling)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            SetBone(server, human, type, 0, first);
            if (second != null)
                SetBone(server, human, type, 1, second.Value);

            Assert.That(server.System<StandingStateSystem>().IsDown(human), Is.False);
            Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(human).BaseSprintSpeed,
                Is.EqualTo(MovementSpeedModifierComponent.DefaultBaseSprintSpeed * walking).Within(0.01f));

            entMan.AddComponent<KnockedDownComponent>(human);
            AssertCrawlingSpeed(entMan, human, crawling);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The last limb always crawls at the same speed, no matter how bad it is, until it stops working too.
    /// </summary>
    [Test]
    public async Task CrawlsOnLastLimb()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            Detach(entMan, human, BodyPartType.Arm, 2);
            Detach(entMan, human, BodyPartType.Leg, 1);
            entMan.EnsureComponent<KnockedDownComponent>(human);
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.ThreeLimbsLostModifier);

            SetBone(server, human, BodyPartType.Leg, 0, 15);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.ThreeLimbsLostModifier);

            SetBone(server, human, BodyPartType.Leg, 0, 0);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human));
            AssertCrawlingSpeed(entMan, human, 0f);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Prosthetics switched off by an EMP are as good as lost ones, until they work again.
    /// </summary>
    [Test]
    public async Task CrawlsWithDisabledProsthetics()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var legs = server.System<BodySystem>()
                .GetBodyChildrenOfType(human, BodyPartType.Leg)
                .Select(x => x.Id)
                .ToArray();
            Assert.That(legs, Has.Length.EqualTo(2));

            SetDisabled(entMan, legs[0], true);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            AssertLimping(entMan, human);

            SetDisabled(entMan, legs[1], true);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human));
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.TwoLimbsLostModifier);

            SetDisabled(entMan, legs[0], false);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Those with paralyzed legs crawl on their arms too.
    /// </summary>
    [Test]
    public async Task CrawlsWithParalyzedLegs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);

            entMan.AddComponent<LegsParalyzedComponent>(human);
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.TwoLimbsLostModifier);

            Detach(entMan, human, BodyPartType.Hand, 1);
            AssertCrawlingSpeed(entMan, human, LimbCrawlSystem.ThreeLimbsLostModifier);

            entMan.RemoveComponent<LegsParalyzedComponent>(human);
            Assert.That(entMan.HasComponent<LimbCrawlComponent>(human), Is.False);
            Assert.That(server.System<StandingStateSystem>().IsDown(human), Is.False);

            entMan.DeleteEntity(human);
        });

        await pair.CleanReturnAsync();
    }

    /// <param name="modifier">What should be left of the crawling speed of a healthy human.</param>
    private static void AssertCrawlingSpeed(IEntityManager entMan, EntityUid human, float modifier)
    {
        var healthy = MovementSpeedModifierComponent.DefaultBaseSprintSpeed
                      * entMan.GetComponent<CrawlerComponent>(human).SpeedModifier;
        var speed = entMan.GetComponent<MovementSpeedModifierComponent>(human).CurrentSprintSpeed;

        Assert.That(speed, Is.EqualTo(healthy * modifier).Within(0.01f));
    }

    /// <summary>
    /// A foot that doesn't work makes them limp just like a lost one.
    /// </summary>
    [Test]
    public async Task LimpsWithBrokenFoot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var lost = entMan.SpawnEntity("MobHuman", map.GridCoords);
            Detach(entMan, lost, BodyPartType.Foot, 1);

            var broken = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var foot = server.System<BodySystem>().GetBodyChildrenOfType(broken, BodyPartType.Foot).First().Id;
            var bone = entMan.GetComponent<WoundableComponent>(foot).Bone.ContainedEntities[0];
            server.System<TraumaSystem>().SetBoneIntegrity(bone, 0);

            Assert.That(entMan.HasComponent<LimbCrawlComponent>(broken), Is.False);
            Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(broken).BaseSprintSpeed,
                Is.EqualTo(entMan.GetComponent<MovementSpeedModifierComponent>(lost).BaseSprintSpeed).Within(0.01f));

            entMan.DeleteEntity(lost);
            entMan.DeleteEntity(broken);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Everyone who has one working leg left walks at the same speed.
    /// </summary>
    private static void AssertLimping(IEntityManager entMan, EntityUid human)
    {
        Assert.That(entMan.GetComponent<MovementSpeedModifierComponent>(human).BaseSprintSpeed,
            Is.EqualTo(MovementSpeedModifierComponent.DefaultBaseSprintSpeed / 2f).Within(0.01f));
    }

    private static void SetBone(RobustIntegrationTest.ServerIntegrationInstance server,
        EntityUid human,
        BodyPartType type,
        int index,
        int integrity)
    {
        var part = server.System<BodySystem>().GetBodyChildrenOfType(human, type).ElementAt(index).Id;
        var bone = server.EntMan.GetComponent<WoundableComponent>(part).Bone.ContainedEntities[0];

        server.System<TraumaSystem>().SetBoneIntegrity(bone, integrity);
    }

    private static void SetDisabled(IEntityManager entMan, EntityUid part, bool disabled)
    {
        entMan.EnsureComponent<CyberneticsComponent>(part).Disabled = disabled;

        var ev = new BodyPartEnableChangedEvent(!disabled);
        entMan.EventBus.RaiseLocalEvent(part, ref ev);
    }

    private static void Detach(IEntityManager entMan, EntityUid human, BodyPartType type, int count)
    {
        var parts = entMan.System<BodySystem>().GetBodyChildrenOfType(human, type).Take(count).ToArray();
        Assert.That(parts, Has.Length.EqualTo(count));

        foreach (var (part, _) in parts)
        {
            entMan.System<SharedTransformSystem>().DetachEntity(part, entMan.GetComponent<TransformComponent>(part));
        }
    }
}
