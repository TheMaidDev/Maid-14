using System.Numerics;

namespace Content.Shared._Maid.Weapons;

/// <summary>
/// Raised on a gun right before it throws ammunition that is not a projectile, so that it can prepare the ammunition
/// and change the direction. The length of the direction is the distance of the throw.
/// </summary>
[ByRefEvent]
public record struct GunThrowAmmoEvent(EntityUid Ammo, EntityUid? User, Vector2 Direction);
