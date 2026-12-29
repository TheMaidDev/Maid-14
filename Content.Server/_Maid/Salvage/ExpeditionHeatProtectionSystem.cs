using Content.Server.Atmos.Components;
using Content.Server.Polymorph.Components;
using Content.Server.Salvage.Expeditions;
using Content.Server.Temperature.Components;
using Content.Shared.Mobs.Components;

namespace Content.Server._Maid.Salvage;

/// <summary>
/// Protects creatures that appear on an expedition planet from its air, if that air is hotter than they can stand.
/// Planet temperatures are balanced around players, the local fauna would die before anyone meets it.
/// </summary>
public sealed class ExpeditionHeatProtectionSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TemperatureComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<TemperatureComponent> ent, ref MapInitEvent args)
    {
        var xform = Transform(ent);

        // The planet is a grid itself, so this skips everything that appears on a landed shuttle.
        if (xform.MapUid is not { } map || xform.GridUid != map)
            return;

        if (!HasComp<SalvageExpeditionComponent>(map) || !HasComp<MobStateComponent>(ent))
            return;

        if (!TryComp<MapAtmosphereComponent>(map, out var atmosphere)
            || atmosphere.Mixture.Temperature < ent.Comp.HeatDamageThreshold)
        {
            return;
        }

        EnsureComp<ExpeditionHeatProtectionComponent>(ent).MaxAirTemperature = ent.Comp.CurrentTemperature;
    }

    /// <summary>
    /// How hot the surrounding air is for the given entity. Differs from the real temperature only for protected
    /// creatures, and only while they are on an expedition. To them it feels like the air they are used to,
    /// so they also cool down in it after a fire, the same way they would on a station.
    /// </summary>
    public float GetAirTemperature(EntityUid uid, float airTemperature, EntityUid? map)
    {
        if (!TryComp<ExpeditionHeatProtectionComponent>(uid, out var protection) || !HasComp<SalvageExpeditionComponent>(map))
            return airTemperature;

        // A player turned into a creature on the planet is not local fauna.
        if (HasComp<PolymorphedEntityComponent>(uid))
            return airTemperature;

        return Math.Min(airTemperature, protection.MaxAirTemperature);
    }
}
