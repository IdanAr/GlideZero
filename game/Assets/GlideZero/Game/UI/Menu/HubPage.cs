using GlideZero.Game.Art;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>What a tab of the menu opens.</summary>
    public abstract class HubPage
    {
        protected HubPage(string name)
        {
            Root = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Root.AddToClassList("hub-page");
        }

        internal VisualElement Root { get; }

        /// <summary>The button that is selected when the page comes up.</summary>
        internal abstract Button Default { get; }

        /// <summary>The rider stands in the middle of it.</summary>
        internal virtual bool ShowsRider => false;

        /// <summary>The page comes up: what it says is read again.</summary>
        internal virtual void Refresh() { }

        /// <summary>One step back inside the page; false when there is none.</summary>
        internal virtual bool GoBack() => false;

        /// <summary>A card with a picture, words above and a name below.</summary>
        protected static (VisualElement picture, Label note, Label name) FillCard(Button card)
        {
            var picture = ScreenParts.Box(card, "card-picture");
            return (picture, ScreenParts.Text(picture, "", "card-note"), ScreenParts.Text(picture, "", "card-name"));
        }

        protected static void SetPicture(VisualElement part, ArtLibrary art, string id) => part.style.backgroundImage = art.Picture(id);

        /// <summary>Selects a button in place of the one the arrows would.</summary>
        internal static void Select(NavigationMoveEvent move, Button button)
        {
            button.focusController?.IgnoreEvent(move);
            move.StopPropagation();
            button.Focus();
        }
    }
}
