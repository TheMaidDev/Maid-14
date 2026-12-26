using Content.Shared.Atmos;

namespace Content.Shared._Maid.Weapons.Flamethrower;

/// <summary>
/// Leaves a trail of gas on the tiles it flies over and the rest of it where it hits something.
/// Sets the last tile on fire if it is lit.
/// </summary>
[RegisterComponent]
public sealed partial class GasProjectileComponent : Component
{
    /// <summary>
    /// How many moles are left on every tile.
    /// </summary>
    [DataField(required: true)]
    public float GasPerTile;

    [ViewVariables]
    public GasMixture? Gas;

    [ViewVariables]
    public GasProjectileTile? Tile;

    /// <summary>
    /// The tile before the current one, used when the projectile is already inside a wall.
    /// </summary>
    [ViewVariables]
    public GasProjectileTile? PreviousTile;
}

public readonly record struct GasProjectileTile(EntityUid? Grid, EntityUid? Map, Vector2i Indices);
