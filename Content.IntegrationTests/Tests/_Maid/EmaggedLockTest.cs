#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Emag.Components;
using Content.Shared.Lock;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class EmaggedLockTest : InteractionTest
{
    [Test]
    public async Task AccessBreakerDestroysLock()
    {
        await SpawnTarget("LockerSecurity");
        AssertComp<LockComponent>();

        await InteractUsing("AccessBreaker");
        AssertComp<LockComponent>(false);
    }

    [Test]
    public async Task EmagOpensCommsConsole()
    {
        await SpawnTarget("ComputerComms");

        await InteractUsing("Emag");
        AssertComp<EmaggedComponent>();
    }
}
