using Content.Server.Cloning;
using Content.Server.Speech.Components;
using Content.Server.Speech.EntitySystems;
using Content.Shared.Cloning;
using Content.Shared.StatusEffectNew;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class CloningStutterTest
{
    private static readonly ProtoId<CloningSettingsPrototype> CloningPod = "CloningPod";
    private static readonly EntProtoId TimedStutter = "MaidTimedStutter";

    [TestCase(false)]
    [TestCase(true)]
    public async Task CloneKeepsOnlyPermanentStutter(bool hasPermanentAccent)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var original = entities.SpawnAttachedTo("MobHuman", map.GridCoords);
            var effects = server.System<StatusEffectsSystem>();
            if (hasPermanentAccent)
                entities.AddComponent<StutteringAccentComponent>(original).CutRandomProb = 0.37f;

            server.System<StutteringSystem>().DoStutter(original, TimeSpan.FromSeconds(10), refresh: true);
            Assert.That(effects.HasStatusEffect(original, TimedStutter), Is.True);
            Assert.That(entities.HasComponent<StutteringAccentComponent>(original), Is.True);

            var cloning = server.System<CloningSystem>();
            Assert.That(cloning.TryCloning(original, map.MapCoords, CloningPod, out var clone), Is.True);
            Assert.That(effects.HasStatusEffect(clone!.Value, TimedStutter), Is.False);
            Assert.That(entities.HasComponent<StutteringAccentComponent>(clone.Value), Is.EqualTo(hasPermanentAccent));
            if (hasPermanentAccent)
                Assert.That(entities.GetComponent<StutteringAccentComponent>(clone.Value).CutRandomProb, Is.EqualTo(0.37f));

            Assert.That(entities.HasComponent<StutteringAccentComponent>(original), Is.True);
        });

        await pair.CleanReturnAsync();
    }
}
