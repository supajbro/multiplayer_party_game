using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    public sealed class DeliveryArrowGraphic : MaskableGraphic
    {
        [SerializeField] private Color m_outline = new(.025f, .08f, .13f, 1f);
        [SerializeField, Range(0f, .12f)] private float m_outlineWidth = .045f;
        [SerializeField] private Color m_shell = new(1f, .99f, .94f);
        [SerializeField, Range(0f, 6f)] private float m_beamHeight = 2.6f;
        [SerializeField, Range(0f, 1f)] private float m_beamOpacity = .95f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            float unit = rect.height / 100f;
            // Design coordinates are relative to the roof tip, in hundredths of pin height.
            Vector2 Point(float x, float y) => new(rect.center.x + x * unit, rect.yMin + y * unit);
            void Triangle(Vector2 a, Vector2 b, Vector2 c, Color tint)
            {
                int i = vh.currentVertCount;
                vh.AddVert(a, tint, Vector2.zero);
                vh.AddVert(b, tint, Vector2.zero);
                vh.AddVert(c, tint, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
            }
            // Fade across the column as well as up it, keeping a bright central streak.
            void BeamStrip(float x, Color tint, float opacity)
            {
                const int steps = 8;
                int start = vh.currentVertCount;
                float alpha = tint.a * opacity * m_beamOpacity;
                for (int step = 0; step <= steps; step++)
                {
                    float t = step / (float)steps;
                    tint.a = alpha * (1 - t);
                    int i = vh.currentVertCount;
                    vh.AddVert(Point(x, Mathf.Lerp(85, 100 + m_beamHeight * 100, t)), tint, Vector2.zero);
                    if (start == 0 || step == 0) continue;
                    int previous = i - steps - 1;
                    vh.AddTriangle(previous - 1, previous, i - 1);
                    vh.AddTriangle(i - 1, previous, i);
                }
            }
            void Disc(float radius, Color tint)
            {
                int center = vh.currentVertCount;
                vh.AddVert(Point(0, 60), tint, Vector2.zero);
                const int segments = 48;
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * 2 * Mathf.PI / segments;
                    vh.AddVert(Point(Mathf.Sin(angle) * radius, 60 + Mathf.Cos(angle) * radius), tint, Vector2.zero);
                    vh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % segments);
                }
            }
            void Pin(float inset, Color tint)
            {
                float r = 40 - inset;
                Disc(r, tint);
                Triangle(Point(-r * .75f, 60 - r * .66f), Point(r * .75f, 60 - r * .66f),
                    Point(0, inset * 1.5f), tint);
            }
            void Box(float left, float bottom, float right, float top, Color tint)
            {
                Triangle(Point(left,bottom), Point(left,top), Point(right,top), tint);
                Triangle(Point(left,bottom), Point(right,top), Point(right,bottom), tint);
            }

            BeamStrip(-32, color, 0);
            BeamStrip(-10, color, .9f);
            BeamStrip(-3, color, 1);
            BeamStrip(-2, m_shell, 1);
            BeamStrip(2, m_shell, 1);
            BeamStrip(3, color, 1);
            BeamStrip(10, color, .9f);
            BeamStrip(32, color, 0);
            float border = 100 * m_outlineWidth;
            Pin(0, m_outline);
            Pin(border, m_shell);
            Pin(border + 4, color);
            Disc(24, m_outline);
            Triangle(Point(-18, 61), Point(0, 77), Point(18, 61), m_shell);
            Box(-13, 47, 13, 62, m_shell);
            Box(-4, 46, 4, 58, m_outline);
        }
    }
}
