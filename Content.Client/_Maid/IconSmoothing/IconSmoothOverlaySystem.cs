using Content.Client._Shitcode.Heretic;
using Content.Shared._Maid.IconSmoothing;
using Robust.Client.GameObjects;

namespace Content.Client._Maid.IconSmoothing;

public sealed class IconSmoothOverlaySystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IconSmoothOverlayComponent, IconSmoothCornersInitializedEvent>(OnCornersInitialized);
    }

    private void OnCornersInitialized(Entity<IconSmoothOverlayComponent> ent, ref IconSmoothCornersInitializedEvent args)
    {
        foreach (var layer in ent.Comp.Layers)
        {
            _sprite.AddLayer(ent.Owner, layer, null);
        }
    }
}
