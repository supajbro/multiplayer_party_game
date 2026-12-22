using System.Collections.Generic;
using CouchGuys.UI;
using TMPro;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed class DamageNumber : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_label;
        [SerializeField] private CanvasGroup m_group;
        [SerializeField] private DamageImpactGraphic m_impact;
        [SerializeField] private Color m_normal = new(1f, .953f, .847f);
        [SerializeField] private Color m_finish = new(1f, .749f, .278f);
        [SerializeField] private Vector2 m_offset = new(108f, 100f);
        [SerializeField, Min(1)] private float m_spacing = 62f;
        [SerializeField, Min(.1f)] private float m_duration = .68f;
        [SerializeField, Min(0)] private float m_mergeWindow = .23f;
        [SerializeField, Min(.01f)] private float m_launchTime = .19f;
        [SerializeField, Min(.01f)] private float m_peakTime = .31f;
        [SerializeField, Min(.01f)] private float m_popTime = .085f;
        [SerializeField] private float m_drop = 24f;
        [SerializeField] private float m_tilt = 11f;
        [SerializeField] private float m_pop = 1.22f;
        [SerializeField] private float m_finishScale = 1.16f;
        [SerializeField] private float m_finishHang = .12f;
        [SerializeField] private float m_shotgunScale = 1.14f;
        [SerializeField] private float m_batReach = 1.35f;
        [SerializeField] private float m_batLift = 1.32f;

        public int Target { get; private set; }
        public float LastHit { get; private set; }
        private float m_total, m_started, m_side, m_weight;
        private bool m_lethal, m_repeat, m_rail;
        private Vector3 m_point;
        private Vector2 m_destination;
        private Vector2 m_followOffset;
        private Camera m_camera;

        public void Show(int id, Vector3 point, float damage, bool lethal, Camera camera, float now,
            List<DamageNumber> numbers, PlayerWeaponType weapon)
        {
            bool merge = gameObject.activeSelf && Target == id && !m_lethal && now - LastHit <= m_mergeWindow;
            m_total = (merge ? m_total : 0f) + damage;
            m_repeat = merge && !lethal;
            m_lethal = lethal;
            m_rail = weapon == PlayerWeaponType.GnomeRailgun;
            Target = id;
            Vector3 p = camera.WorldToViewportPoint(point);
            Vector2 size = ((RectTransform)transform.parent).rect.size;
            // Keep a burst total continuous while the new sparks start at the latest contact.
            if (m_repeat)
            {
                Vector2 shift = Vector2.Scale(camera.WorldToViewportPoint(m_point) - p, size);
                float remaining = 1 - Ease((now - LastHit) / m_launchTime);
                m_followOffset = Vector2.ClampMagnitude(shift + m_followOffset * remaining, m_offset.magnitude);
            }
            else m_followOffset = Vector2.zero;
            LastHit = now;
            m_point = point;
            m_camera = camera;
            if (!m_repeat)
            {
                m_started = now;
                m_weight = (lethal ? m_finishScale : 1f) * (weapon == PlayerWeaponType.Shotgun ? m_shotgunScale : 1f);
                Vector2 origin = Vector2.Scale((Vector2)p - Vector2.one * .5f, size);
                // The authored bat sweep travels from the player's right to left.
                m_side = weapon == PlayerWeaponType.BaseballBat || p.x < .49f ? -1 : 1;
                float reach = weapon == PlayerWeaponType.BaseballBat ? m_batReach : 1f;
                float scale = GameSettings.Get(SettingKey.ReticleScale);
                Vector2 limit = size * .5f - new Vector2(76, 36) * (scale * m_weight);
                if (Mathf.Abs(origin.x + m_side * m_offset.x * reach) > limit.x) m_side *= -1;
                float lift = weapon == PlayerWeaponType.BaseballBat ? m_batLift : 1f;
                m_destination = new Vector2(m_side * m_offset.x * reach, m_offset.y * lift) * m_weight;
                Vector2 desired = origin + m_destination;
                desired.x = Mathf.Clamp(desired.x, -limit.x, limit.x);
                desired.y = Mathf.Clamp(desired.y, -limit.y + m_drop, limit.y);
                m_destination = ReservePosition(desired, limit, size, numbers, scale) - origin;
            }
            m_label.color = lethal ? m_finish : m_normal;
            if (m_total < .5f) m_label.SetText("<1");
            else m_label.SetText("{0}", Mathf.Round(m_total));
            gameObject.SetActive(true);
            Present(now);
        }

        // Check the intended resting positions, even while the other labels are still launching.
        private Vector2 ReservePosition(Vector2 desired, Vector2 limit, Vector2 size, List<DamageNumber> numbers, float scale)
        {
            float step = m_spacing * scale;
            if (desired.y > limit.y - step) step = -step;
            for (int i = 0; i <= numbers.Count * 2; i++)
            {
                Vector2 candidate = desired;
                candidate.y += (i % 2 == 0 ? -i / 2 : (i + 1) / 2) * step;
                if (candidate.y > limit.y || candidate.y < -limit.y + m_drop) continue;
                bool clear = true;
                foreach (var other in numbers)
                {
                    if (other == this || !other.gameObject.activeSelf) continue;
                    Vector2 p = m_camera.WorldToViewportPoint(other.m_point);
                    Vector2 gap = candidate - Vector2.Scale(p - Vector2.one * .5f, size) - other.m_destination;
                    if (Mathf.Abs(gap.x) < 120 * scale && Mathf.Abs(gap.y) < Mathf.Abs(step) - .01f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) return candidate;
            }
            return desired;
        }

        private void LateUpdate() => Present(Time.unscaledTime);

        private static float Ease(float t)
        {
            float remaining = 1 - Mathf.Clamp01(t);
            return 1 - remaining * remaining * remaining;
        }

        private void Present(float now)
        {
            float age = now - LastHit;
            float duration = m_duration + (m_lethal ? m_finishHang : 0);
            if (age >= duration || !m_camera || !GameSettings.Enabled(SettingKey.DamageNumbers))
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
            var root = (RectTransform)transform;
            Vector2 size = ((RectTransform)root.parent).rect.size;
            Vector2 origin = Vector2.Scale((Vector2)p - Vector2.one * .5f, size);
            root.anchoredPosition = origin;
            bool still = GameSettings.ReducedMotion;
            float elapsed = now - m_started;
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(duration * .68f, duration, age));
            Vector2 offset = m_destination;
            float pop = 1, tilt = 0;
            if (!still)
            {
                float lift = Mathf.Clamp01(elapsed / m_peakTime);
                float fall = Mathf.InverseLerp(m_peakTime, duration, age);
                offset.x *= .8f * Ease(elapsed / m_launchTime) + .2f * lift;
                offset.y *= lift * (2 - lift);
                offset.y -= m_drop * fall * fall;
                offset += m_followOffset * (1 - Ease(age / m_launchTime));
                float pulse = age / m_popTime;
                pop = pulse < 1 ? Mathf.Lerp(m_repeat ? 1 : .16f, m_pop, pulse)
                    : Mathf.Lerp(m_pop, 1, Ease(pulse - 1));
                pop *= 1 - fade * .25f;
                tilt = m_side * m_tilt * (1 - Ease(elapsed / m_launchTime) - .3f * fall);
            }
            float scale = GameSettings.Get(SettingKey.ReticleScale);
            float labelScale = scale * pop * m_weight;
            Vector2 limit = size * .5f - new Vector2(65, 32) * labelScale;
            offset.x = Mathf.Clamp(origin.x + offset.x, -limit.x, limit.x) - origin.x;
            offset.y = Mathf.Clamp(origin.y + offset.y, -limit.y, limit.y) - origin.y;
            RectTransform label = m_label.rectTransform;
            label.anchoredPosition = offset;
            label.localScale = Vector3.one * labelScale;
            label.localRotation = Quaternion.Euler(0, 0, tilt);
            m_group.alpha = 1 - fade;
            m_impact.Present(age, offset, still, m_lethal, m_repeat, m_rail, scale, m_finish);
        }
    }
}
