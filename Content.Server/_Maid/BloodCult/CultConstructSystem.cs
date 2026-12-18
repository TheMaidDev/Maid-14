using System.Linq;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultSoulShardComponent : Component
{
    public EntityUid Cult;
}

[RegisterComponent]
public sealed partial class CultConstructComponent : Component
{
    public EntityUid Cult;
}

[RegisterComponent]
public sealed partial class CultConstructShellComponent : Component
{
    public ContainerSlot Shard = default!;
}

[RegisterComponent]
public sealed partial class CultBloodAltarComponent : Component
{
    public TimeSpan ReadyAt;
}

public sealed class CultConstructSystem : EntitySystem
{
    private static readonly EntProtoId[] Forms = ["JuggernautConstruct", "ArtificerConstruct", "WraithConstruct"];
    private const CultRuneUiKey Key = CultRuneUiKey.Construct;

    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly MobStateSystem _states = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultBloodAltarComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<CultConstructShellComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<CultConstructShellComponent, InteractUsingEvent>(OnInsert);
        SubscribeLocalEvent<CultConstructShellComponent, ActivateInWorldEvent>(OnReopen);
        SubscribeLocalEvent<CultConstructShellComponent, CultRuneDrawMessage>(OnChoose);
    }

    private bool CanUse(EntityUid user, EntityUid target, out Entity<BloodCultRuleComponent> cult)
    {
        return _cult.TryGetCult(user, out cult) && !cult.Comp.Succeeded &&
            HasComp<BloodCultistComponent>(user) && _states.IsAlive(user) &&
            _interaction.InRangeUnobstructed(user, target);
    }

    private void OnActivate(Entity<CultBloodAltarComponent> altar, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !CanUse(args.User, altar, out _) || !Transform(altar).Anchored ||
            _timing.CurTime < altar.Comp.ReadyAt)
            return;

        args.Handled = true;
        altar.Comp.ReadyAt = _timing.CurTime + TimeSpan.FromSeconds(240);
        SpawnAtPosition("ConstructShell", Transform(altar).Coordinates);
    }

    private void OnInit(Entity<CultConstructShellComponent> shell, ref ComponentInit args)
    {
        shell.Comp.Shard = _containers.EnsureContainer<ContainerSlot>(shell.Owner, "soul-shard");
    }

    private void OnInsert(Entity<CultConstructShellComponent> shell, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<CultSoulShardComponent>(args.Used, out var shard) ||
            !CanUse(args.User, shell, out var cult) || shard.Cult != cult.Owner ||
            !_hands.IsHolding(args.User, args.Used) || !HasComp<ActorComponent>(args.Used) ||
            _mind.GetMind(args.Used) == null || !_containers.Insert(args.Used, shell.Comp.Shard))
            return;

        args.Handled = true;
        OpenChoices(shell, args.Used);
    }

    private void OnReopen(Entity<CultConstructShellComponent> shell, ref ActivateInWorldEvent args)
    {
        if (args.Handled || shell.Comp.Shard.ContainedEntity is not { } shard ||
            !CanUse(args.User, shell, out var cult) || !TryComp<CultSoulShardComponent>(shard, out var soul) ||
            soul.Cult != cult.Owner)
            return;

        args.Handled = true;
        OpenChoices(shell, shard);
    }

    private void OpenChoices(EntityUid shell, EntityUid shard)
    {
        var options = Forms.Select(form => new CultRuneOption(form, _prototypes.Index(form).Name, false)).ToList();
        _ui.SetUiState(shell, Key, new CultRuneDrawState(options));
        _ui.TryOpenUi(shell, Key, shard);
    }

    private void OnChoose(Entity<CultConstructShellComponent> shell, ref CultRuneDrawMessage args)
    {
        TryCreate(shell.Owner, args.Actor, args.Rune);
    }

    internal bool TryCreate(Entity<CultConstructShellComponent?> shell, EntityUid actor, EntProtoId form)
    {
        if (!Forms.Contains(form) || !Resolve(shell, ref shell.Comp) || EntityManager.IsQueuedForDeletion(shell) ||
            shell.Comp.Shard.ContainedEntity != actor || !TryComp<CultSoulShardComponent>(actor, out var shard) ||
            !TryComp<BloodCultRuleComponent>(shard.Cult, out var cult) || cult.Succeeded ||
            !HasComp<ActorComponent>(actor) || _mind.GetMind(actor) is not { } mind)
            return false;

        var body = SpawnAtPosition(form, Transform(shell).Coordinates);
        Comp<CultConstructComponent>(body).Cult = shard.Cult;
        _mind.TransferTo(mind, body);
        QueueDel(shell.Owner);
        return true;
    }
}
