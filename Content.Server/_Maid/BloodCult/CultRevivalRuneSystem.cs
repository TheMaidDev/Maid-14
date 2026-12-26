using System.Linq;
using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Chat;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultRevivalRuneComponent : Component
{
}

public sealed class CultRevivalRuneSystem : EntitySystem
{
    private const float TargetRange = 0.3f;
    private const float InvokerRange = 0.7f;

    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultRevivalRuneComponent, ActivateInWorldEvent>(OnActivate);
    }

    private void OnActivate(Entity<CultRevivalRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !HasComp<BloodCultistComponent>(args.User) || !_mobState.IsAlive(args.User) ||
            !_cult.TryGetCult(args.User, out var cult))
            return;

        args.Handled = true;
        var center = _transform.GetMapCoordinates(rune);
        if (!_transform.GetMapCoordinates(args.User).InRange(center, InvokerRange))
            return;

        var recipient = _lookup.GetEntitiesInRange(rune.Owner, TargetRange, LookupFlags.Dynamic | LookupFlags.Sundries)
            .Where(target => HasComp<HumanoidAppearanceComponent>(target) && HasComp<BloodCultistComponent>(target) &&
                (_mobState.IsDead(target) || _mobState.IsCritical(target)) &&
                !EntityManager.IsQueuedForDeletion(target) &&
                _transform.GetMapCoordinates(target).InRange(center, TargetRange) &&
                _cult.TryGetCult(target, out var group) && group.Owner == cult.Owner)
            .OrderBy(target => (_transform.GetMapCoordinates(target).Position - center.Position).LengthSquared())
            .FirstOrDefault();
        if (!Exists(recipient))
            return;

        if (cult.Comp.RevivalCharges == 0)
        {
            _popup.PopupEntity(Loc.GetString("maid-blood-cult-revival-no-charges"), rune, args.User);
            return;
        }

        cult.Comp.RevivalCharges--;
        RaiseLocalEvent(recipient, new RejuvenateEvent());
        _chat.TrySendInGameICMessage(args.User, "Pasnar val'keriam usinar. Savrae ines amutan. Yam'toth remium il'tarat!",
            InGameICChatType.Speak, hideChat: false);
    }
}
