using Content.Server.Speech.Components;
using Content.Shared.Cloning.Events;
using Content.Shared.StatusEffectNew;

namespace Content.Server._Maid.Speech;

[RegisterComponent]
public sealed partial class TimedStutterComponent : Component
{
    public StutteringAccentComponent? GrantedAccent;
}

public sealed class TimedStutterSystem : EntitySystem
{
    [Dependency] private readonly StatusEffectsSystem _effects = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TimedStutterComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<TimedStutterComponent, StatusEffectRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<StutteringAccentComponent, CloningEvent>(OnCloning);
    }

    private void OnApplied(Entity<TimedStutterComponent> effect, ref StatusEffectAppliedEvent args)
    {
        // A pre-existing accent can belong to a permanent character trait.
        if (!HasComp<StutteringAccentComponent>(args.Target))
            effect.Comp.GrantedAccent = AddComp<StutteringAccentComponent>(args.Target);
    }

    private void OnCloning(Entity<StutteringAccentComponent> original, ref CloningEvent args)
    {
        var componentName = Factory.GetRegistration(original.Comp.GetType()).Name;
        if (!args.Settings.Components.Contains(componentName) ||
            !_effects.TryEffectsWithComp<TimedStutterComponent>(original, out var activeEffects))
            return;

        foreach (var effect in activeEffects)
        {
            // A timed effect may be active on someone who already has a permanent accent.
            if (effect.Comp1.GrantedAccent != original.Comp)
                continue;

            RemComp<StutteringAccentComponent>(args.CloneUid);
            return;
        }
    }

    private void OnRemoved(Entity<TimedStutterComponent> effect, ref StatusEffectRemovedEvent args)
    {
        if (effect.Comp.GrantedAccent is { } granted &&
            TryComp<StutteringAccentComponent>(args.Target, out var current) && current == granted)
            RemComp<StutteringAccentComponent>(args.Target);
    }
}
