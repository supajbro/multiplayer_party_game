using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    public sealed class EmoteWheelSector : MonoBehaviour
    {
        [SerializeField] private Image m_face;
        [SerializeField] private Image m_pose;
        [SerializeField] private Sprite m_focusSprite;
        [SerializeField] private Color m_focusInk = new(.03f, .1f, .2f);
        [SerializeField, Range(1f, 1.1f)] private float m_focusScale = 1.035f;

        private Color m_ink;
        private Vector3 m_size;

        public void SetFocused(bool focused)
        {
            if (focused)
            {
                m_ink = m_pose.color;
                m_size = transform.localScale;
            }
            m_face.overrideSprite = focused ? m_focusSprite : null;
            m_pose.color = focused ? m_focusInk : m_ink;
            transform.localScale = focused ? m_size * m_focusScale : m_size;
        }
    }
}
