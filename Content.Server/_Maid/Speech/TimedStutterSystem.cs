using Content.Server.Speech.Components;
using Content.Shared.StatusEffectNew;

namespace Content.Server._Maid.Speech;

[RegisterComponent]
public sealed partial class TimedStutterComponent : Component
{
    public StutteringAccentComponent? GrantedAccent;
}

public sealed class TimedStutterSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TimedStutterComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<TimedStutterComponent, StatusEffectRemovedEvent>(OnRemoved);
    }

    private void OnApplied(Entity<TimedStutterComponent> effect, ref StatusEffectAppliedEvent args)
    {
        // A pre-existing accent can belong to a permanent character trait.
        if (!HasComp<StutteringAccentComponent>(args.Target))
            effect.Comp.GrantedAccent = AddComp<StutteringAccentComponent>(args.Target);
    }

    private void OnRemoved(Entity<TimedStutterComponent> effect, ref StatusEffectRemovedEvent args)
    {
        if (effect.Comp.GrantedAccent is { } granted &&
            TryComp<StutteringAccentComponent>(args.Target, out var current) && current == granted)
            RemComp<StutteringAccentComponent>(args.Target);
    }
}
