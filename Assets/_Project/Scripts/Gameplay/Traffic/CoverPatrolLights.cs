using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    /// <summary>Flashes the staged light bars without running a traffic or police simulation.</summary>
    public sealed class CoverPatrolLights : MonoBehaviour
    {
        [SerializeField] private Renderer[] m_redLamps;
        [SerializeField] private Renderer[] m_blueLamps;
        [SerializeField, ColorUsage(false, true)] private Color m_red = new(5f, .04f, .01f);
        [SerializeField, ColorUsage(false, true)] private Color m_blue = new(.02f, .6f, 6f);
        [SerializeField, Min(.1f)] private float m_interval = .26f;
        [SerializeField] private bool m_blueFirst;

        private MaterialPropertyBlock m_block;
        private int m_phase = -1;

        private void Awake() => m_block = new MaterialPropertyBlock();

        private void Update()
        {
            int phase = Mathf.FloorToInt(Time.time / m_interval) % 2;
            if (phase == m_phase) return;
            m_phase = phase;
            bool blue = (phase == 0) == m_blueFirst;
            SetLamps(m_redLamps, m_red, !blue);
            SetLamps(m_blueLamps, m_blue, blue);
        }

        private void SetLamps(Renderer[] lamps, Color colour, bool lit)
        {
            foreach (var lamp in lamps)
            {
                lamp.GetPropertyBlock(m_block, 0);
                m_block.SetColor("_EmissionColor", lit ? colour : Color.black);
                m_block.SetColor("_BaseColor", lit ? colour : colour * .15f);
                lamp.SetPropertyBlock(m_block, 0);
            }
        }
    }
}
