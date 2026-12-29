using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.UI
{
    public sealed class EmoteWheelView : MonoBehaviour
    {
        [SerializeField] private RectTransform m_wheel;
        [SerializeField] private EmoteWheelSector[] m_segments;
        [SerializeField] private RectTransform m_pointer;
        [SerializeField, Range(0, 1)] private float m_deadZone = .43f;
        public int Selected { get; private set; } = -1;

        public static int SelectSegment(Vector2 point, float inner, float outer)
        {
            float length = point.magnitude;
            if (length < inner || length > outer) return -1;
            float angle = Mathf.Repeat(Mathf.Atan2(point.x, point.y) * Mathf.Rad2Deg + 30f, 360f);
            return Mathf.FloorToInt(angle / 60f);
        }

        public void Present(EmoteDefinition[] definitions, Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_wheel, screenPoint, null, out Vector2 point);
            float radius = Mathf.Min(m_wheel.rect.width, m_wheel.rect.height) * .5f;
            int next = SelectSegment(point, radius * m_deadZone, radius);
            if (next >= 0 && (next >= m_segments.Length || definitions == null ||
                next >= definitions.Length || definitions[next] == null))
                next = -1;

            if (next == Selected) return;
            if (Selected >= 0) m_segments[Selected].SetFocused(false);
            Selected = next;
            m_pointer.gameObject.SetActive(next >= 0);
            if (next < 0) return;

            m_segments[next].SetFocused(true);
            m_pointer.localRotation = Quaternion.Euler(0, 0, -60f * next);
        }
    }
}
