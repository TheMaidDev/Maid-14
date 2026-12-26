using System.Linq;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Body.Systems;
using Content.Server.RoundEnd;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Players;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class BloodCultRuleComponent : Component
{
    public EntityUid? TargetMind;
    public bool TargetOffered;
    public int RevivalCharges = 3;
    public EntityUid? SummoningRune;
    public bool Succeeded;
}

public sealed class BloodCultRuleSystem : GameRuleSystem<BloodCultRuleComponent>
{
    private static readonly ProtoId<NpcFactionPrototype> CultFaction = "BloodCult";
    private static readonly ProtoId<NpcFactionPrototype> StationFaction = "NanoTrasen";

    [Dependency] private readonly AntagSelectionSystem _antags = default!;
    [Dependency] private readonly NpcFactionSystem _factions = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly RoundEndSystem _roundEnd = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ISharedPlayerManager _players = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RulePlayerJobsAssignedEvent>(OnJobsAssigned);
        SubscribeLocalEvent<BloodCultistComponent, MobStateChangedEvent>(OnCultistStateChanged);
        SubscribeLocalEvent<BloodCultRuleComponent, AfterAntagEntitySelectedEvent>(OnCultistSelected);
    }

    protected override void Started(
        EntityUid uid,
        BloodCultRuleComponent component,
        GameRuleComponent gameRule,
        GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);
        if (GameTicker.RunLevel != GameRunLevel.InRound)
            return;

        var crew = _players.Sessions.Where(player =>
            GameTicker.PlayerGameStatuses.TryGetValue(player.UserId, out var status) &&
            status == PlayerGameStatus.JoinedGame);
        SelectCultists((uid, component), crew);
    }

    private void OnJobsAssigned(RulePlayerJobsAssignedEvent args)
    {
        foreach (var uid in GameTicker.GetActiveGameRules())
        {
            if (TryComp<BloodCultRuleComponent>(uid, out var cult))
                SelectCultists((uid, cult), args.Players);
        }
    }

    private void SelectCultists(Entity<BloodCultRuleComponent> cult, IEnumerable<ICommonSession> players)
    {
        if (!TryComp<AntagSelectionComponent>(cult, out var selection) || selection.AssignmentComplete)
            return;

        var crew = players.Where(player =>
            player.GetMind() != null && HasComp<HumanoidAppearanceComponent>(player.AttachedEntity)).ToList();
        var definition = selection.Definitions[0];
        var candidates = crew.Where(player =>
            _antags.IsSessionValid((cult.Owner, selection), player, definition) &&
            _antags.IsEntityValid(player.AttachedEntity, definition)).ToList();

        // One member of the crew must remain available as the cult's shared target.
        var available = Math.Min(candidates.Count, crew.Count - 1);
        if (available < 1)
        {
            GameTicker.EndGameRule(cult);
            return;
        }

        var volunteerCount = candidates.Count(player => _antags.HasPrimaryAntagPreference(player, definition));
        var preferredPoolSize = volunteerCount == 0 ? candidates.Count : volunteerCount;
        var count = Math.Min(preferredPoolSize >= 4 ? 4 : 2, available);
        definition.Min = count;
        definition.Max = count;
        selection.Definitions[0] = definition;

        _antags.ChooseAntags((cult.Owner, selection), candidates);
        _antags.AssignPreSelectedSessions((cult.Owner, selection));

        var targets = crew.Where(player => !selection.AssignedSessions.Contains(player)).ToList();
        var target = RobustRandom.Pick(targets);
        cult.Comp.TargetMind = target.GetMind();
        if (target.AttachedEntity is not { } targetBody)
            return;

        var briefing = Loc.GetString("maid-blood-cult-target", ("target", targetBody));
        foreach (var member in selection.AssignedSessions)
            _antags.SendBriefing(member, briefing, Color.DarkRed, null);
    }

    /// <summary>
    /// Finds the active blood cult whose antagonist selection includes the entity's mind.
    /// </summary>
    /// <returns>Whether a matching cult was found.</returns>
    public bool TryGetCult(EntityUid member, out Entity<BloodCultRuleComponent> cult)
    {
        cult = default;
        if (_mind.GetMind(member) is not { } mind)
            return false;

        foreach (var rule in GameTicker.GetActiveGameRules())
        {
            if (!TryComp<BloodCultRuleComponent>(rule, out var component) ||
                !TryComp<AntagSelectionComponent>(rule, out var selection) ||
                !selection.AssignedMinds.Any(assigned => assigned.Item1 == mind))
                continue;

            cult = (rule, component);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Enumerates the cult's assigned bodies that still have the blood cultist component.
    /// </summary>
    /// <returns>The current member bodies, including dead bodies that still exist.</returns>
    public IEnumerable<EntityUid> GetCultMembers(Entity<BloodCultRuleComponent> cult)
    {
        if (!TryComp<AntagSelectionComponent>(cult, out var selection))
            yield break;

        foreach (var (mind, _) in selection.AssignedMinds)
        {
            if (TryComp<MindComponent>(mind, out var member) && member.OwnedEntity is { } body &&
                HasComp<BloodCultistComponent>(body) && !TerminatingOrDeleted(body))
                yield return body;
        }
    }

    /// <summary>
    /// Collects living cult members near the rune who are outside containers.
    /// </summary>
    /// <returns>A snapshot of the members eligible to participate.</returns>
    public List<EntityUid> GetRitualParticipants(EntityUid rune, Entity<BloodCultRuleComponent> cult)
    {
        const float range = 0.7f;
        var center = _transform.GetMapCoordinates(rune);
        return GetCultMembers(cult).Where(member =>
            _mobState.IsAlive(member) && !_containers.IsEntityInContainer(member) &&
            _transform.GetMapCoordinates(member).InRange(center, range)).ToList();
    }

    /// <summary>
    /// Attempts to assign the cult antagonist role to a recruit, bypassing role preferences.
    /// </summary>
    /// <returns>Whether the recruit was assigned the role.</returns>
    public bool TryConvert(Entity<BloodCultRuleComponent> cult, ICommonSession recruit)
    {
        if (recruit.GetMind() == cult.Comp.TargetMind || !TryComp<AntagSelectionComponent>(cult, out var selection))
            return false;

        return _antags.TryMakeAntag((cult.Owner, selection), recruit, selection.Definitions[0], checkPref: false);
    }

    /// <summary>
    /// Checks the cult's membership and target requirements for the final ritual.
    /// </summary>
    /// <returns>Whether the cult meets the requirements and has yet to complete the ritual.</returns>
    public bool CanSummon(Entity<BloodCultRuleComponent> cult)
    {
        if (cult.Comp.Succeeded)
            return false;

        var members = GetCultMembers(cult).ToHashSet();
        var constructs = EntityQueryEnumerator<CultConstructComponent>();
        while (constructs.MoveNext(out var uid, out var construct))
        {
            if (construct.Cult == cult.Owner && _mobState.IsAlive(uid) &&
                !EntityManager.IsQueuedForDeletion(uid) && _mind.GetMind(uid) != null)
                members.Add(uid);
        }

        if (members.Count < 11)
            return false;

        return cult.Comp.TargetOffered ||
            TryComp<MindComponent>(cult.Comp.TargetMind, out var target) && _mind.IsCharacterDeadIc(target);
    }

    /// <summary>
    /// Records the cult's victory, transfers cultist minds to reapers, and ends the round.
    /// </summary>
    public void CompleteSummoning(Entity<BloodCultRuleComponent> cult)
    {
        if (cult.Comp.Succeeded || !TryComp<AntagSelectionComponent>(cult, out var selection))
            return;

        cult.Comp.Succeeded = true;
        foreach (var (mind, _) in selection.AssignedMinds)
        {
            if (!TryComp<MindComponent>(mind, out var member) ||
                member.OwnedEntity is not { } body || !HasComp<BloodCultistComponent>(body))
                continue;

            var reaper = SpawnAttachedTo("ReaperConstruct", Transform(body).Coordinates);
            _mind.TransferTo(mind, reaper, mind: member);
            _body.GibBody(body);
        }

        _roundEnd.EndRound();
    }

    private void OnCultistStateChanged(Entity<BloodCultistComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || GameTicker.RunLevel != GameRunLevel.InRound ||
            !TryGetCult(ent, out var cult) || cult.Comp.Succeeded ||
            !TryComp<AntagSelectionComponent>(cult, out var selection))
            return;

        foreach (var (mind, _) in selection.AssignedMinds)
        {
            if (TryComp<MindComponent>(mind, out var member) &&
                member.OwnedEntity is { } body && HasComp<BloodCultistComponent>(body) && _mobState.IsAlive(body))
                return;
        }

        _roundEnd.EndRound();
    }

    protected override void AppendRoundEndText(
        EntityUid uid,
        BloodCultRuleComponent component,
        GameRuleComponent gameRule,
        ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(uid, component, gameRule, ref args);
        args.AddLine(Loc.GetString(component.Succeeded ? "maid-blood-cult-victory" : "maid-blood-cult-defeat"));
    }

    private void OnCultistSelected(Entity<BloodCultRuleComponent> rule, ref AfterAntagEntitySelectedEvent args)
    {
        _factions.RemoveFaction(args.EntityUid, StationFaction, false);
        _factions.AddFaction(args.EntityUid, CultFaction);
    }
}
