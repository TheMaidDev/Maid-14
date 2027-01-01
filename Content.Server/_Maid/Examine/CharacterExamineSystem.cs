using System.Linq;
using Content.Goobstation.Common.Identity;
using Content.Server._White.Examine;
using Content.Server.Access.Systems;
using Content.Server.Chat.Managers;
using Content.Server.IdentityManagement;
using Content.Shared._Goobstation.Heretic.Components;
using Content.Shared._Maid.CVars;
using Content.Shared._Maid.UserInterface;
using Content.Shared.Access.Systems;
using Content.Shared.Chat;
using Content.Shared.Dataset;
using Content.Shared.Examine;
using Content.Shared.HealthExaminable;
using Content.Shared.IdentityManagement.Components;
using Content.Shared.Inventory;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Maid.Examine;

/// <summary>
///     Describes an examined character with the White Dream wording, in the window at the cursor and in chat.
///     Used instead of the character part of <see cref="ExaminableCharacterSystem"/>.
/// </summary>
/// <remarks>
///     Legacy and Fancy write everything to chat. None writes nothing, unless the player keeps
///     <see cref="MaidCVars.ExamineChatCharacters"/> on: then characters and the body figure are written as on White Dream.
/// </remarks>
public sealed class CharacterExamineSystem : EntitySystem
{
    [Dependency] private readonly IChatManager _chat = default!;
    [Dependency] private readonly INetConfigurationManager _netConfig = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IdCardSystem _idCard = default!;
    [Dependency] private readonly IdentitySystem _identity = default!;
    [Dependency] private readonly IdExaminableSystem _idExaminable = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;

    /// <summary>
    ///     The slots that are described, in the order of the lines.
    /// </summary>
    private static readonly ProtoId<DatasetPrototype> SlotsDataset = "MaidExamineChatSlots";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ExaminableCharacterComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<HealthExaminableComponent, BodyFigureExaminedEvent>(OnBodyFigureExamined);
    }

    private void OnExamined(Entity<ExaminableCharacterComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || !TryComp<ActorComponent>(args.Examiner, out var actor))
            return;

        var style = GetStyle(actor.PlayerSession);
        var icons = style is DetailedExamineType.Legacy or DetailedExamineType.Fancy;
        var slots = _proto.Index(SlotsDataset).Values;

        var name = Loc.GetString("maid-examine-name", ("name", FormattedMessage.EscapeText(GetName(ent))));
        var chatLines = new List<string>();
        var priority = slots.Count + 1;

        // The card of someone who looks like a bush or a shadow would give them away
        if (GetDisguise(ent) == null && _idExaminable.GetInfo(ent) is { } card)
        {
            card = FormattedMessage.EscapeText(card);
            args.PushMarkup($"[font size=10]{card}[/font]", priority);
            chatLines.Add(card);
        }

        foreach (var slot in slots)
        {
            priority--;

            if (!_inventory.TryGetSlotEntity(ent, slot, out var worn) || HasComp<StripMenuInvisibleComponent>(worn))
                continue;

            var item = Loc.GetString("maid-examine-item", ("item", FormattedMessage.EscapeText(Name(worn.Value))));
            args.PushMarkup($"[font size=10]{Loc.GetString($"maid-examine-slot-{slot}", ("ent", ent), ("item", item))}[/font]", priority);

            if (icons)
                item = Loc.GetString("maid-examine-item-icon", ("id", GetNetEntity(worn.Value).Id), ("item", item));

            chatLines.Add(Loc.GetString($"maid-examine-slot-{slot}", ("ent", ent), ("item", item)));
        }

        if (style != DetailedExamineType.None || WritesCharacters(actor.PlayerSession))
            SendToChat(actor.PlayerSession, style, name, chatLines);
    }

    /// <summary>
    ///     With the "None" style the answer to a click on the body figure is written here.
    ///     The other styles write it themselves.
    /// </summary>
    private void OnBodyFigureExamined(Entity<HealthExaminableComponent> ent, ref BodyFigureExaminedEvent args)
    {
        if (!TryComp<ActorComponent>(ent, out var actor)
            || GetStyle(actor.PlayerSession) != DetailedExamineType.None
            || !WritesCharacters(actor.PlayerSession))
            return;

        var name = Loc.GetString("examine-present", ("name", FormattedMessage.EscapeText(_identity.GetEntityIdentity(ent))));
        SendToChat(actor.PlayerSession, DetailedExamineType.None, name, new List<string> { args.Message.ToMarkup() });
    }

    private DetailedExamineType GetStyle(ICommonSession session)
    {
        return (DetailedExamineType) _netConfig.GetClientCVar(session.Channel, MaidCVars.DetailedExamineStyle);
    }

    private bool WritesCharacters(ICommonSession session)
    {
        return _netConfig.GetClientCVar(session.Channel, MaidCVars.ExamineChatCharacters);
    }

    /// <summary>
    ///     The entity someone looks like (a bush, a shadow), if any.
    /// </summary>
    private EntityUid? GetDisguise(EntityUid uid)
    {
        var disguise = new GetIdentityRepresentationEntityEvent();
        RaiseLocalEvent(uid, ref disguise);
        return disguise.Uid;
    }

    /// <summary>
    ///     The name of a character in chat: someone with a hidden face and without a name on the card is just unknown.
    /// </summary>
    private string GetName(EntityUid uid)
    {
        // Someone who looks like another entity is named after it
        var attempt = new SeeIdentityAttemptEvent();
        RaiseLocalEvent(uid, attempt);

        if (GetDisguise(uid) == null
            && attempt.Cancelled
            && (!_idCard.TryFindIdCard(uid, out var card) || string.IsNullOrWhiteSpace(card.Comp.FullName)))
            return Loc.GetString("maid-examine-name-unknown");

        return _identity.GetEntityIdentity(uid);
    }

    /// <summary>
    ///     "None" writes only characters, in the plain White Dream look. Fancy adds the frame, Legacy and Fancy the icons.
    /// </summary>
    private void SendToChat(ICommonSession session, DetailedExamineType style, string name, List<string> lines)
    {
        var (color, nameSize) = style == DetailedExamineType.None ? ("#aeabc4", 10) : ("DarkGray", 11);
        var markup = lines
            .Select(line => $"[color={color}][font size=10]{line}[/font][/color]")
            .Prepend($"[color={color}][font size={nameSize}]{name}[/font][/color]");

        var plain = string.Join("\n", markup);
        var wrapped = plain;

        if (style == DetailedExamineType.Fancy)
        {
            var message = new FormattedMessage();
            message.PushTag(new MarkupNode("fancyborder", null, null));
            message.PushNewline();
            message.AddMarkupPermissive(plain);
            message.PushNewline();
            message.Pop();

            plain = message.ToString();
            wrapped = message.ToMarkup();
        }

        _chat.ChatMessageToOne(ChatChannel.Emotes, plain, wrapped, EntityUid.Invalid, false, session.Channel, recordReplay: false);
    }
}
