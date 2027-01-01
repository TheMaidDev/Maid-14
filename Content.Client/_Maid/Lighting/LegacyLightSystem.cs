using Robust.Client.Graphics;

namespace Content.Client._Maid.Lighting;

/// <summary>
///     Keeps <see cref="LegacyLightOverlay"/> running.
/// </summary>
public sealed class LegacyLightSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlay = default!;

    private LegacyLightOverlay _lights = default!;

    public override void Initialize()
    {
        base.Initialize();

        _lights = new LegacyLightOverlay(EntityManager);
        _overlay.AddOverlay(_lights);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _lights.Restore();
        _overlay.RemoveOverlay(_lights);
    }
}
