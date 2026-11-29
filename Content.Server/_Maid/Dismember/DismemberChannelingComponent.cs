using Content.Shared.DoAfter;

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
}
