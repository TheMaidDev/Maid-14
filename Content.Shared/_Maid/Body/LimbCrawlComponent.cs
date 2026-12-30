using Robust.Shared.GameStates;

namespace Content.Shared._Maid.Body;

/// <summary>
/// Given to someone whose legs can't hold them anymore: they can only crawl until the legs are back.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(LimbCrawlSystem))]
public sealed partial class LimbCrawlComponent : Component
{
    /// <summary>
    /// What is left of the usual crawling speed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SpeedModifier = 1f;
}
