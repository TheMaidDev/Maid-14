using Content.Shared.DoAfter;
using Robust.Shared.Map;

namespace Content.Server._Maid.Dismember;

/// <summary>
/// Runtime state of a running Dismember channel, lives on the caster for the channel's duration.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class DismemberChannelingComponent : Component
{
    [ViewVariables]
    public EntityUid Target;

    [ViewVariables]
    public DoAfterId DoAfter;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextTick;

    [ViewVariables, AutoPausedField]
    public TimeSpan EndTime;

    [ViewVariables]
    public float TotalDealt;

    /// <summary>
    /// Where the caster stood on cast; walking away from it breaks the channel.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates CasterPosition;
}
