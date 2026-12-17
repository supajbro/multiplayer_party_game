using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>A simple downward arrow with a quiet contrast outline.</summary>
    public sealed class DeliveryArrowGraphic : MaskableGraphic
    {
        [SerializeField] private Color m_outline = new(.025f, .08f, .13f, 1f);
        [SerializeField, Range(0f, .2f)] private float m_outlineWidth = .055f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Arrow(vh, rect, m_outline);
            float inset = Mathf.Min(rect.width, rect.height) * m_outlineWidth;
            Arrow(vh, new Rect(rect.x + inset, rect.y + inset,
                rect.width - inset * 2, rect.height - inset * 2), color);
        }

        private static void Arrow(VertexHelper vh, Rect r, Color tint)
        {
            // The shaft joins a broad triangular head: an unmistakable downward arrow.
            float x = r.center.x, shoulder = r.yMin + r.height * .47f;
            Quad(vh, new Vector2(x - r.width * .21f, shoulder),
                new Vector2(x + r.width * .21f, r.yMax), tint);
            Triangle(vh, new Vector2(r.xMin, shoulder), new Vector2(x, r.yMin),
                new Vector2(r.xMax, shoulder), tint);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Color tint)
        {
            Triangle(vh, a, new Vector2(a.x, b.y), b, tint);
            Triangle(vh, a, b, new Vector2(b.x, a.y), tint);
        }

        private static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color tint)
        {
            int index = vh.currentVertCount;
            vh.AddVert(a, tint, Vector2.zero);
            vh.AddVert(b, tint, Vector2.zero);
            vh.AddVert(c, tint, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
        }
    }
}
