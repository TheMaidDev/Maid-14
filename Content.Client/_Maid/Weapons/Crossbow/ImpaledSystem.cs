using Content.Shared._Maid.Weapons.Crossbow;
using Content.Shared.Projectiles;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client._Maid.Weapons.Crossbow;

public sealed class ImpaledSystem : SharedImpaledSystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmbeddableProjectileComponent, EntParentChangedMessage>(OnBoltParentChanged);
    }

    /// <summary>
    /// Pulling the bolt out and picking it up are predicted, so the victim has to be let go here as well.
    /// Otherwise it goes to the hand together with the bolt and is hidden there until the server answers.
    /// </summary>
    private void OnBoltParentChanged(Entity<EmbeddableProjectileComponent> ent, ref EntParentChangedMessage args)
    {
        if (_timing.ApplyingState || ent.Comp.EmbeddedIntoUid == null)
            return;

        var children = args.Transform.ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (!HasComp<ImpaledComponent>(child))
                continue;

            // There is never more than one victim.
            _transform.AttachToGridOrMap(child);
            return;
        }
    }
}
