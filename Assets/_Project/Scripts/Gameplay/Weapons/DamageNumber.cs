using CouchGuys.UI;
using TMPro;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed class DamageNumber : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_label;
        [SerializeField] private CanvasGroup m_group;
        [SerializeField] private Color m_normal = new(1f, .953f, .847f);
        [SerializeField] private Color m_finish = new(1f, .749f, .278f);
        [SerializeField] private Vector2 m_offset = new(112f, 62f);
        [SerializeField] private float m_spacing = 62f;
        [SerializeField, Min(.1f)] private float m_duration = .6f;
        [SerializeField, Min(0)] private float m_mergeWindow = .23f;
        [SerializeField] private float m_rise = 42f;
        [SerializeField] private float m_pop = 1.2f;
        [SerializeField] private float m_finishScale = 1.16f;

        public int Target { get; private set; }
        public float LastHit { get; private set; }
        private float m_total;
        private bool m_lethal;
        private Vector3 m_point;
        private Camera m_camera;
        private float m_stackOffset;

        public void Show(int id, Vector3 point, float damage, bool lethal, Camera camera, float now,
            System.Collections.Generic.List<DamageNumber> numbers)
        {
            bool merge = gameObject.activeSelf && Target == id && !m_lethal && now - LastHit <= m_mergeWindow;
            if (!gameObject.activeSelf || Target != id)
            {
                // Reserve a stable row for nearby blast victims. Don't reshuffle on every frame.
                Vector2 size = ((RectTransform)transform.parent).rect.size;
                Vector3 origin = camera.WorldToViewportPoint(point);
                float scale = GameSettings.Get(SettingKey.ReticleScale);
                float spacing = m_spacing * scale;
                float y = (origin.y - .5f) * size.y;
                float top = size.y * .5f - m_offset.y - m_rise - 40f * scale;
                float bottom = -size.y * .5f - m_offset.y + 40f * scale;
                float candidate = Mathf.Clamp(y, bottom, top);
                float direction = origin.y > .75f ? -1f : 1f;
                for (int attempt = 0; attempt < numbers.Count; attempt++)
                {
                    bool clear = true;
                    foreach (var other in numbers)
                    {
                        if (other == this || !other.gameObject.activeSelf) continue;
                        Vector3 p = camera.WorldToViewportPoint(other.m_point);
                        if (Mathf.Abs(origin.x - p.x) * size.x > 120f * scale) continue;
                        float otherY = (p.y - .5f) * size.y + other.m_stackOffset;
                        if (Mathf.Abs(candidate - otherY) >= spacing - .01f) continue;
                        candidate = otherY + direction * spacing;
                        if (candidate > top) { direction = -1f; candidate = y - spacing; }
                        clear = false;
                        break;
                    }
                    if (clear) break;
                }
                m_stackOffset = Mathf.Clamp(candidate, bottom, top) - y;
            }
            m_total = (merge ? m_total : 0f) + damage;
            m_lethal = lethal;
            Target = id;
            LastHit = now;
            m_point = point;
            m_camera = camera;
            m_label.color = lethal ? m_finish : m_normal;
            if (m_total < .5f) m_label.SetText("<1");
            else m_label.SetText("{0}", Mathf.Round(m_total));
            gameObject.SetActive(true);
            Present(now);
        }

        private void LateUpdate() => Present(Time.unscaledTime);

        private void Present(float now)
        {
            float t = (now - LastHit) / m_duration;
            if (t >= 1 || !m_camera || !GameSettings.Enabled(SettingKey.DamageNumbers))
            {
                gameObject.SetActive(false);
                return;
            }
            Vector3 p = m_camera.WorldToViewportPoint(m_point);
            if (p.z <= 0 || p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1)
            {
                m_group.alpha = 0;
                return;
            }
            bool still = GameSettings.ReducedMotion;
            float pop = still ? 1f : t < .1f ? Mathf.Lerp(.85f, m_pop, t * 10f)
                : Mathf.Lerp(m_pop, 1f, (t - .1f) / .15f);
            float scale = pop * (m_lethal ? m_finishScale : 1f) * GameSettings.Get(SettingKey.ReticleScale);
            RectTransform rect = m_label.rectTransform;
            Vector2 size = ((RectTransform)rect.parent).rect.size;
            Vector2 pos = new((p.x - .5f) * size.x, (p.y - .5f) * size.y);
            Vector2 limit = size * .5f - new Vector2(74, 32) * scale;
            pos.x += pos.x + m_offset.x > limit.x ? -m_offset.x : m_offset.x;
            pos.y += m_offset.y + (still ? 0 : m_rise * t) + m_stackOffset;
            rect.anchoredPosition = new(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
            rect.localScale = Vector3.one * scale;
            m_group.alpha = 1 - Mathf.SmoothStep(0, 1, (t - .6f) / .4f);
        }
    }
}
