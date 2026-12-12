namespace Content.Shared._Maid.Pulling;

/// <summary>
/// Raised on the pullable entity when a puller actually tries to start pulling it
/// (from <c>PullingSystem.TryStartPull</c>), before <c>CanPull</c> is checked.
/// Unlike <c>BeingPulledAttemptEvent</c>, this is never raised by pure checks such as
/// verb collection, so handlers may have side effects (start do-afters, popups).
/// Set <see cref="Handled"/> to abort the pull because the request was consumed.
/// </summary>
/// <remarks>
/// All of this just to fix goob shit, don't move that to new build
/// </remarks>
[ByRefEvent]
public record struct PullStartRequestEvent(EntityUid Puller, EntityUid Pullable)
{
    public bool Handled;
}
