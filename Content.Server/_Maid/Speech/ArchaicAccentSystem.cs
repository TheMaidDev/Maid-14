using Content.Server.Speech.EntitySystems;
using Content.Shared.Speech;

namespace Content.Server._Maid.Speech;

[RegisterComponent, Access(typeof(ArchaicAccentSystem))]
public sealed partial class ArchaicAccentComponent : Component
{
}

public sealed class ArchaicAccentSystem : EntitySystem
{
    [Dependency] private readonly ReplacementAccentSystem _replacement = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ArchaicAccentComponent, AccentGetEvent>(OnAccent);
    }

    private void OnAccent(EntityUid uid, ArchaicAccentComponent component, AccentGetEvent args)
    {
        args.Message = _replacement.ApplyReplacements(args.Message, "archaic");
    }
}
