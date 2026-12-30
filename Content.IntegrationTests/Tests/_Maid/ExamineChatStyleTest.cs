using System.Collections.Generic;
using System.IO;
using System.Linq;
using Content.Client.UserInterface.Systems.Chat;
using Content.Server.Access.Systems;
using Content.Shared._Maid.CVars;
using Content.Shared._Maid.UserInterface;
using Content.Shared._Shitmed.PartStatus.Events;
using Content.Shared.Chat;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Verbs;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.GameObjects.Components.Localization;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ExamineChatStyleTest
{
    private const string CardName = "Chat Tester";
    private const string CardJob = "Test Job";

    /// <summary>
    ///     A full set of clothes in the order it is written to chat.
    /// </summary>
    private static readonly (string Slot, string Item)[] Clothes =
    {
        ("head", "ClothingHeadHatWelding"),
        ("eyes", "ClothingEyesGlassesSunglasses"),
        ("mask", "ClothingMaskGas"),
        ("neck", "ClothingNeckScarfStripedRed"),
        ("ears", "ClothingHeadsetGrey"),
        ("jumpsuit", "ClothingUniformJumpsuitColorGrey"),
        ("outerClothing", "ClothingOuterArmorBasic"),
        ("back", "ClothingBackpack"),
        ("gloves", "ClothingHandsGlovesColorYellow"),
        ("belt", "ClothingBeltUtility"),
        ("shoes", "ClothingShoesColorBlack"),
        ("suitstorage", "OxygenTank"),
    };

    /// <summary>
    ///     What the player gets in chat for each style: nothing at all in the disabled one, only characters and the answer
    ///     to a click on the body figure in the partial one, and everything in the others.
    /// </summary>
    [Test]
    public async Task ExamineWritesToChatByStyle()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();

        // The settings file of a player who has chosen a style before the partial one became the default
        await client.WaitAssertion(() =>
        {
            using var settings = new MemoryStream("[maid]\ndetailed_examine_style = 2"u8.ToArray());
            Assert.That(client.CfgMan.LoadFromTomlStream(settings), Is.EquivalentTo(new[] { "maid.detailed_examine_style" }));
        });
        Assert.That(client.CfgMan.GetCVar(MaidCVars.DetailedExamineStyle), Is.EqualTo((int) DetailedExamineType.Partial),
            "Everyone must start with the partial style, whatever was chosen before");

        EntityUid player = default, other = default, crowbar = default;
        await server.WaitAssertion(() =>
        {
            var entMan = server.EntMan;
            player = entMan.SpawnEntity("MobHuman", map.GridCoords);
            other = entMan.SpawnEntity("MobHuman", map.GridCoords);
            crowbar = entMan.SpawnEntity("Crowbar", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(pair.Player, player);
            server.System<GrammarSystem>().SetGender((other, entMan.EnsureComponent<GrammarComponent>(other)), Gender.Female);

            var inventory = server.System<InventorySystem>();
            var cards = server.System<IdCardSystem>();
            foreach (var mob in new[] { player, other })
            {
                var uniform = entMan.SpawnEntity("ClothingUniformJumpsuitColorGrey", map.GridCoords);
                var pda = entMan.SpawnEntity("PassengerPDA", map.GridCoords);
                Assert.That(inventory.TryEquip(mob, uniform, "jumpsuit"));
                Assert.That(inventory.TryEquip(mob, pda, "id"));

                var card = entMan.GetComponent<PdaComponent>(pda).ContainedId;
                Assert.That(card, Is.Not.Null);
                Assert.That(cards.TryChangeFullName(card.Value, CardName));
                Assert.That(cards.TryChangeJobTitle(card.Value, CardJob));
            }
        });
        await pair.RunTicksSync(15);

        var received = new List<string>();
        void OnMessage(ChatMessage message)
        {
            if (message.Channel == ChatChannel.Emotes)
                received.Add(message.WrappedMessage);
        }

        var chat = client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
        await client.WaitPost(() => chat.MessageAdded += OnMessage);

        async Task<List<string>> Send(EntityEventArgs message)
        {
            await client.WaitPost(() =>
            {
                received.Clear();
                client.EntMan.EntityNetManager.SendSystemNetworkMessage(message);
            });
            await pair.RunTicksSync(10);
            return received.ToList();
        }

        Task<List<string>> Examine(EntityUid target)
            => Send(new ExamineSystemMessages.RequestExamineInfoMessage(server.EntMan.GetNetEntity(target), 1, true));

        // The health button in the window at the cursor
        async Task<List<string>> PressHealth()
        {
            await client.WaitPost(received.Clear);
            await server.WaitAssertion(() =>
            {
                var text = server.ResolveDependency<ILocalizationManager>().GetString("health-examinable-verb-text");
                var button = server.System<SharedVerbSystem>().GetLocalVerbs(player, player, typeof(ExamineVerb)).Single(verb => verb.Text == text);
                button.Act!.Invoke();
            });
            await pair.RunTicksSync(10);
            return received.ToList();
        }

        foreach (var style in new[] { DetailedExamineType.Partial, DetailedExamineType.Legacy, DetailedExamineType.Fancy })
        {
            await client.WaitPost(() => client.CfgMan.SetCVar(MaidCVars.DetailedExamineStyle, (int) style));
            await pair.RunTicksSync(10);

            var onlyCharacters = style == DetailedExamineType.Partial;
            foreach (var target in new[] { player, other })
            {
                var lines = await Examine(target);
                Assert.That(lines, Has.Count.EqualTo(1), $"{style}: a character must be written to chat once");
                TestContext.Out.WriteLine($"{style}, {(target == player ? "self" : "other")}:\n{lines[0]}\n");
                Assert.Multiple(() =>
                {
                    Assert.That(lines[0].Contains("fancyborder"), Is.EqualTo(style == DetailedExamineType.Fancy), $"{style}: frame");
                    Assert.That(lines[0].Contains("enttex"), Is.EqualTo(!onlyCharacters), $"{style}: icons");
                    Assert.That(lines[0].Contains(CardName) && lines[0].Contains(CardJob), $"{style}: the name and the job from the card");
                });
            }

            Assert.That(await Examine(crowbar), Has.Count.EqualTo(onlyCharacters ? 0 : 1), $"{style}: an object");
            Assert.That(await PressHealth(), Has.Count.EqualTo(onlyCharacters ? 0 : 1), $"{style}: the health button");
            Assert.That(await Send(new GetPartStatusEvent(server.EntMan.GetNetEntity(player))), Has.Count.EqualTo(1),
                $"{style}: a click on the body figure");
        }

        await client.WaitPost(() => client.CfgMan.SetCVar(MaidCVars.DetailedExamineStyle, (int) DetailedExamineType.None));
        await pair.RunTicksSync(10);
        foreach (var target in new[] { player, other, crowbar })
        {
            Assert.That(await Examine(target), Is.Empty, "The disabled style must write nothing to chat");
        }
        Assert.That(await Send(new GetPartStatusEvent(server.EntMan.GetNetEntity(player))), Is.Empty,
            "The disabled style must write nothing to chat after a click on the body figure");

        // The partial style in detail: the order of the lines and a hidden face with and without a card
        await client.WaitPost(() => client.CfgMan.SetCVar(MaidCVars.DetailedExamineStyle, (int) DetailedExamineType.Partial));
        var names = new List<string>();
        await server.WaitAssertion(() =>
        {
            var inventory = server.System<InventorySystem>();
            Assert.That(inventory.TryUnequip(other, "id", force: true));
            Assert.That(inventory.TryUnequip(other, "jumpsuit", force: true));
            foreach (var (slot, id) in Clothes)
            {
                var item = server.EntMan.SpawnEntity(id, map.GridCoords);
                Assert.That(inventory.TryEquip(other, item, slot, force: true), $"{id} into {slot}");
                names.Add(server.EntMan.GetComponent<MetaDataComponent>(item).EntityName);
            }

            var pda = server.EntMan.SpawnEntity("PassengerPDA", map.GridCoords);
            Assert.That(inventory.TryEquip(other, pda, "id", force: true));
            Assert.That(server.System<IdCardSystem>().TryChangeFullName(server.EntMan.GetComponent<PdaComponent>(pda).ContainedId!.Value, CardName));
        });
        await pair.RunTicksSync(10);

        var masked = await Examine(other);
        Assert.That(masked, Has.Count.EqualTo(1));
        TestContext.Out.WriteLine($"All clothes, hidden face with a card:\n{masked[0]}\n");
        var text = masked[0].Split('\n');
        Assert.That(text, Has.Length.EqualTo(Clothes.Length + 2), "The name, the card and a line for every piece of clothes");
        Assert.Multiple(() =>
        {
            Assert.That(text[0], Does.Contain(CardName));
            Assert.That(text[1], Does.Contain(CardName));
            for (var i = 0; i < names.Count; i++)
            {
                Assert.That(text[i + 2], Does.Contain(names[i]));
            }
        });

        await server.WaitPost(() => server.System<InventorySystem>().TryUnequip(other, "id", force: true));
        await pair.RunTicksSync(10);

        var unknown = await Examine(other);
        Assert.That(unknown, Has.Count.EqualTo(1));
        TestContext.Out.WriteLine($"All clothes, hidden face without a card:\n{unknown[0]}\n");
        await server.WaitAssertion(() =>
        {
            var loc = server.ResolveDependency<ILocalizationManager>();
            Assert.That(unknown[0].Split('\n')[0], Does.Contain(loc.GetString("maid-examine-name-unknown")),
                "Someone with a hidden face and without a card must be unknown");

            // The window at the cursor has the same lines as the chat, only without the name, and a line for every held item
            var hands = server.System<SharedHandsSystem>();
            var held = new[] { "Crowbar", "Wrench" }.Select(id => server.EntMan.SpawnEntity(id, map.GridCoords)).ToList();
            Assert.That(held.All(item => hands.TryPickupAnyHand(other, item, checkActionBlocker: false)));

            var examine = server.System<ExamineSystemShared>();
            var window = examine.GetExamineText(other, player).ToString();
            TestContext.Out.WriteLine($"The window of the other:\n{window}\n");
            var own = examine.GetExamineText(player, player).ToString();
            TestContext.Out.WriteLine($"The window of oneself:\n{own}\n");
            Assert.That(own, Does.Contain(loc.GetString("maid-examine-hands-empty", ("user", player))),
                "Empty hands must be written too");
            var windowLines = window.Split('\n');
            foreach (var item in held)
            {
                var name = server.EntMan.GetComponent<MetaDataComponent>(item).EntityName;
                Assert.That(windowLines.Count(line => line.Contains(name)), Is.EqualTo(1), $"{name} must have its own line");
            }

            foreach (var line in unknown[0].Split('\n').Skip(1))
            {
                Assert.That(window, Does.Contain(FormattedMessage.RemoveMarkupPermissive(line)));
            }
        });

        await client.WaitPost(() => chat.MessageAdded -= OnMessage);
        await pair.CleanReturnAsync();
    }
}
