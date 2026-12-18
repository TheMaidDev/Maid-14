using System.Linq;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers.Implementations;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client._Maid.UserInterface;

internal static class TilePreviewExtensions
{
    // The engine retains the placement state and the index mapping for filtered results.
    public static void ToggleTilePreviews(this TileSpawningUIController controller, IUserInterfaceManager ui)
    {
        controller.ToggleWindow();
        var window = ui.WindowRoot.Children.OfType<TileSpawnWindow>().FirstOrDefault(w => w.IsOpen);
        if (window == null)
            return;

        // Leave room for the variant strip, the name and both placement buttons.
        window.MinWidth = 420;
        window.SetWidth = Math.Max(window.Width, window.MinWidth);
        ShowVariants(window.TileList);
        window.SearchBar.OnTextChanged += OnSearch;
        window.ClearButton.OnPressed += OnClear;
        window.OnClose += Detach;

        void OnSearch(LineEdit.LineEditEventArgs args) => ShowVariants(window.TileList);
        void OnClear(BaseButton.ButtonEventArgs args) => ShowVariants(window.TileList);
        void Detach()
        {
            window.SearchBar.OnTextChanged -= OnSearch;
            window.ClearButton.OnPressed -= OnClear;
            window.OnClose -= Detach;
        }
    }

    private static void ShowVariants(ItemList tiles)
    {
        foreach (var tile in tiles)
        {
            if (tile.Icon == null)
                continue;

            // An empty region draws the entire sheet, as in the November 2023 picker.
            tile.IconRegion = default;
            tile.IconScale = Math.Min(1f, 192f / tile.Icon.Width);
        }
    }
}
