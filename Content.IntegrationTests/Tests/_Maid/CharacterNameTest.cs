using Content.Shared.CCVar;
using Content.Shared.Preferences;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class CharacterNameTest
{
    [Test]
    public async Task NameKeepsRussianLetters()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            Assert.That(server.ResolveDependency<IConfigurationManager>().GetCVar(CCVars.RestrictedNames), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(Validate("Пётр Ёлкин"), Is.EqualTo("Пётр Ёлкин"));
                // The first letters of the first and the last word are capitalized.
                Assert.That(Validate("ёжик ёлкин"), Is.EqualTo("Ёжик Ёлкин"));
                Assert.That(Validate("Анна-Мария О'Нил 2"), Is.EqualTo("Анна-Мария О'Нил 2"));
                // Everything else is still removed.
                Assert.That(Validate("Пётр [Ёлкин]є@"), Is.EqualTo("Пётр Ёлкин"));
            });
        });

        await pair.CleanReturnAsync();
        return;

        string Validate(string name)
        {
            var profile = new HumanoidCharacterProfile().WithName(name);
            return ((HumanoidCharacterProfile) profile.Validated(pair.Player!, server.InstanceDependencyCollection)).Name;
        }
    }
}
