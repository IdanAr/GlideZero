using UnityEngine;
using UnityEngine.UIElements;

namespace Hoverboard.Game.UI
{
    /// <summary>Flat rays from behind the rider to past the corners of the screen.</summary>
    sealed class Sunburst : VisualElement
    {
        const int Rays = 14;
        static readonly Color Ray = new Color32(0x7E, 0x50, 0xD6, 0xFF);

        public Sunburst()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0f;
            style.overflow = Overflow.Hidden;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var size = contentRect.size;
            var middle = new Vector2(size.x * 0.52f, size.y * 0.5f);
            var reach = size.magnitude;
            var painter = context.painter2D;
            painter.fillColor = Ray;
            for (var i = 0; i < Rays; i++)
            {
                var from = (i + 0.25f) * 2f * Mathf.PI / Rays;
                var to = from + Mathf.PI / Rays;
                painter.BeginPath();
                painter.MoveTo(middle);
                painter.LineTo(middle + reach * new Vector2(Mathf.Cos(from), Mathf.Sin(from)));
                painter.LineTo(middle + reach * new Vector2(Mathf.Cos(to), Mathf.Sin(to)));
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
