namespace Content.Server._Maid.MiniGames;

/// <summary>
/// Marks a hackable entity with a running (not yet locked out) attempt, so the server update loop only checks
/// expiry on those instead of every hackable airlock and crate.
/// </summary>
[RegisterComponent]
public sealed partial class ActiveMiniGameComponent : Component
{
}
