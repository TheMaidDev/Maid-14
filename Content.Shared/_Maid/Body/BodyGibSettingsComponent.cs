using Content.Shared.Gibbing.Events;

namespace Content.Shared._Maid.Body;

/// <summary>
///     Forces how this body falls apart whenever it is gibbed, whatever gibbed it
///     (its own death threshold, an arriving shuttle, an admin smite...).
///     Skeletons use it to always drop their parts intact instead of destroying them,
///     so the skull with the player's mind survives.
/// </summary>
[RegisterComponent]
public sealed partial class BodyGibSettingsComponent : Component
{
    /// <summary>
    ///     What happens to each body part.
    /// </summary>
    [DataField]
    public GibType GibType = GibType.Drop;

    /// <summary>
    ///     What happens to the contents of each body part (organs, actions...).
    /// </summary>
    [DataField]
    public GibContentsOption GibContents = GibContentsOption.Skip;
}
