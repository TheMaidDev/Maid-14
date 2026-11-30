using Content.Shared._Maid.Hacking;
using NUnit.Framework;

namespace Content.Tests.Shared._Maid.Hacking;

[TestFixture]
public sealed class HackRetryTest
{
    [TestCase(0, 0, false)]
    [TestCase(0, 100, false)]
    [TestCase(3, 0, false)]
    [TestCase(3, 2, false)]
    [TestCase(3, 3, true)]
    [TestCase(3, 4, true)]
    [TestCase(1, 1, true)]
    public void RetryLock(int retryCount, int failures, bool locked)
    {
        Assert.That(HackableComponent.IsRetryLocked(retryCount, failures), Is.EqualTo(locked));
        var comp = new HackableComponent { RetryCount = retryCount, Failures = failures };
        Assert.That(comp.HackLocked, Is.EqualTo(locked));
    }
}
