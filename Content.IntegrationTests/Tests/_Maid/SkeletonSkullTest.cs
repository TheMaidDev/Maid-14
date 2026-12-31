// SPDX-FileCopyrightText: 2026 Muzy <190430566+Muzy886@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

#nullable enable
using System.Linq;
using Content.Server.Body.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared.Body.Part;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class SkeletonSkullTest
{
    /// <summary>
    /// A skeleton beaten to death can have a broken bone in its skull. Such a wound cannot be healed in the usual way,
    /// and a skull left mangled is destroyed on its next hit: the skull with the player's mind must come out healed anyway.
    /// </summary>
    [Test]
    public async Task KeptSkullIsHealedDespiteBrokenBone()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;

        EntityUid head = default;

        await server.WaitAssertion(() =>
        {
            var body = entMan.Spawn("MobSkeletonPerson", map.MapCoords);
            var bodySystem = server.System<BodySystem>();
            var wounds = server.System<WoundSystem>();
            var traumas = server.System<TraumaSystem>();

            head = bodySystem.GetBodyChildrenOfType(body, BodyPartType.Head).First().Id;
            var woundable = entMan.GetComponent<WoundableComponent>(head);

            Assert.That(wounds.TryInduceWound(head, "Blunt", 30, out var wound, woundable));
            var inflicter = entMan.GetComponent<TraumaInflicterComponent>(wound!.Value.Owner);
            var target = woundable.Bone.ContainedEntities.FirstOrDefault();
            if (!target.IsValid())
                target = head;

            traumas.AddTrauma(target, (head, woundable), (wound.Value.Owner, inflicter), TraumaType.BoneDamage, 10);
            Assert.That(traumas.GetAllWoundTraumas(wound.Value.Owner).Any(t => t.Comp.TraumaType == TraumaType.BoneDamage));

            bodySystem.GibBody(body);
        });

        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(head), "The skull did not survive the death of the skeleton");
            var woundable = entMan.GetComponent<WoundableComponent>(head);
            Assert.That(server.System<WoundSystem>().GetWoundableWounds(head, woundable), Is.Empty, "The kept skull still has wounds");
        });

        await pair.CleanReturnAsync();
    }
}
