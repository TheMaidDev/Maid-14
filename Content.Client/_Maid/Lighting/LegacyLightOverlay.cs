using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._Maid.Lighting;

/// <summary>
///     Corrects lights with <see cref="LegacyLightCurve"/> while the engine draws the lighting.
///     Draws nothing itself: the values are swapped right before the lights are drawn and put back right after,
///     so animations, networking and game code never see them.
/// </summary>
/// <remarks>
///     Lights with their own falloff or curve factor are left alone.
/// </remarks>
public sealed class LegacyLightOverlay : Overlay
{
    private readonly IEntityManager _entMan;
    private readonly List<SavedLight> _saved = new();

    // The engine draws the lights between these two.
    public override OverlaySpace Space => OverlaySpace.BeforeLighting | OverlaySpace.WorldSpaceBelowWorld;

    public LegacyLightOverlay(IEntityManager entMan)
    {
        _entMan = entMan;
        // Put the values back before any other overlay can read them.
        ZIndex = int.MinValue;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        Restore();

        if (args.Space == OverlaySpace.BeforeLighting)
            Apply(args);
    }

    private void Apply(in OverlayDrawArgs args)
    {
        var query = _entMan.EntityQueryEnumerator<PointLightComponent, TransformComponent>();
        while (query.MoveNext(out _, out var light, out var xform))
        {
            if (!light.Enabled || light.ContainerOccluded || xform.MapID != args.MapId)
                continue;

            if (!MathHelper.CloseTo(light.Falloff, LegacyLightCurve.DefaultFalloff) || light.CurveFactor != 0f)
                continue;

            if (!LegacyLightCurve.TryGet(light.Radius, out var radiusScale, out var energyScale, out var falloff))
                continue;

            _saved.Add(new SavedLight(light, light.Radius, light.Energy, light.Falloff));
            SetValues(light, light.Radius * radiusScale, light.Energy * energyScale, falloff);
        }
    }

    public void Restore()
    {
        foreach (var saved in _saved)
        {
            SetValues(saved.Light, saved.Radius, saved.Energy, saved.Falloff);
        }

        _saved.Clear();
    }

    // Going through the light system would dirty the component and rebuild the light tree twice per frame.
#pragma warning disable RA0002
    private static void SetValues(PointLightComponent light, float radius, float energy, float falloff)
    {
        light.Radius = radius;
        light.Energy = energy;
        light.Falloff = falloff;
    }
#pragma warning restore RA0002

    private readonly record struct SavedLight(PointLightComponent Light, float Radius, float Energy, float Falloff);
}
