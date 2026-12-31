using System.Linq;
using Content.Server._Maid.Cargo.Components;
using Content.Server.Cargo.Components;
using Content.Server.Shuttles.Events;
using Content.Shared.Cargo;
using Content.Shared.Cargo.BUI;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Cargo.Systems;

/// <summary>
/// Approved orders wait in the station order list until the cargo shuttle or a telepad brings them.
/// </summary>
public sealed partial class CargoSystem
{
    private void InitializeDelivery()
    {
        SubscribeLocalEvent<CargoShuttleConsoleComponent, BoundUIOpenedEvent>(OnShuttleConsoleOpened);
        SubscribeLocalEvent<CargoShuttleComponent, FTLStartedEvent>(OnCargoShuttleDeparted);
        SubscribeLocalEvent<CargoShuttleComponent, FTLCompletedEvent>(OnCargoShuttleArrived);
    }

    /// <summary>
    /// Puts the approved orders of the station on the pads of the shuttle, one crate per pad.
    /// Orders that do not fit stay in the list for the next trip.
    /// </summary>
    public void LoadApprovedOrders(EntityUid shuttle, EntityUid station)
    {
        if (!TryComp<StationCargoOrderDatabaseComponent>(station, out var orderDatabase))
            return;

        var pads = GetCargoPallets(shuttle).ToList();
        while (pads.Count > 0)
        {
            var pad = _random.PickAndTake(pads);
            var coordinates = new EntityCoordinates(shuttle, pad.PalletXform.LocalPosition);

            if (!FulfillNextApprovedOrder((station, orderDatabase), coordinates, orderDatabase.PrinterOutput))
                break;
        }

        UpdateOrders(station);
    }

    /// <summary>
    /// Spawns one crate of the first approved order in the station list.
    /// </summary>
    private bool FulfillNextApprovedOrder(Entity<StationCargoOrderDatabaseComponent> station, EntityCoordinates spawn, string? paperProto)
    {
        foreach (var account in GetDeliveryAccounts(station))
        {
            if (PopFrontOrder(station.Comp, account, out var order))
                return FulfillOrder(order, order.Account, spawn, paperProto);
        }

        return false;
    }

    /// <summary>
    /// Every department has its own order list, the primary one is delivered first.
    /// </summary>
    private List<ProtoId<CargoAccountPrototype>> GetDeliveryAccounts(Entity<StationCargoOrderDatabaseComponent> station)
    {
        var accounts = station.Comp.Orders.Keys.ToList();

        if (TryComp<StationBankAccountComponent>(station, out var bank) && accounts.Remove(bank.PrimaryAccount))
            accounts.Insert(0, bank.PrimaryAccount);

        return accounts;
    }

    #region Cargo shuttle console

    private void OnShuttleConsoleOpened(Entity<CargoShuttleConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateShuttleConsole(ent, _station.GetOwningStation(ent));
    }

    private void OnCargoShuttleDeparted(Entity<CargoShuttleComponent> ent, ref FTLStartedEvent args)
    {
        if (_station.GetOwningStation(ent) is { } station)
            UpdateShuttleConsoles(station);
    }

    private void OnCargoShuttleArrived(Entity<CargoShuttleComponent> ent, ref FTLCompletedEvent args)
    {
        if (_station.GetOwningStation(ent) is { } station)
            UpdateShuttleConsoles(station);
    }

    private void UpdateShuttleConsoles(EntityUid station)
    {
        var query = AllEntityQuery<CargoShuttleConsoleComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_station.GetOwningStation(uid) == station)
                UpdateShuttleConsole(uid, station);
        }
    }

    private void UpdateShuttleConsole(EntityUid console, EntityUid? station)
    {
        if (!_uiSystem.HasUi(console, CargoConsoleUiKey.Shuttle))
            return;

        var shuttle = GetCargoShuttle(station);

        _uiSystem.SetUiState(console,
            CargoConsoleUiKey.Shuttle,
            new CargoShuttleConsoleBoundUserInterfaceState(
                station != null ? Name(station.Value) : Loc.GetString("cargo-shuttle-console-station-unknown"),
                shuttle != null ? Name(shuttle.Value) : Loc.GetString("cargo-shuttle-console-shuttle-not-found"),
                GetProjectedOrders(station, shuttle),
                IsAtStation(shuttle, station)));
    }

    private EntityUid? GetCargoShuttle(EntityUid? station)
    {
        if (!TryComp<StationDataComponent>(station, out var data))
            return null;

        foreach (var grid in data.Grids)
        {
            if (HasComp<CargoShuttleComponent>(grid))
                return grid;
        }

        return null;
    }

    private bool IsAtStation(EntityUid? shuttle, EntityUid? station)
    {
        if (shuttle == null || station == null || _station.GetLargestGrid(station.Value) is not { } stationGrid)
            return false;

        return Transform(shuttle.Value).MapID == Transform(stationGrid).MapID;
    }

    /// <summary>
    /// Returns the approved orders that fit on the pads of the cargo shuttle.
    /// </summary>
    private List<CargoOrderData> GetProjectedOrders(EntityUid? station, EntityUid? shuttle)
    {
        var projected = new List<CargoOrderData>();

        if (shuttle == null || !TryComp<StationCargoOrderDatabaseComponent>(station, out var orderDatabase))
            return projected;

        var space = GetCargoPallets(shuttle.Value).Count;

        foreach (var account in GetDeliveryAccounts((station.Value, orderDatabase)))
        {
            foreach (var order in orderDatabase.Orders[account])
            {
                if (!order.Approved)
                    continue;

                if (space <= 0)
                    return projected;

                var amount = Math.Min(order.OrderQuantity - order.NumDispatched, space);
                space -= amount;

                projected.Add(new CargoOrderData(order.OrderId,
                    order.ProductId,
                    order.ProductName,
                    order.Price,
                    amount,
                    order.Requester,
                    order.Reason,
                    order.Account,
                    order.Cooldown)
                {
                    Approved = true,
                });
            }
        }

        return projected;
    }

    #endregion
}
