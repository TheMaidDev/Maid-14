using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Shared._Maid.TradeShuttleConsole;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.TradeShuttleConsole;

// That shit mostly copied from cargo system

public sealed partial class TradeShuttleConsoleSystem
{
    [Dependency] private readonly PricingSystem _pricing = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;

    private EntityQuery<TransformComponent> transformQuery;
    private EntityQuery<MobStateComponent> _mobQuery;
    private EntityQuery<CargoSellBlacklistComponent> _blacklistQuery;

    private readonly HashSet<EntityUid> _setEnts = [];
    private readonly List<(EntityUid, CargoPalletComponent, TransformComponent)> _pads = [];

    private void InitializeOrders()
    {
        transformQuery = GetEntityQuery<TransformComponent>();
        _mobQuery = GetEntityQuery<MobStateComponent>();
        _blacklistQuery = GetEntityQuery<CargoSellBlacklistComponent>();
    }

    private void SellSoldThings(Entity<TradeShuttleComponent> ent)
    {
        if (!TryComp<TradeMapComponent>(Transform(ent).MapUid, out var tradeMap) || !tradeMap.AttachedStation.IsValid())
            return;

        SellCargo(ent.Owner, tradeMap.AttachedStation);
    }

    private void SellCargo(EntityUid gridUid, EntityUid station)
    {
        if (!TryComp<StationBankAccountComponent>(station, out var bankAccount))
            return;

        if (!SellPallets(gridUid, station, out var goods))
            return;

        var baseDistribution = _cargoSystem.CreateAccountDistribution((station, bankAccount));
        var lockboxCutEnabled = _configurationManager.GetCVar(CCVars.LockboxCutEnabled);

        foreach (var (_, sellComponent, value) in goods)
        {
            Dictionary<ProtoId<CargoAccountPrototype>, double> distribution;
            if (sellComponent != null)
            {
                var cut = lockboxCutEnabled ? bankAccount.LockboxCut : bankAccount.PrimaryCut;
                distribution = new Dictionary<ProtoId<CargoAccountPrototype>, double>
                {
                    { sellComponent.OverrideAccount, cut },
                    { bankAccount.PrimaryAccount, 1.0 - cut },
                };
            }
            else
            {
                distribution = baseDistribution;
            }

            _cargoSystem.UpdateBankAccount((station, bankAccount), (int) Math.Round(value), distribution, false);
        }

        Dirty(station, bankAccount);
    }

    private bool SellPallets(EntityUid gridUid, EntityUid station, out HashSet<(EntityUid, OverrideSellComponent?, double)> goods)
    {
        GetPalletGoods(gridUid, out var toSell, out goods);

        if (toSell.Count == 0)
            return false;

        var ev = new EntitySoldEvent(toSell, station);
        RaiseLocalEvent(ref ev);

        foreach (var ent in toSell)
        {
            Del(ent);
        }

        return true;
    }

    private void GetPalletGoods(EntityUid gridUid, out HashSet<EntityUid> toSell, out HashSet<(EntityUid, OverrideSellComponent?, double)> goods)
    {
        goods = new HashSet<(EntityUid, OverrideSellComponent?, double)>();
        toSell = new HashSet<EntityUid>();
        foreach (var (palletUid, _, _) in GetCargoPallets(gridUid, BuySellType.All))
        {
            _setEnts.Clear();

            _lookup.GetEntitiesIntersecting(
                palletUid,
                _setEnts,
                LookupFlags.Dynamic | LookupFlags.Sundries);

            foreach (var ent in _setEnts)
            {
                if (toSell.Contains(ent) ||
                    transformQuery.TryGetComponent(ent, out var xform) &&
                    (xform.Anchored || !CanSell(ent, xform)))
                {
                    continue;
                }

                if (_blacklistQuery.HasComponent(ent))
                    continue;

                var price = _pricing.GetPrice(ent);
                if (price == 0)
                    continue;
                toSell.Add(ent);
                goods.Add((ent, CompOrNull<OverrideSellComponent>(ent), price));
            }
        }
    }

    private bool CanSell(EntityUid uid, TransformComponent xform)
    {
        if (_mobQuery.HasComponent(uid))
        {
            return false;
        }

        var complete = _cargoSystem.IsBountyComplete(uid, out var bountyEntities);

        // Recursively check for mobs at any point.
        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (complete && bountyEntities.Contains(child))
                continue;

            if (!CanSell(child, transformQuery.GetComponent(child)))
                return false;
        }

        return true;
    }

    private List<(EntityUid Entity, CargoPalletComponent Component, TransformComponent PalletXform)> GetCargoPallets(EntityUid gridUid, BuySellType requestType = BuySellType.All)
    {
        _pads.Clear();

        var query = AllEntityQuery<CargoPalletComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var comp, out var compXform))
        {
            if (compXform.ParentUid != gridUid ||
                !compXform.Anchored)
                continue;

            if ((requestType & comp.PalletType) == 0)
                continue;

            _pads.Add((uid, comp, compXform));
        }

        return _pads;
    }
}
