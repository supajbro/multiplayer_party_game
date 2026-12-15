using UnityEngine;

namespace CouchGuys.Gameplay.Healing
{
    /// <summary>Animates the saved healing glow renderers; no runtime hierarchy construction.</summary>
    public sealed class HealingGlow : MonoBehaviour
    {
        [SerializeField] private Renderer[] m_glows;
        [SerializeField] private Light m_shellLight;
        [SerializeField, ColorUsage(true, true)] private Color m_colour = new(.12f, 1f, .35f, 1f);
        [SerializeField, Min(0)] private float m_intensity = .7f;
        [SerializeField, Min(.01f)] private float m_fadeIn = .18f;
        [SerializeField, Min(0)] private float m_pulseSpeed = 1.1f;
        [SerializeField, Range(0, .5f)] private float m_pulseDepth = .12f;
        [SerializeField] private bool m_completion;
        [SerializeField, Min(.1f)] private float m_duration = .65f;
        [SerializeField, Min(0)] private float m_lightIntensity = 1.5f;
        [SerializeField, Range(0, 1)] private float m_groundIntensity = .45f;
        private float m_age;
        private MaterialPropertyBlock m_block;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private void OnEnable() { m_age = 0; Present(0); }
        private void Update() { m_age += Time.deltaTime; Present(m_age); }
        public void Present(float age)
        {
            float envelope = Mathf.SmoothStep(0, 1, age / m_fadeIn);
            if (m_completion) envelope *= 1 - Mathf.SmoothStep(0, 1, (age - .12f) / Mathf.Max(.01f, m_duration - .12f));
            float strength = envelope * (1 - m_pulseDepth + m_pulseDepth * Mathf.Sin(age * m_pulseSpeed * Mathf.PI * 2));
            m_block ??= new MaterialPropertyBlock();
            if (m_glows != null) for (int i = 0; i < m_glows.Length; i++)
            {
                m_block.SetColor(Tint, m_colour * (m_intensity * strength * (i == 1 ? m_groundIntensity : 1)));
                if (m_glows[i] != null) m_glows[i].SetPropertyBlock(m_block);
            }
            if (m_shellLight != null) { m_shellLight.color = m_colour; m_shellLight.intensity = m_lightIntensity * strength; }
        }
    }
}
