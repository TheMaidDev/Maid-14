using System.Linq;
using Content.Shared._Maid.BloodCult;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._Maid.BloodCult;

[UsedImplicitly]
public sealed class CultRuneBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CultRuneWindow? _window;

    protected override void Open()
    {
        base.Open();
        if (_window is not null)
            return;

        _window = this.CreateWindow<CultRuneWindow>();
        _window.Title = Loc.GetString(UiKey switch
        {
            CultRuneUiKey.Draw => "maid-cult-rune-draw-menu",
            CultRuneUiKey.Construct => "maid-cult-construct-menu",
            CultRuneUiKey.Summon => "maid-cult-rune-summon-menu",
            _ => "maid-cult-rune-teleport-menu",
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _window = null;

        base.Dispose(disposing);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        switch (state)
        {
            case CultRuneDrawState draw:
                _window?.DrawOptions(draw.Options, message => SendMessage(message));
                break;
            case CultRuneTravelState travel:
                _window?.ChooseDestination(
                    travel.Destinations.Select(destination => (destination.Label, destination.Rune)),
                    destination => SendMessage(new CultRuneTravelMessage(destination)));
                break;
            case CultRuneSummonState summon:
                _window?.ChooseDestination(summon.Targets.Select(target => (target.Name, target.Entity)),
                    target => SendMessage(new CultRuneSummonMessage(target)));
                break;
        }
    }
}

public sealed class CultRuneWindow : DefaultWindow
{
    private readonly BoxContainer _choices = new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = 4,
    };

    public CultRuneWindow()
    {
        MinWidth = 340;
        MinHeight = 180;
        Contents.AddChild(new ScrollContainer
        {
            HScrollEnabled = false,
            VerticalExpand = true,
            Children = { _choices },
        });
    }

    /// <summary>
    /// Replaces the window contents with rune choices and asks for a label when any choice supports one.
    /// </summary>
    public void DrawOptions(List<CultRuneOption> options, Action<CultRuneDrawMessage> select)
    {
        _choices.RemoveAllChildren();
        var label = new LineEdit { PlaceHolder = Loc.GetString("maid-cult-rune-label") };
        if (options.Any(option => option.NeedsLabel))
            _choices.AddChild(label);

        foreach (var option in options)
        {
            var button = new Button { Text = option.Name, HorizontalExpand = true };
            button.OnPressed += _ =>
                select(new CultRuneDrawMessage(option.Rune, option.NeedsLabel ? label.Text : string.Empty));
            _choices.AddChild(button);
        }
    }

    /// <summary>
    /// Replaces the window contents with destination buttons that report the selected network entity.
    /// </summary>
    public void ChooseDestination(IEnumerable<(string Label, NetEntity Entity)> destinations, Action<NetEntity> select)
    {
        _choices.RemoveAllChildren();
        foreach (var destination in destinations)
        {
            var button = new Button { Text = destination.Label, HorizontalExpand = true };
            button.OnPressed += _ => select(destination.Entity);
            _choices.AddChild(button);
        }
    }
}
