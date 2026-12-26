namespace Content.Shared._Maid.Body;

/// <summary>
///     A body part with this component does not draw the body's markings (hair, facial hair...) on itself
///     once it is detached. Used for the skeleton skull: it is drawn as a single skull icon,
///     so the hair floated around it.
/// </summary>
[RegisterComponent]
public sealed partial class HideMarkingsWhenDetachedComponent : Component;
