using System;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>The pieces the screens are put together from. Theme.uss says how each class looks.</summary>
    static class ScreenParts
    {
        public static VisualElement Box(VisualElement parent, params string[] classes) =>
            Add(parent, new VisualElement { pickingMode = PickingMode.Ignore }, classes);

        public static Label Text(VisualElement parent, string text, params string[] classes) =>
            Add(parent, new Label(text) { pickingMode = PickingMode.Ignore }, classes);

        /// <summary>Pointing at a button selects it, so there is only ever one highlight.</summary>
        public static Button Button(VisualElement parent, string text, Action pressed, params string[] classes)
        {
            var button = Add(parent, new Button(pressed) { text = text }, classes);
            button.AddToClassList("button");
            // Not on enter, which a mouse at rest also causes when a screen comes up under it.
            button.RegisterCallback<PointerMoveEvent>(moved =>
            {
                if (moved.deltaPosition != UnityEngine.Vector3.zero) button.Focus();
            });
            return button;
        }

        /// <summary>Neither it nor anything around it is switched off.</summary>
        public static bool IsShown(VisualElement part)
        {
            for (var at = part; at != null; at = at.parent)
                if (at.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        static T Add<T>(VisualElement parent, T part, string[] classes) where T : VisualElement
        {
            foreach (var name in classes) part.AddToClassList(name);
            parent.Add(part);
            return part;
        }
    }
}
