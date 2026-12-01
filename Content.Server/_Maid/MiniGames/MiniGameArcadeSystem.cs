using Content.Shared._Maid.MiniGames;
using Content.Shared._Maid.Mood;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Timing;

namespace Content.Server._Maid.MiniGames;

/// <summary>
/// Arcade cabinet over the minigames (<see cref="MiniGameArcadeComponent"/>): needs power, lets the player pick one of
/// the offered games and rewards a win with a message and a mood boost. Independent of the hacking layer.
/// </summary>
public sealed class MiniGameArcadeSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MiniGameSystem _miniGames = default!;
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiniGameArcadeComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<MiniGameArcadeComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<MiniGameArcadeComponent, MiniGameStartAttemptEvent>(OnStartAttempt);
        SubscribeLocalEvent<MiniGameArcadeComponent, MiniGameWonEvent>(OnWon);
    }

    private void OnActivate(Entity<MiniGameArcadeComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !TryComp<MiniGameComponent>(ent, out var game))
            return;

        args.Handled = true;
        _miniGames.TryStart((ent, game), args.User);
    }

    private void OnGetVerbs(Entity<MiniGameArcadeComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || !args.CanComplexInteract || !TryComp<MiniGameComponent>(ent, out var game))
            return;

        var user = args.User;
        var priority = ent.Comp.Games.Count;
        foreach (var type in ent.Comp.Games)
        {
            var chosen = type;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("minigame-arcade-play", ("game", Loc.GetString($"minigame-arcade-game-{type.ToString().ToLowerInvariant()}"))),
                Priority = priority--,
                Act = () => Play(ent, game, chosen, user),
            });
        }
    }

    /// <summary>Switches the cabinet to <paramref name="type"/> (dropping an unfinished board of another game) and opens it.</summary>
    private void Play(Entity<MiniGameArcadeComponent> ent, MiniGameComponent game, MiniGameType type, EntityUid user)
    {
        if (!ent.Comp.Games.Contains(type))
            return;

        if (game.Game != type)
        {
            // Not while somebody else is mid-game on the other one.
            if (game.Size > 0 && game.EndTime > _timing.CurTime && !game.LockedOut)
            {
                _popup.PopupEntity(Loc.GetString("minigame-arcade-busy"), ent, user);
                return;
            }

            _miniGames.CloseAndReset((ent, game));
            game.Game = type;
        }

        _miniGames.TryStart((ent, game), user);
    }

    private void OnStartAttempt(Entity<MiniGameArcadeComponent> ent, ref MiniGameStartAttemptEvent args)
    {
        if (!_power.IsPowered(ent.Owner))
            args.Cancelled = true;
    }

    private void OnWon(Entity<MiniGameArcadeComponent> ent, ref MiniGameWonEvent args)
    {
        _popup.PopupEntity(Loc.GetString("minigame-arcade-win"), ent, args.Winner);
        if (ent.Comp.WinMood is { } mood)
            RaiseLocalEvent(args.Winner, new MoodEffectEvent(mood));
    }
}
