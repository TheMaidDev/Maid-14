namespace Content.Shared._Maid.Keyhole;

/// <summary>
/// Locks and unlocks doors with a <see cref="KeyholeComponent"/>. Every new key is unique,
/// a copy is made by pressing another key into a <see cref="KeyformComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class KeyComponent : Component
{
    /// <summary>
    /// Pattern of the key. Random if not set.
    /// </summary>
    [DataField]
    public int? FormId;
}
