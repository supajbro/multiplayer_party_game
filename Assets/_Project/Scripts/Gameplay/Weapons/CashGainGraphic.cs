using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    // A single canvas mesh for the tapered streak and four-point glints.
    public sealed class CashGainGraphic : MaskableGraphic
    {
        [SerializeField] private TMP_Text m_label;
        [SerializeField] private Vector2 m_origin = new(0, 137);
        [SerializeField, Min(.1f)] private float m_hold = .66f;
        [SerializeField, Min(.1f)] private float m_flight = .39f;
        [SerializeField, Min(0)] private float m_arc = 130f;
        [SerializeField, Min(0)] private float m_trailWidth = 30f;
        [SerializeField] private Color m_glint = new(1f, .96f, .72f);
        private long m_gain, m_queued;
        private int m_before, m_nextBefore;
        private float m_age, m_progress;
        private Vector2 m_end;
        private bool m_reduced;

        public void Collect(int before, int gain)
        {
            if (gain <= 0 || m_label == null) return;
            if (m_gain == 0)
            {
                gameObject.SetActive(true);
                Begin(before, gain);
            }
            else if (m_age < m_hold - .2f)
            {
                m_gain += gain;
                m_label.text = $"+${m_gain:N0}";
            }
            else
            {
                // Never change a number in flight or postpone its arrival indefinitely.
                if (m_queued == 0) m_nextBefore = before;
                m_queued += gain;
            }
        }

        private void Begin(int before, long gain)
        {
            m_age = 0f;
            m_gain = gain;
            m_before = before;
            m_label.text = $"+${gain:N0}";
            m_label.alpha = 0f;
        }

        public int Advance(int balance, float dt, RectTransform target, bool reduced)
        {
            if (m_gain == 0)
            {
                gameObject.SetActive(false);
                return balance;
            }
            m_age += Mathf.Max(0f, dt);
            m_reduced = reduced;
            m_progress = Mathf.Max(0f, (m_age - m_hold) / m_flight);
            if (m_progress >= 1f && m_queued > 0)
            {
                Begin(m_nextBefore, m_queued);
                m_queued = 0;
                m_progress = 0f;
            }
            if (m_progress >= 1f + (reduced ? 0f : .18f / m_flight))
            {
                gameObject.SetActive(false);
                return balance;
            }

            m_end = rectTransform.InverseTransformPoint(target.TransformPoint(target.rect.center));
            var label = m_label.rectTransform;
            float pop = Mathf.Clamp01(m_age / .2f);
            float size = 1f - .72f * Mathf.Pow(1f - pop, 4) + .14f * Mathf.Sin(pop * Mathf.PI);
            size *= (1f - .64f * m_progress * m_progress) * Mathf.Clamp01((1f - m_progress) / .08f);
            label.localScale = Vector3.one * (reduced ? 1f : Mathf.Max(.01f, size));
            label.anchoredPosition = reduced ? m_origin : Point(m_progress) -
                Vector2.up * (38f * Mathf.Pow(1f - pop, 3) + 12f * Mathf.Clamp01(1f - m_age / m_hold));
            m_label.alpha = reduced ? Mathf.Clamp01(m_age / .09f) * (1f - m_progress)
                : Mathf.Clamp01((1f - m_progress) / .08f);
            SetVerticesDirty();
            // Only the visible counter waits. Purchases and replicated state stay authoritative.
            return reduced || m_progress >= 1f ? balance : Mathf.Min(balance, m_before);
        }

        protected override void OnDisable()
        {
            m_gain = m_queued = 0;
            if (m_label != null) m_label.alpha = 0f;
            base.OnDisable();
        }

        private Vector2 Point(float t)
        {
            float p = Mathf.Pow(Mathf.Clamp01(t), 1.68f);
            return Vector2.Lerp(m_origin, m_end, p) + Vector2.up * (m_arc * Mathf.Sin(Mathf.PI * p));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (m_reduced || m_gain == 0) return;
            if (m_progress == 0f)
            {
                if (m_age > .56f) return;
                float halfWidth = m_label.preferredWidth * .5f;
                for (int i = 0; i < 6; i++)
                {
                    float t = (m_age - .028f * i) / .42f;
                    if (t <= 0 || t >= 1) continue;
                    float a = i * Mathf.PI / 3 + .25f;
                    var offset = new Vector2((halfWidth + 30 + 49 * t) * Mathf.Cos(a),
                        (55 + 38 * t) * Mathf.Sin(a));
                    Star(mesh, m_label.rectTransform.anchoredPosition + offset, (i % 2 == 0 ? 10 : 16) * Mathf.Sin(t * Mathf.PI));
                }
                return;
            }

            float tail = Mathf.Max(0f, m_progress - .31f);
            float head = Mathf.Min(.93f, m_progress);
            float fade = Mathf.Clamp01((1.07f - m_progress) / .14f);
            if (tail < head && fade > 0f)
            {
                for (int i = 0; i <= 24; i++)
                {
                    float f = i / 24f;
                    float u = Mathf.Lerp(tail, head, f);
                    var p = Point(u);
                    var normal = Vector2.Perpendicular(Point(u + .002f) - Point(u - .002f)).normalized;
                    var edge = normal * (m_trailWidth * .5f * f * Mathf.Clamp01((head - tail) / .31f));
                    Color tint = color;
                    tint.a *= f * fade;
                    int n = mesh.currentVertCount;
                    mesh.AddVert(p - edge, tint, Vector2.zero);
                    mesh.AddVert(p + edge, tint, Vector2.zero);
                    if (i == 0) continue;
                    mesh.AddTriangle(n - 2, n - 1, n);
                    mesh.AddTriangle(n, n - 1, n + 1);
                }
                for (int i = 1; i <= 4; i++)
                {
                    float f = i / 5f;
                    Star(mesh, Point(Mathf.Lerp(tail, head, f)) + Vector2.up * (i % 2 == 0 ? 24 : -24), 7 * f * fade);
                }
            }
            if (m_progress >= 1f)
            {
                float t = Mathf.Clamp01((m_progress - 1f) * m_flight / .18f);
                var offset = new Vector2(90 + 22 * t, 19);
                Star(mesh, m_end + offset, 12 * Mathf.Sin(t * Mathf.PI));
                Star(mesh, m_end - offset, 12 * Mathf.Sin(t * Mathf.PI));
            }
        }

        private void Star(VertexHelper mesh, Vector2 p, float radius)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(p, m_glint, Vector2.zero);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                mesh.AddVert(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? radius : radius * .27f),
                    m_glint, Vector2.zero);
                mesh.AddTriangle(n, n + 1 + (i + 1) % 8, n + 1 + i);
            }
        }
    }
}

