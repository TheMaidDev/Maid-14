using System.Collections.Generic;
using Content.Server.Preferences.Managers;
using Content.Shared.CCVar;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Station;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class CharacterEditorTest
{
    [Test]
    public async Task SavedProfileKeepsDescriptionAndSeparateRoleNames()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });
        await pair.RunTicksSync(5);
        var server = pair.Server;
        var player = pair.Player!;
        var preferences = server.ResolveDependency<IServerPreferencesManager>();
        var names = new Dictionary<string, string>
        {
            ["JobClown"] = "Бим",
            ["JobMime"] = "Тишина",
            ["JobBorg"] = "ДРИМ",
        };
        await server.WaitAssertion(() =>
        {
            Assert.That(server.CfgMan.GetCVar(CCVars.FlavorText), Is.True);
            var limit = server.CfgMan.GetCVar(CCVars.MaxFlavorTextLength);
            var description = new string('я', limit - 1);
            var original = (HumanoidCharacterProfile) preferences.GetPreferences(player.UserId).SelectedCharacter;
            var edited = original.WithFlavorText($"[bold]{description}[/bold]");
            foreach (var (role, name) in names)
                edited = edited.WithLoadout(new RoleLoadout(role) { EntityName = name });

            edited.EnsureValid(player, IoCManager.Instance!);
            preferences.SetProfile(player.UserId, 0, edited).Wait();
            var saved = (HumanoidCharacterProfile) preferences.GetPreferences(player.UserId).SelectedCharacter;
            Assert.That(saved.FlavorText, Is.EqualTo(description));
            Assert.That(saved.Name, Is.EqualTo(original.Name));
            var spawning = server.System<SharedStationSpawningSystem>();
            foreach (var (role, name) in names)
            {
                var loadout = saved.Loadouts[role];
                Assert.That(loadout.EntityName, Is.EqualTo(name));
                var mob = server.EntMan.Spawn(null, MapCoordinates.Nullspace);
                spawning.EquipRoleName(mob, loadout, server.ProtoMan.Index(loadout.Role));
                Assert.That(server.EntMan.GetComponent<MetaDataComponent>(mob).EntityName, Is.EqualTo(name));
                server.EntMan.DeleteEntity(mob);
            }

            var longDescription = saved.WithFlavorText(new string('а', limit + 5));
            longDescription.EnsureValid(player, IoCManager.Instance!);
            Assert.That(longDescription.FlavorText, Has.Length.EqualTo(limit));
        });
        await pair.CleanReturnAsync();
    }
}
