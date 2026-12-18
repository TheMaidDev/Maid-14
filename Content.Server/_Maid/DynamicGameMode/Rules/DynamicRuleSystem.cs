using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Server.RoundEnd;
using Content.Shared._Maid.DynamicGameMode.EntityTableConditions;
using Content.Shared.Database;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.Conditions;
using Content.Shared._Maid.DynamicGameMode.Rules;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.DynamicGameMode.Rules;

public sealed class DynamicRuleSystem : GameRuleSystem<DynamicRuleComponent>
{
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly EntityTableSystem _entityTable = default!;
    [Dependency] private readonly RoundEndSystem _roundEnd = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MobStateSystem _mobStateSystem = default!;
    [Dependency] private readonly GameTicker _gameTicker = default!;
    [Dependency] private readonly AntagSelectionSystem _antagSelection = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly ISharedPlayerManager _players = default!;
    private static readonly EntProtoId SleeperAgents = "SleeperAgents";
    private static readonly TimeSpan PopulationRetryInterval = TimeSpan.FromSeconds(10);

    protected override void Added(EntityUid uid, DynamicRuleComponent component, GameRuleComponent gameRule, GameRuleAddedEvent args)
    {
        base.Added(uid, component, gameRule, args);

        var random = _random.Next(component.StartingBudgetMin, component.StartingBudgetMax);
        var playerCount = _gameTicker.ReadyPlayerCount();

        // We apply min for each argument for proper distribution
        var perPlayer = _random.NextFloat(
            MathF.Min(component.AddStartingBudgetPerReadyPlayerMin * playerCount, component.MaxAddedStartingBudgetPerReadyPlayer),
            MathF.Min(component.AddStartingBudgetPerReadyPlayerMax * playerCount, component.MaxAddedStartingBudgetPerReadyPlayer)
        );

        component.Budget = random + perPlayer;

        _adminLog.Add(LogType.EventStarted, LogImpact.High, $"Dynamic Rule active with initial budget {component.Budget} (random {random} + per player {perPlayer})");

        component.LastBudgetUpdate = Timing.CurTime;
    }

    protected override void Started(EntityUid uid, DynamicRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);

        // Since we don't know how long until this rule is activated, we need to
        // set the last budget update to now so it doesn't immediately give the component a bunch of points.
        component.LastBudgetUpdate = Timing.CurTime;
        RescheduleNextRule((uid, component));
        StartSelection((uid, component));
    }

    protected override void Ended(EntityUid uid, DynamicRuleComponent component, GameRuleComponent gameRule, GameRuleEndedEvent args)
    {
        base.Ended(uid, component, gameRule, args);

        foreach (var rule in component.Rules)
        {
            GameTicker.EndGameRule(rule);
        }
    }

    private int GetAliveCrewCount()
   {
       var count = 0;
       var query = EntityQueryEnumerator<HumanoidAppearanceComponent, ActorComponent, MobStateComponent>();
       while (query.MoveNext(out var uid, out _, out _, out var mobState))
       {
           if (_mobStateSystem.IsAlive(uid, mobState))
               count++;
       }
       return count;
   }

    private int GetRulePopulation() => _gameTicker.RunLevel == GameRunLevel.PreRoundLobby
        ? _gameTicker.ReadyPlayerCount()
        : GetAliveCrewCount();

    protected override void ActiveTick(EntityUid uid, DynamicRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (Timing.CurTime < component.NextRuleTime)
            return;

        // don't spawn antags during evac
        // Do that before reshedule so spamming with evac don't stop antags from spawning
        if (_roundEnd.IsRoundEndRequested())
            return;

        if (GetAliveCrewCount() < component.MinPlayersForRuleSpawn)
        {
            component.NextRuleTime = Timing.CurTime + PopulationRetryInterval;
            return;
        }

        RescheduleNextRule((uid, component));
        Execute((uid, component));
    }

    private void RescheduleNextRule(Entity<DynamicRuleComponent> entity)
    {
        entity.Comp.NextRuleTime =
            Timing.CurTime + _random.Next(entity.Comp.MinRuleInterval, entity.Comp.MaxRuleInterval);
    }

    private bool CanSelectAntag(EntProtoId rule, List<ICommonSession> readyPlayers)
    {
        if (!_prototypes.Index(rule).TryGetComponent(out AntagSelectionComponent? selection, EntityManager.ComponentFactory))
            return true;

        // The pool checks preferences, bans, and antagonists already selected by other rules.
        var prototypeSelection = new Entity<AntagSelectionComponent>(EntityUid.Invalid, selection);
        return selection.Definitions.Any(definition => definition.PickPlayer
            ? _antagSelection.GetPlayerPool(prototypeSelection, readyPlayers, definition).Count > 0
            : definition.SpawnerPrototype != null);
    }

    /// <summary>
    /// Generates and returns a list of randomly selected,
    /// valid rules to spawn based on <see cref="DynamicRuleComponent.Table"/>.
    /// </summary>
    private IEnumerable<EntProtoId> GetRuleSpawns(Entity<DynamicRuleComponent> entity)
    {
        var population = GetRulePopulation();
        UpdateBudget(entity, population);
        // Preset rules start before the game ticker records the round start time.
        var duration = _gameTicker.RunLevel == GameRunLevel.PreRoundLobby
            ? TimeSpan.Zero
            : _gameTicker.RoundDuration();
        var contextData = new Dictionary<string, object>
        {
            { RoundDurationCondition.DurationContextKey, duration },
            { PlayerCountCondition.PlayerCountContextKey, population },
            { RuleHasBudgetCondition.BudgetContextKey, entity.Comp.Budget },
            { MaxRuleOccurenceCondition.SpawnedRulesContextKey, entity.Comp.SpawnedRules },
        };

        if (_gameTicker.RunLevel == GameRunLevel.PreRoundLobby)
        {
            var readyPlayers = _players.Sessions.Where(session =>
                _gameTicker.PlayerGameStatuses.TryGetValue(session.UserId, out var status)
                && (!_gameTicker.LobbyEnabled || status == PlayerGameStatus.ReadyToPlay)).ToList();

            contextData.Add(RoundStartAntagAvailabilityCondition.ContextKey,
                (EntProtoId rule) => CanSelectAntag(rule, readyPlayers));
        }

        return _entityTable.GetSpawns(entity.Comp.Table, ctx: new EntityTableContext(contextData));
    }

    /// <summary>
    /// Updates the budget of the provided dynamic rule component based on the amount of time since the last update
    /// multiplied by the <see cref="DynamicRuleComponent.BudgetPerSecond"/> value.
    /// </summary>
    private void UpdateBudget(Entity<DynamicRuleComponent> entity, int? population = null)
    {
        var duration = (float) (Timing.CurTime - entity.Comp.LastBudgetUpdate).TotalSeconds;

        var maxBudget = MathF.Max(entity.Comp.MinimumBudgetCap, entity.Comp.MaxPointsPerPlayer * (population ?? GetRulePopulation()));
        entity.Comp.Budget = MathF.Min(entity.Comp.Budget + duration * entity.Comp.BudgetPerSecond, maxBudget);
        entity.Comp.LastBudgetUpdate = Timing.CurTime;
    }

    /// <summary>
    /// Executes this rule, generating new dynamic rules and starting them.
    /// </summary>
    /// <returns>
    /// Returns a list of the rules that were executed.
    /// </returns>
    private List<EntityUid> Execute(Entity<DynamicRuleComponent> entity)
    {
        var executedRules = new List<EntityUid>();

        foreach (var rule in GetRuleSpawns(entity))
        {
            if (rule == SleeperAgents)
            {
                var crew = _players.Sessions.Where(session => session.AttachedEntity is { } body &&
                    _mobStateSystem.IsAlive(body) && _gameTicker.PlayerGameStatuses.TryGetValue(session.UserId, out var status) &&
                    status == PlayerGameStatus.JoinedGame).ToList();
                if (!CanSelectAntag(rule, crew))
                {
                    entity.Comp.NextRuleTime = Timing.CurTime + PopulationRetryInterval;
                    continue;
                }
            }

            if (!GameTicker.StartGameRule(rule, out var ruleUid))
                continue;

            // SleeperAgents selects synchronously. A failed roll must not consume
            // the only low-population midround threat or its budget.
            if (rule == SleeperAgents && Comp<AntagSelectionComponent>(ruleUid).AssignedMinds.Count == 0)
            {
                GameTicker.EndGameRule(ruleUid);
                entity.Comp.NextRuleTime = Timing.CurTime + PopulationRetryInterval;
                continue;
            }

            executedRules.Add(ruleUid);
            entity.Comp.SpawnedRules.Add(rule);

            if (TryComp<DynamicRuleCostComponent>(ruleUid, out var cost))
            {
                entity.Comp.Budget -= cost.Cost;
                _adminLog.Add(LogType.EventRan, LogImpact.High, $"{ToPrettyString(entity)} ran rule {ToPrettyString(ruleUid)} with cost {cost.Cost} on budget {entity.Comp.Budget}.");
            }
            else
            {
                _adminLog.Add(LogType.EventRan, LogImpact.High, $"{ToPrettyString(entity)} ran rule {ToPrettyString(ruleUid)} which had no cost.");
            }
        }

        entity.Comp.Rules.AddRange(executedRules);
        return executedRules;
    }

    private void StartSelection(Entity<DynamicRuleComponent> entity)
    {
        var budget = entity.Comp.Budget;
        if (GetRulePopulation() >= entity.Comp.MinPlayersForRuleSpawn)
            budget = MathF.Max(budget, entity.Comp.MinimumBudgetCap);
        var roundstartBudget = MathF.Min(budget, MathF.Max(
            budget * entity.Comp.BudgetPercentageForRoundStart, entity.Comp.MinimumBudgetCap));
        var midroundReserve = budget - roundstartBudget;
        entity.Comp.Budget = roundstartBudget;

        var executedRules = Execute(entity);
        var loopCount = 0;
        while (executedRules.Count != 0 && loopCount < 100) // Upper bound for safty
        {
            executedRules = Execute(entity);

            loopCount++;
        }

        entity.Comp.Budget += midroundReserve;
    }

    #region Command Methods

    public List<EntityUid> GetDynamicRules()
    {
        var rules = new List<EntityUid>();
        var query = EntityQueryEnumerator<DynamicRuleComponent, GameRuleComponent>();
        while (query.MoveNext(out var uid, out _, out var comp))
        {
            if (!GameTicker.IsGameRuleActive(uid, comp))
                continue;
            rules.Add(uid);
        }

        return rules;
    }

    public float? GetRuleBudget(Entity<DynamicRuleComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        UpdateBudget((entity.Owner, entity.Comp));
        return entity.Comp.Budget;
    }

    public float? AdjustBudget(Entity<DynamicRuleComponent?> entity, float amount)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        UpdateBudget((entity.Owner, entity.Comp));
        entity.Comp.Budget += amount;
        return entity.Comp.Budget;
    }

    public float? SetBudget(Entity<DynamicRuleComponent?> entity, float amount)
    {
        if (!Resolve(entity, ref entity.Comp))
            return null;

        entity.Comp.LastBudgetUpdate = Timing.CurTime;
        entity.Comp.Budget = amount;
        return entity.Comp.Budget;
    }

    public IEnumerable<EntProtoId> DryRun(Entity<DynamicRuleComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return new List<EntProtoId>();

        return GetRuleSpawns((entity.Owner, entity.Comp));
    }

    public IEnumerable<EntityUid> ExecuteNow(Entity<DynamicRuleComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return new List<EntityUid>();

        return Execute((entity.Owner, entity.Comp));
    }

    public IEnumerable<EntityUid> Rules(Entity<DynamicRuleComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return new List<EntityUid>();

        return entity.Comp.Rules;
    }

    #endregion
}
