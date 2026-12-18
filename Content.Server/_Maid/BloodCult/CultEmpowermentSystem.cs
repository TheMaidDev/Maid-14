using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultEmpowermentRuneComponent : Component
{
    [DataField]
    public float Range = 0.3f;
}

[RegisterComponent]
public sealed partial class CultEmpowermentComponent : Component
{
    public TimeSpan ExpiresAt;
}

public sealed class CultEmpowermentSystem : EntitySystem
{
    private static readonly ProtoId<AlertPrototype> EmpoweredAlert = "CultBuffed";
    private static readonly TimeSpan RuneDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan FloorDuration = TimeSpan.FromSeconds(5);
    private const float FloorRadius = 1f;

    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultEmpowermentRuneComponent, ActivateInWorldEvent>(OnInvoke);
        SubscribeLocalEvent<CultEmpowermentComponent, ComponentShutdown>(OnEmpowermentRemoved);
    }

    public bool IsEmpowered(EntityUid user)
    {
        return HasComp<BloodCultistComponent>(user)
            && TryComp<CultEmpowermentComponent>(user, out var empowerment)
            && empowerment.ExpiresAt > _timing.CurTime;
    }

    private void OnInvoke(Entity<CultEmpowermentRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<BloodCultistComponent>(args.User))
            return;

        args.Handled = true;
        var center = _transform.GetMapCoordinates(rune.Owner);
        var targets = _lookup.GetEntitiesInRange(rune.Owner, rune.Comp.Range, LookupFlags.Dynamic | LookupFlags.Sundries);
        if (_transform.GetMapCoordinates(args.User).InRange(center, rune.Comp.Range))
            targets.Add(args.User);

        EntityUid? nearest = null;
        var nearestDistance = float.MaxValue;
        foreach (var target in targets)
        {
            if (!HasComp<BloodCultistComponent>(target) || !HasComp<HumanoidAppearanceComponent>(target))
                continue;

            var location = _transform.GetMapCoordinates(target);
            if (location.MapId != center.MapId)
                continue;

            var distance = (location.Position - center.Position).LengthSquared();
            if (distance >= nearestDistance)
                continue;

            nearest = target;
            nearestDistance = distance;
        }

        if (nearest is not { } recipient || _mobState.IsDead(recipient))
            return;

        if (IsEmpowered(recipient))
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-already-empowered"), rune.Owner, args.User);
            return;
        }

        RefreshEmpowerment(recipient, _timing.CurTime + RuneDuration);
        _chat.TrySendInGameICMessage(args.User, "Qu'laris ver'don, thal'sorin mik'thar!", InGameICChatType.Speak, hideChat: false);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var floorExpiry = now + FloorDuration;
        var cultists = EntityQueryEnumerator<BloodCultistComponent, TransformComponent>();
        while (cultists.MoveNext(out var uid, out _, out var transform))
        {
            if (_mobState.IsDead(uid))
                continue;

            if (TryComp<CultEmpowermentComponent>(uid, out var empowerment) && empowerment.ExpiresAt >= floorExpiry)
                continue;

            if (HasEngravedFloorNearby(uid, transform))
                RefreshEmpowerment(uid, floorExpiry);
        }

        var empowered = EntityQueryEnumerator<CultEmpowermentComponent>();
        while (empowered.MoveNext(out var uid, out var empowerment))
        {
            if (empowerment.ExpiresAt <= now || !HasComp<BloodCultistComponent>(uid))
                RemCompDeferred<CultEmpowermentComponent>(uid);
        }
    }

    private bool HasEngravedFloorNearby(EntityUid user, TransformComponent transform)
    {
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        var position = _transform.ToCoordinates(grid, _transform.GetMapCoordinates(user)).Position;
        var area = new Box2(position, position).Enlarged(FloorRadius);
        var floor = _tiles["CultFloor"].TileId;
        foreach (var tile in _maps.GetLocalTilesIntersecting(grid, gridComp, area))
        {
            if (tile.Tile.TypeId == floor)
                return true;
        }

        return false;
    }

    private void RefreshEmpowerment(EntityUid user, TimeSpan expiry)
    {
        var comp = EnsureComp<CultEmpowermentComponent>(user);
        if (comp.ExpiresAt == TimeSpan.Zero)
            _alerts.ShowAlert(user, EmpoweredAlert);

        if (comp.ExpiresAt < expiry)
            comp.ExpiresAt = expiry;
    }

    private void OnEmpowermentRemoved(Entity<CultEmpowermentComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, EmpoweredAlert);
    }
}
