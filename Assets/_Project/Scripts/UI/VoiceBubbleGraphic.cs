using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    // Geometry stays crisp at the nametag's distance-compensated scale.
    public sealed class VoiceBubbleGraphic : MaskableGraphic
    {
        [SerializeField] private Color m_visor = new(.035f, .105f, .17f);
        [SerializeField] private Color m_wave = new(.15f, .94f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 Point(float x, float y) => rect.center +
                new Vector2(x * rect.width / 44f, y * rect.height / 34f);
            void Vertex(float x, float y, Color tint) =>
                vh.AddVert(Point(x, y), tint, Vector2.zero);
            void Capsule(float x, float y, float w, float h, Color tint)
            {
                int start = vh.currentVertCount;
                float r = Mathf.Min(w, h) * .5f;
                Vertex(x, y, tint);
                for (int i = 0; i < 24; i++)
                {
                    float a = (i + .5f) * Mathf.PI / 12f;
                    float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                    Vertex(x + Mathf.Sign(dx) * (w * .5f - r) + dx * r,
                           y + Mathf.Sign(dy) * (h * .5f - r) + dy * r, tint);
                    vh.AddTriangle(start, start + 1 + (i + 1) % 24, start + 1 + i);
                }
            }
            Vertex(-8, -7, m_visor);
            Vertex(8, -7, m_visor);
            Vertex(0, -19, m_visor);
            vh.AddTriangle(0, 1, 2);
            Capsule(0, 3, 47, 31, m_visor);
            int tail = vh.currentVertCount;
            Vertex(-6, -8, color);
            Vertex(6, -8, color);
            Vertex(0, -17, color);
            vh.AddTriangle(tail, tail + 1, tail + 2);
            Capsule(0, 3, 44, 28, color);
            Capsule(0, 3, 40, 24, m_visor);
            for (int i = -2; i <= 2; i++)
                Capsule(i * 6, 3, 3.8f, 17 - 5 * Mathf.Abs(i), m_wave);
        }
    }
}
