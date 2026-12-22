using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed class DeliveryTimerHudView : MonoBehaviour
    {
        [SerializeField] private Image m_fill;
        [SerializeField] private TMP_Text m_countdown;
        [SerializeField] private TMP_Text m_identifier;
        [SerializeField] private RectTransform m_pointer;
        [SerializeField] private RectTransform m_house;
        [SerializeField] private Vector2 m_edgePadding = new(44f, 46f);
        [SerializeField] private float m_bottomClearance = 240f;
        [SerializeField] private float m_topClearance = 120f;
        [SerializeField] private float m_rearRowHeight = 176f;
        private int m_lastSecond = -1;
        public int DeliveryId { get; private set; }

        public void Bind(int id, string label)
        {
            DeliveryId = id;
            m_identifier.text = label;
        }

        public void ShowIdentifier(bool show)
        {
            m_identifier.gameObject.SetActive(show);
            m_house.gameObject.SetActive(!show);
        }

        // Work in canvas units so the same safe margins apply at every CanvasScaler resolution.
        public void Place(Vector3 viewport, List<Rect> occupied, float gap)
        {
            var rect = (RectTransform)transform;
            Vector2 size = rect.rect.size;
            Vector2 canvas = ((RectTransform)rect.parent).rect.size;
            if (canvas.x <= size.x + 2 * m_edgePadding.x || canvas.y <= size.y + 2 * m_edgePadding.y) return;
            Vector2 half = size * .5f;
            Vector2 limit = canvas * .5f - half - m_edgePadding;
            Vector2 direction = (Vector2)viewport - Vector2.one * .5f;
            if (viewport.z <= 0f)
            {
                // Perspective projection mirrors X behind the camera. Directly behind points down.
                direction = new Vector2(-direction.x, -.5f);
            }
            Vector2 desired = Vector2.Scale(direction, canvas);
            bool outside = viewport.z <= 0f || Mathf.Abs(desired.x) > limit.x || Mathf.Abs(desired.y) > limit.y;
            if (outside)
            {
                float scale = Mathf.Max(Mathf.Abs(desired.x) / limit.x, Mathf.Abs(desired.y) / limit.y);
                desired /= scale;
            }
            else desired.y += half.y + m_pointer.rect.height;

            bool horizontalEdge = outside && Mathf.Abs(desired.x) < limit.x - .1f;
            Vector2 side = Vector2.down;
            if (outside)
                side = horizontalEdge ? new Vector2(0, Mathf.Sign(desired.y)) : new Vector2(Mathf.Sign(desired.x), 0);

            // Reserve the corners for the map, status bars and wanted display.
            float bottom = -canvas.y * .5f + m_bottomClearance + half.y;
            float top = canvas.y * .5f - m_topClearance - half.y;
            if (horizontalEdge)
            {
                float rowLimit = limit.x - m_bottomClearance;
                desired.x = Mathf.Clamp(desired.x, -rowLimit, rowLimit);
                if (side.y < 0) desired.y = -canvas.y * .5f + m_rearRowHeight;
            }
            else
            {
                // Leave space for the temporary balance and pursuit messages on the right.
                if (desired.x > limit.x - 240f) top = Mathf.Min(top, canvas.y * .5f - 244f);
                desired.y = Mathf.Clamp(desired.y, bottom, top);
            }

            float stride = (horizontalEdge ? size.x : size.y) + gap + m_pointer.rect.height;
            Vector2 position = desired;
            bool placed = false;
            for (int step = 0; step <= occupied.Count * 2; step++)
            {
                int offset = (step + 1) / 2 * (step % 2 == 0 ? 1 : -1);
                Vector2 candidate = desired + (horizontalEdge ? Vector2.right : Vector2.up) * (offset * stride);
                if (horizontalEdge ? Mathf.Abs(candidate.x) > limit.x - m_bottomClearance :
                    candidate.y < bottom || candidate.y > top) continue;
                if (Overlaps(candidate, size, occupied, gap)) continue;
                position = candidate;
                placed = true;
                break;
            }
            // A busy edge can run out of free slots. Use a second row within the safe area.
            if (!placed)
            {
                for (float y = top; y >= bottom && !placed; y -= size.y + gap)
                {
                    for (float x = -limit.x; x <= limit.x; x += size.x + gap)
                    {
                        Vector2 candidate = new(x, y);
                        if (Overlaps(candidate, size, occupied, gap)) continue;
                        position = candidate;
                        placed = true;
                        break;
                    }
                }
            }
            rect.anchoredPosition = position;
            occupied.Add(new Rect(position - half, size));
            m_pointer.anchoredPosition = Vector2.Scale(side, half - Vector2.one);
            m_pointer.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.down, side));
        }

        private static bool Overlaps(Vector2 centre, Vector2 size, List<Rect> occupied, float gap)
        {
            foreach (Rect previous in occupied)
            {
                Vector2 delta = previous.center - centre;
                if (Mathf.Abs(delta.x) < size.x + gap && Mathf.Abs(delta.y) < size.y + gap) return true;
            }
            return false;
        }

        public void Present(PlayerWeaponHudView style, float remaining, float duration, bool carrying)
        {
            int second = Mathf.Max(0, Mathf.CeilToInt(remaining));
            bool reset = m_lastSecond < 0;
            if (m_lastSecond != second)
            {
                m_countdown.text = $"{second / 60:00}:{second % 60:00}";
                m_lastSecond = second;
            }
            style.PresentDeliveryTimer(duration > 0f ? remaining / duration : 0f, reset,
                m_fill != null && m_fill.isActiveAndEnabled ? m_fill : null, m_countdown);
            m_identifier.color = carrying ? new Color(1f, 0.7f, 0.08f) : new Color(0.4f, 0.95f, 1f);
        }
    }
}
