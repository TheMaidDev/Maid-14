using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Maid.MagneticGloves;

/// <summary>
/// Gloves that can be switched on for a while to keep held items in the wearer's hands.
/// Ported from WD (July 2024).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MagneticGlovesComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled;

    /// <summary>
    /// Advanced gloves also protect against being disarmed and against theft from the hands.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Advanced;

    [DataField]
    public TimeSpan ActiveTime = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ActiveUntil;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyAt;

    [DataField]
    public EntProtoId Action = "ActionToggleMagneticGloves";

    [DataField]
    public EntityUid? ActionEntity;
}

/// <summary>
/// Added to the wearer while their magnetic gloves are switched on.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MagneticGripComponent : Component
{
    /// <inheritdoc cref="MagneticGlovesComponent.Advanced"/>
    [DataField, AutoNetworkedField]
    public bool PreventTheft;
}

public sealed partial class ToggleMagneticGlovesEvent : InstantActionEvent;
