using CouchGuys.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Traffic
{
    public enum PolicePhase : byte { Clear, Dispatched, Pursuit, Searching }

    public sealed class WantedHud : MonoBehaviour
    {
        [SerializeField] private Graphic[] m_stars;
        [SerializeField] private TMP_Text m_status;
        [SerializeField] private GameObject m_statusBacking;
        [SerializeField] private AudioSource m_distantSiren;
        [SerializeField] private Color m_red = new(1f, .32f, .29f);
        [SerializeField] private Color m_blue = new(.22f, .78f, 1f);
        [SerializeField] private Color m_dim = new(.27f, .38f, .45f);
        [SerializeField] private Color m_clear = new(.54f, .90f, .65f);
        [SerializeField, Min(.1f)] private float m_flashInterval = .55f;
        [SerializeField, Min(.1f)] private float m_noticeDuration = 2f;
        private PolicePhase m_phase;
        private int m_level;
        private float m_hideAt;
        private bool m_flash;

        public void Present(PolicePhase phase, int level)
        {
            bool evaded = phase == PolicePhase.Clear && m_phase != PolicePhase.Clear;
            bool newDispatch = phase == PolicePhase.Dispatched && m_phase != phase;
            m_phase = phase;
            m_level = level;
            gameObject.SetActive(evaded || level > 0);
            if (!gameObject.activeSelf) return;
            m_hideAt = Time.unscaledTime + m_noticeDuration;
            m_status.text = phase switch
            {
                PolicePhase.Dispatched => "POLICE EN ROUTE",
                PolicePhase.Pursuit => "POLICE PURSUIT",
                PolicePhase.Searching => "SEARCHING",
                _ => "POLICE EVADED"
            };
            m_status.gameObject.SetActive(phase != PolicePhase.Pursuit);
            if (m_statusBacking != null) m_statusBacking.SetActive(m_status.gameObject.activeSelf);
            m_status.color = evaded ? m_clear : Color.white;
            if (phase == PolicePhase.Dispatched && Application.isPlaying && isActiveAndEnabled)
            {
                if (newDispatch) m_distantSiren.Play();
            }
            else m_distantSiren.Stop();
            Paint(false);
        }

        private void Update()
        {
            if (m_phase == PolicePhase.Clear && Time.unscaledTime >= m_hideAt) gameObject.SetActive(false);
            bool flash = m_phase == PolicePhase.Searching && !GameSettings.ReducedMotion &&
                Mathf.FloorToInt(Time.time / m_flashInterval) % 2 != 0;
            if (flash != m_flash) Paint(flash);
        }

        private void Paint(bool flash)
        {
            m_flash = flash;
            for (int i = 0; i < m_stars.Length; i++)
                m_stars[i].color = i >= m_level ? m_dim :
                    (i % 2 == 0) != flash ? m_red : m_blue;
        }
    }
}
