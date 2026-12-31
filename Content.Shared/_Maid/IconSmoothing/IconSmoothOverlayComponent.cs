namespace Content.Shared._Maid.IconSmoothing;

/// <summary>
/// Sprite layers drawn above the corners that icon smoothing adds on top of the prototype layers.
/// </summary>
[RegisterComponent]
public sealed partial class IconSmoothOverlayComponent : Component
{
    [DataField(required: true)]
    public List<PrototypeLayerData> Layers = new();
}
