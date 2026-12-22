using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    // One pooled UI mesh behind the digits. All coordinates are relative to the impact.
    public sealed class DamageImpactGraphic : MaskableGraphic
    {
        [SerializeField] private Color m_cyan = new(.35f, .86f, 1f);
        [SerializeField, Min(.01f)] private float m_flashTime = .075f;
        [SerializeField, Min(.01f)] private float m_sparkTime = .19f;
        [SerializeField, Min(.01f)] private float m_trailTime = .185f;
        [SerializeField, Min(1)] private float m_radius = 46f;
        [SerializeField, Range(2, 12)] private int m_sparks = 6;
        private float m_age, m_scale, m_trail;
        private Vector2 m_head;
        private Color m_accent;
        private bool m_finish, m_repeat, m_rail;

        public void Present(float age, Vector2 head, bool still, bool finish, bool repeat, bool rail,
            float scale, Color gold)
        {
            m_trail = m_trailTime * (rail ? 1.6f : 1f);
            enabled = !still && age < Mathf.Max(m_flashTime, Mathf.Max(m_sparkTime, m_trail));
            if (!enabled) return;
            m_head = head;
            m_age = age;
            m_scale = scale;
            m_accent = finish ? gold : m_cyan;
            m_finish = finish;
            m_repeat = repeat;
            m_rail = rail;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t = Mathf.Clamp01(m_age / m_trail);
            if (t < 1 && m_head.sqrMagnitude > 4)
            {
                Vector2 normal = Vector2.Perpendicular(m_head.normalized) * m_scale;
                float gap = Mathf.Min(m_head.magnitude * .4f, 26f * m_scale);
                Vector2 tip = (m_head - m_head.normalized * gap) * (m_repeat ? Mathf.Min(1, t * 1.5f) : 1);
                float opacity = 1 - t * t;
                Vector2 tail = tip * t * t * t;
                Vector2 bend = (tail + tip) * .5f - normal * (6 * opacity);
                if (m_rail) Stroke(mesh, tail, tip, 16, m_accent, .4f * opacity);
                Stroke(mesh, tail, bend, 5, m_accent, opacity, .6f);
                Stroke(mesh, bend, tip, 3, m_accent, opacity);
                Stroke(mesh, tail + 4 * normal, tip, 2, Color.white, opacity);
            }
            float flash = Mathf.Clamp01(1 - m_age / m_flashTime);
            if (flash > 0)
            {
                Vector2 ray = Vector2.up * (14 * flash * m_scale);
                Stroke(mesh, -ray, ray, 6 * flash, Color.white, flash);
                ray = Vector2.Perpendicular(ray);
                Stroke(mesh, -ray, ray, 6 * flash, Color.white, flash);
            }
            float life = Mathf.Clamp01(1 - m_age / m_sparkTime);
            if (life <= 0) return;
            int count = m_finish ? m_sparks + 4 : m_repeat ? 3 : m_sparks;
            for (int i = 0; i < count; i++)
            {
                float angle = .3f + i * Mathf.PI * 2 / count;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * m_scale;
                Vector2 start = dir * (5 + m_radius * (.72f + .14f * (i % 3)) * (1 - life * life * life));
                Stroke(mesh, start, start + dir * (18 * life), 4, i % 2 == 0 ? m_accent : Color.white, Mathf.Sqrt(life));
            }
        }

        private void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint, float alpha, float taper = .35f)
        {
            Vector2 n = Vector2.Perpendicular((b - a).normalized) * (.5f * width * m_scale);
            tint.a *= alpha;
            int i = mesh.currentVertCount;
            mesh.AddVert(a - n, tint, Vector2.zero);
            mesh.AddVert(a + n, tint, Vector2.zero);
            mesh.AddVert(b + n * taper, tint, Vector2.zero);
            mesh.AddVert(b - n * taper, tint, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
