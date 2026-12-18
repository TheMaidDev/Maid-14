// SPDX-FileCopyrightText: 2022 wrexbe <81056464+wrexbe@users.noreply.github.com>
// SPDX-FileCopyrightText: 2022 wrexbe <wrexbe@protonmail.com>
// SPDX-FileCopyrightText: 2023 Leon Friedrich <60421075+ElectroJr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 TemporalOroboros <TemporalOroboros@gmail.com>
// SPDX-FileCopyrightText: 2023 Visne <39844191+Visne@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Kara <lunarautomaton6@gmail.com>
// SPDX-FileCopyrightText: 2024 Nemanja <98561806+EmoGarbage404@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Aiden <28298836+Aidenkrz@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Antag.Components; // MAID low population coverage
using Content.Server.GameTicking;
using Content.Shared.GameTicking; // MAID low population coverage
using Content.Shared.GameTicking.Components; // MAID
using Content.Shared.Random; // MAID secret weights
using Robust.Shared.Timing; // MAID
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.GameRules;

[TestFixture]
public sealed class SecretStartsTest
{
    /// <summary>
    ///     Tests that when secret is started, all of the game rules it successfully adds are also started.
    /// </summary>
    [Test]
    public async Task TestSecretStarts()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });

        var server = pair.Server;
        await server.WaitIdleAsync();
        var entMan = server.ResolveDependency<IEntityManager>();
        var gameTicker = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<GameTicker>();

        await server.WaitAssertion(() =>
        {
            // this mimics roundflow:
            // rules added, then round starts
            gameTicker.AddGameRule("Secret");
            gameTicker.StartGamePresetRules();
        });

        // Wait three ticks for any random update loops that might happen
        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            Assert.That(gameTicker.GetAddedGameRules().Count(), Is.GreaterThan(1), $"No additional rules started by secret rule.");

            // End all rules
            gameTicker.ClearGameRules();
        });

        await pair.CleanReturnAsync();
    }

    // MAID BEGIN low population coverage
    private static readonly Robust.Shared.Prototypes.ProtoId<WeightedRandomPrototype> SecretWeights = "Secret";

    [Test]
    public async Task ThreeReadyPlayersGetADelayedTraitorWithoutVolunteers()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });

        var server = pair.Server;
        var ticker = server.System<GameTicker>();

        var players = await server.AddDummySessions(3);
        var entities = server.EntMan;
        var timing = server.ResolveDependency<IGameTiming>();
        await pair.RunTicksSync(5);
        await pair.SetAntagPreference("Traitor", false);
        foreach (var player in players)
            await pair.SetAntagPreference("Traitor", false, player.UserId);

        await server.WaitAssertion(() =>
        {
            var weights = server.ProtoMan.Index(SecretWeights);
            Assert.That(weights.Weights["Cult"], Is.EqualTo(0.15f));
            ticker.SetGamePreset("Secret");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in players.AsSpan(0, 2))
                ticker.ToggleReady(player, true);
            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(3));
            ticker.StartRound();
        });

        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var rule = ticker.GetAddedGameRules().Single(uid =>
                entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "Traitor");
            var delay = entities.GetComponent<DelayedStartRuleComponent>(rule);
            Assert.That(delay.RuleStartTime - timing.CurTime,
                Is.InRange(TimeSpan.FromMinutes(4) - TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(7)));

            var selection = entities.GetComponent<AntagSelectionComponent>(rule);
            Assert.That(selection.AssignedMinds, Is.Empty);
            ticker.MakeJoinGame(players[^1], EntityUid.Invalid, "Passenger", silent: true);
            Assert.That(ticker.StartGameRule(rule), Is.True);
            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(1));
            Assert.That(selection.AssignedSessions, Does.Not.Contain(players[^1]));
        });

        await pair.CleanReturnAsync();
    }
    // MAID END low population coverage
}
