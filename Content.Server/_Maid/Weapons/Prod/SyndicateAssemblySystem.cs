using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Construction;
using Content.Server.Roles;
using Content.Shared._Maid.Weapons.Prod;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.NukeOps;
using Content.Shared.Stacks;

namespace Content.Server._Maid.Weapons.Prod;

public sealed class SyndicateAssemblySystem : EntitySystem
{
    [Dependency] private readonly AntagSelectionSystem _antag = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly RoleSystem _role = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SyndicateAssemblyComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(ConstructionSystem)]);
    }

    private void OnInteractUsing(Entity<SyndicateAssemblyComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || CompOrNull<StackComponent>(args.Used)?.StackTypeId != ent.Comp.Material.Id || IsSyndicate(args.User))
            return;

        args.Handled = true;
    }

    /// <summary>
    /// The operative component covers those without a role of their own, like the reinforcement called by operatives.
    /// </summary>
    private bool IsSyndicate(EntityUid user)
    {
        if (!_mind.TryGetMind(user, out var mind, out _))
            return HasComp<NukeOperativeComponent>(user) && !HasComp<SyndicateAssemblyBlockedComponent>(user);

        if (_role.MindHasRole<TraitorRoleComponent>(mind))
            return true;

        return (HasComp<NukeOperativeComponent>(user) || _role.MindHasRole<NukeopsRoleComponent>(mind))
               && !HasComp<SyndicateAssemblyBlockedComponent>(user)
               && !IsBlockedByRule(mind);
    }

    private bool IsBlockedByRule(EntityUid mind)
    {
        var query = EntityQueryEnumerator<SyndicateAssemblyBlockedComponent, AntagSelectionComponent>();
        while (query.MoveNext(out var rule, out _, out var antags))
        {
            if (_antag.GetAntagMindEntityUids((rule, antags)).Contains(mind))
                return true;
        }

        return false;
    }
}
