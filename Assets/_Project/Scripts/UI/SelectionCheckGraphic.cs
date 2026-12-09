using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Small saved UI check, independent of font glyph coverage.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Couch Guys/UI/Selection Check Graphic")]
    public sealed class SelectionCheckGraphic : MaskableGraphic
    {
        [SerializeField, Range(.02f, .3f)] private float m_stroke = .13f;

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = GetPixelAdjustedRect();
            var a = new Vector2(rect.xMin + rect.width * .15f, rect.yMin + rect.height * .48f);
            var b = new Vector2(rect.xMin + rect.width * .39f, rect.yMin + rect.height * .25f);
            var c = new Vector2(rect.xMin + rect.width * .86f, rect.yMin + rect.height * .77f);
            float half = Mathf.Min(rect.width, rect.height) * m_stroke * .5f;
            Segment(vertices, a, b, half);
            Segment(vertices, b, c, half);
        }

        private void Segment(VertexHelper vertices, Vector2 start, Vector2 end, float half)
        {
            Vector2 direction = (end - start).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * half;
            int first = vertices.currentVertCount;
            vertices.AddVert(start - side, color, Vector2.zero);
            vertices.AddVert(start + side, color, Vector2.zero);
            vertices.AddVert(end + side, color, Vector2.zero);
            vertices.AddVert(end - side, color, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }
    }
}
