using Content.Server.Chat.Systems;
using Content.Server.Speech.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Traits;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class LegacySpeechEffectsTest
{
    private static readonly EntProtoId TimedStutter = "MaidTimedStutter";
    private static readonly ProtoId<TraitPrototype> ArchaicAccent = "ArchaicAccent";

    [Test]
    public async Task ArchaicTraitChangesSpokenWords()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var speaker = server.EntMan.SpawnAttachedTo("MobHuman", map.GridCoords);
            var trait = server.ProtoMan.Index(ArchaicAccent);
            server.EntMan.AddComponents(speaker, trait.Components, false);

            var speech = new TransformSpeechEvent(speaker, "You.");
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, speech);
            Assert.That(speech.Message, Is.EqualTo("Thou."));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TemporaryStutterPreservesAnExistingAccent()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var speaker = EntityUid.Invalid;
        var effects = server.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>();
        StutteringAccentComponent? accent = null;
        await server.WaitAssertion(() =>
        {
            speaker = server.EntMan.SpawnAttachedTo("MobHuman", map.GridCoords);
            accent = server.EntMan.AddComponent<StutteringAccentComponent>(speaker);
            var system = server.System<Content.Server.Speech.EntitySystems.StutteringSystem>();
            system.DoStutter(speaker, TimeSpan.FromSeconds(2), true);
            Assert.That(effects.HasStatusEffect(speaker, TimedStutter), Is.True);
            system.DoRemoveStutterTime(speaker, 2);
        });
        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(effects.HasStatusEffect(speaker, TimedStutter), Is.False);
            Assert.That(server.EntMan.GetComponent<StutteringAccentComponent>(speaker), Is.SameAs(accent));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BloodLossStuttersInRussianAndClearsAfterRecovery()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var bloodstream = server.System<SharedBloodstreamSystem>();
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        var speaker = EntityUid.Invalid;
        var ticksPerUpdate = 0;

        await server.WaitAssertion(() =>
        {
            speaker = server.EntMan.SpawnAttachedTo("MobHuman", map.GridCoords);
            var blood = server.EntMan.GetComponent<BloodstreamComponent>(speaker);
            ticksPerUpdate = (int) Math.Ceiling(blood.AdjustedUpdateInterval.TotalSeconds * tickRate) + 2;
            Assert.That(server.EntMan.HasComponent<StutteringAccentComponent>(speaker), Is.False);
            Assert.That(bloodstream.TryModifyBloodLevel(speaker, -blood.BloodMaxVolume / 3), Is.True);
            Assert.That(bloodstream.GetBloodLevelPercentage(speaker), Is.LessThan(blood.BloodlossThreshold));
        });

        await pair.RunTicksSync(ticksPerUpdate);
        await server.WaitAssertion(() =>
        {
            var stutter = server.EntMan.GetComponent<StutteringAccentComponent>(speaker);
            stutter.MatchRandomProb = 1;
            stutter.CutRandomProb = 0;
            var speech = new TransformSpeechEvent(speaker, "мама");
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, speech);
            Assert.That(speech.Message, Does.StartWith("м-"));

            var blood = server.EntMan.GetComponent<BloodstreamComponent>(speaker);
            Assert.That(bloodstream.TryModifyBloodLevel(speaker, blood.BloodMaxVolume), Is.True);
        });

        await pair.RunTicksSync(ticksPerUpdate * 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.HasComponent<StutteringAccentComponent>(speaker), Is.False);
        });

        await pair.CleanReturnAsync();
    }
}
