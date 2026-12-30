using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory.VirtualItem;
using Robust.Shared.Utility;

namespace Content.Shared._Maid.Hands;

/// <summary>
///     Describes what an examined character holds with the White Dream wording: every item has its own line.
///     Used instead of the examine part of <see cref="SharedHandsSystem"/>.
/// </summary>
public sealed class HandsExamineSystem : EntitySystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HandsComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<HandsComponent> ent, ref ExaminedEvent args)
    {
        var user = ("user", Identity.Entity(ent, EntityManager));
        var holding = false;

        using (args.PushGroup(nameof(HandsComponent), 99))
        {
            foreach (var held in _hands.EnumerateHeld(ent.AsNullable()))
            {
                if (HasComp<VirtualItemComponent>(held))
                    continue;

                var item = FormattedMessage.EscapeText(Identity.Name(held, EntityManager));
                args.PushMarkup(Loc.GetString("maid-examine-hands", user, ("item", item)));
                holding = true;
            }

            if (!holding)
                args.PushMarkup(Loc.GetString("maid-examine-hands-empty", user));
        }
    }
}
