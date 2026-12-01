using Content.Shared.Explosion;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Booby-trapped hackable (reacts to <see cref="Content.Shared._Maid.MiniGames.MiniGameLostEvent"/>): every failed attempt (Minesweeper mine hit or timeout) destroys the entity. Items inside
/// are deleted (mobs are ejected, not deleted), a small explosion goes off at its position and the entity is destroyed.
/// A mine hit detonates after <see cref="Content.Shared._Maid.MiniGames.MiniGameBuiState.LossDisplayTime"/>, when the loss animation has played;
/// a timeout detonates at once. Server-only behaviour; registered in Shared so prototypes load on the client.
/// </summary>
[RegisterComponent]
public sealed partial class HackFailureExplosionComponent : Component
{
    [DataField]
    public ProtoId<ExplosionPrototype> ExplosionType = "Default";

    /// <summary>Small by default: hurts people standing next to it, does not breach the floor.</summary>
    [DataField]
    public float TotalIntensity = 8f;

    [DataField]
    public float IntensitySlope = 2f;

    [DataField]
    public float MaxIntensity = 2f;

    /// <summary>Runtime (server only): when the pending detonation fires. While set, the entity cannot be hacked.</summary>
    public TimeSpan? ExplodeAt;
}
