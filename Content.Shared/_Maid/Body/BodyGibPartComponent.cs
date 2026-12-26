namespace Content.Shared._Maid.Body;

/// <summary>
///     Decides what happens to this body part when its body falls apart (gibs).
///     Used for skeletons, which leave only the skull (and their items) behind.
/// </summary>
[RegisterComponent]
public sealed partial class BodyGibPartComponent : Component
{
    /// <summary>
    ///     False: the part is not dropped, it stays inside the body and disappears with it.
    ///     True: the part is dropped and fully mended, so a part that was beaten to death with the body
    ///     (the skull holding the player's mind) is not destroyed right after it falls off.
    /// </summary>
    [DataField]
    public bool Keep;
}
