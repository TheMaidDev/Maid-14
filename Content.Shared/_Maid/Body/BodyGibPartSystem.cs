using System.Linq;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared.Actions.Components;
using Content.Shared.Gibbing.Events;

namespace Content.Shared._Maid.Body;

public sealed class BodyGibPartSystem : EntitySystem
{
    [Dependency] private readonly WoundSystem _wounds = default!;
    [Dependency] private readonly TraumaSystem _traumas = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyGibPartComponent, AttemptEntityGibEvent>(OnGibAttempt);
        SubscribeLocalEvent<BodyGibPartComponent, EntityGibbedEvent>(OnGibbed);
        SubscribeLocalEvent<ActionsContainerComponent, AttemptEntityContentsGibEvent>(OnActionsContentsGibAttempt);
    }

    private void OnGibAttempt(Entity<BodyGibPartComponent> ent, ref AttemptEntityGibEvent args)
    {
        if (ent.Comp.Keep)
            return;

        // Skip: the part is neither dropped nor turned into giblets, and is deleted together with the body.
        args.GibType = GibType.Skip;
    }

    private void OnGibbed(Entity<BodyGibPartComponent> ent, ref EntityGibbedEvent args)
    {
        if (!ent.Comp.Keep || !TryComp<WoundableComponent>(ent, out var woundable))
            return;

        // A detached part that is still mangled gets destroyed on its next wound update:
        // mend the kept part so the skull with the player's mind survives the death of its body.
        // Traumas like broken bones keep their wounds from healing, so they go first.
        foreach (var wound in _wounds.GetWoundableWounds(ent, woundable).ToList())
        {
            foreach (var trauma in _traumas.GetAllWoundTraumas(wound).ToList())
                _traumas.RemoveTrauma(trauma);
        }

        _wounds.ForceHealWoundsOnWoundable(ent, out _, component: woundable);
    }

    /// <summary>
    ///     Actions are not items: never spill them when something holding them (a skeleton skull) is gibbed.
    ///     Dropping them failed on the missing physics and broke the gib halfway, leaving an invisible, unkillable body.
    /// </summary>
    private void OnActionsContentsGibAttempt(Entity<ActionsContainerComponent> ent, ref AttemptEntityContentsGibEvent args)
    {
        args.ExcludedContainers ??= new List<string>();
        args.ExcludedContainers.Add(ActionsContainerComponent.ContainerId);
    }
}
