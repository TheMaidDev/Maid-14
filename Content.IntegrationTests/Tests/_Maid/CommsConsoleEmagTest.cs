// SPDX-FileCopyrightText: 2026 Muzy <190430566+Muzy886@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Access.Components;
using Content.Shared.Emag.Systems;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class CommsConsoleEmagTest : InteractionTest
{
    /// <summary>
    /// The emag used to turn on the Honk alert level from the communications console. Now nothing there reacts to it,
    /// so the emag does not work on the console at all.
    /// </summary>
    [Test]
    public async Task EmagDoesNothingToCommsConsole()
    {
        await SpawnTarget("ComputerComms");

        await Server.WaitAssertion(() =>
        {
            var ev = new GotEmaggedEvent(SPlayer, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(STarget!.Value, ref ev);
            Assert.That(ev.Handled, Is.False, "The emag still does something to the communications console");
        });
    }

    /// <summary>
    /// The access breaker still opens the console, as before.
    /// </summary>
    [Test]
    public async Task AccessBreakerStillOpensCommsConsole()
    {
        await SpawnTarget("ComputerComms");
        Assert.That(Comp<AccessReaderComponent>().AccessLists, Is.Not.Empty);

        // The breaker wipes the access requirements, anyone can use the console after it.
        await InteractUsing("AccessBreaker");
        Assert.That(Comp<AccessReaderComponent>().AccessLists, Is.Empty);
    }
}
