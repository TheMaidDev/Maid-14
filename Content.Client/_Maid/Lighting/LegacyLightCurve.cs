namespace Content.Client._Maid.Lighting;

/// <summary>
///     Finds the settings that make a light fade with distance the way it did before the engine changed its curve.
/// </summary>
/// <remarks>
///     The old brightness was (1 - min(1, sqrt(d² + 1) / radius)) / sqrt(d² + 2).
///     The table was fitted to it: for a light of energy 1 the result stays within 3% of full brightness.
/// </remarks>
public static class LegacyLightCurve
{
    /// <summary>
    ///     The falloff every light has unless its prototype says otherwise.
    /// </summary>
    public const float DefaultFalloff = 6.8f;

    private static readonly Entry[] Table =
    [
        new(1.05f, 1.013f, 0.786f, -0.749f),
        new(1.1f, 1.02f, 0.573f, -0.724f),
        new(1.2f, 1.035f, 0.513f, -0.602f),
        new(1.3f, 1.046f, 0.498f, -0.511f),
        new(1.5f, 1.06f, 0.644f, -0.052f),
        new(1.75f, 1.075f, 0.827f, 0.691f),
        new(2f, 1.066f, 0.63f, 0.219f),
        new(2.25f, 1.080f, 0.849f, 1.203f),
        new(2.5f, 1.1f, 1.386f, 3.887f),
        new(3f, 1.105f, 1.451f, 5.048f),
        new(3.5f, 1.1f, 1.585f, 6.545f),
        new(4f, 1.1f, 1.525f, 7.072f),
        new(5f, 1.1f, 1.832f, 11.207f),
        new(6f, 1.1f, 2.148f, 16.204f),
        new(7f, 1.1f, 2.273f, 19.957f),
        new(8f, 1.063f, 2.209f, 20.728f),
        new(9f, 1.048f, 2.228f, 22.91f),
        new(10f, 1.032f, 2.231f, 24.79f),
        new(12f, 1.055f, 2.912f, 41.762f),
        new(15f, 0.968f, 2.222f, 33.27f),
        // Only singular effects are bigger than the station lamps, so the correction fades out here.
        new(20f, 1f, 1f, DefaultFalloff),
    ];

    /// <returns>False if a light of this radius needs no correction.</returns>
    public static bool TryGet(float radius, out float radiusScale, out float energyScale, out float falloff)
    {
        radiusScale = 1f;
        energyScale = 1f;
        falloff = DefaultFalloff;

        // Lights hang one tile above the floor, so with a radius of 1 or less nothing is lit under either curve.
        if (radius <= 1f || radius >= Table[^1].Radius)
            return false;

        var next = 0;
        while (Table[next].Radius < radius)
            next++;

        var to = Table[next];
        var from = next == 0 ? to : Table[next - 1];
        var t = next == 0 ? 0f : (radius - from.Radius) / (to.Radius - from.Radius);

        radiusScale = MathHelper.Lerp(from.RadiusScale, to.RadiusScale, t);
        energyScale = MathHelper.Lerp(from.EnergyScale, to.EnergyScale, t);
        falloff = MathHelper.Lerp(from.Falloff, to.Falloff, t);
        return true;
    }

    private readonly record struct Entry(float Radius, float RadiusScale, float EnergyScale, float Falloff);
}
