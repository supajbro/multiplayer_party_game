using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Animates the saved stamina fill and badge without creating UI objects.</summary>
    public sealed class StaminaHudVisual : MonoBehaviour
    {
        [Header("Holder and normalized artwork layout")]
        [SerializeField] private Image m_holder;
        [SerializeField] private RectTransform m_holderRect;
        [Tooltip("Scales the complete housing, fill and badge together relative to the panel fit.")]
        [SerializeField, Min(0.1f)] private float m_artworkScale = 1f;
        [SerializeField] private Image m_energy;
        [Tooltip("Normalized artwork coordinates: left, bottom, right, top.")]
        [SerializeField] private Vector4 m_energyWindow = new(0.19f, 0.22f, 0.915f, 0.535f);
        [SerializeField] private Image m_lightningIcon;
        [SerializeField] private Outline m_lightningGlow;
        [SerializeField] private Vector4 m_lightningWindow = new(0.055f, 0.205f, 0.127f, 0.535f);
        [Header("Energy")]
        [SerializeField] private Material m_energyMaterial;
        [SerializeField] private float m_waveSpeed = 0.35f;
        [SerializeField, Min(0f)] private float m_waveFrequency = 2f;
        [SerializeField, Range(0f, 0.4f)] private float m_waveAmplitude = 0.12f;
        [SerializeField, Min(0f)] private float m_glowIntensity = 0.3f;
        [SerializeField, Min(1f)] private float m_fillFeatherPixels = 1.5f;
        [Tooltip("Recovery response in seconds. Stamina consumption is always immediate.")]
        [SerializeField, Min(0f)] private float m_fillSmoothTime = 0.08f;
        [SerializeField] private Color m_cyan = new(0f, 0.88f, 1f, 1f);
        [SerializeField] private Color m_orange = new(1f, 0.65f, 0.025f, 1f);
        [SerializeField, Range(0f, 1f)] private float m_lowThreshold = 0.25f;
        [SerializeField, Range(0.001f, 0.1f)] private float m_colourBlendWidth = 0.02f;

        private static readonly int Fill = Shader.PropertyToID("_Fill");
        private static readonly int Wave = Shader.PropertyToID("_Wave");
        private static readonly int Glow = Shader.PropertyToID("_Glow");
        private static readonly int Aspect = Shader.PropertyToID("_Aspect");
        private static readonly int FillFeather = Shader.PropertyToID("_FillFeather");
        private Material m_instance;
        private float m_value = 1f;
        private float m_displayValue = 1f;
        private bool m_hasValue;
        public float NormalizedValue => m_value;
        public float DisplayedValue => m_displayValue;

        private void OnEnable()
        {
            EnsureMaterial();
            ApplyLayout();
            m_hasValue = false;
            Present();
        }

        private void EnsureMaterial()
        {
            if (m_energy != null && m_energyMaterial != null && m_instance == null)
            {
                m_instance = new Material(m_energyMaterial) { name = "Stamina Energy (HUD Instance)" };
                m_energy.material = m_instance;
            }
        }

        public void SetValue(float value)
        {
            EnsureMaterial();
            m_value = Mathf.Clamp01(value);
            if (!m_hasValue || m_value <= m_displayValue || m_fillSmoothTime <= 0f)
            {
                m_displayValue = m_value;
                Present();
            }
            m_hasValue = true;
        }

        private void LateUpdate() => AdvancePresentation(Time.unscaledDeltaTime);

        private void AdvancePresentation(float deltaTime)
        {
            // Exponential response is independent of frame rate and shared by both displays.
            float blend = m_fillSmoothTime > 0f ? 1f - Mathf.Exp(-deltaTime / m_fillSmoothTime) : 1f;
            m_displayValue = Mathf.Lerp(m_displayValue, m_value, blend);
            if (Mathf.Abs(m_displayValue - m_value) < 0.0001f) m_displayValue = m_value;
            Present();
        }

        private void Present()
        {
            Color colour = Color.Lerp(m_orange, m_cyan, Blend(m_lowThreshold));
            if (m_lightningIcon != null) m_lightningIcon.color = colour;
            if (m_lightningGlow != null)
                m_lightningGlow.effectColor = new Color(colour.r, colour.g, colour.b, colour.a * 0.3f);
            if (m_energy != null)
            {
                m_energy.color = colour;
                // Full-width geometry keeps the rounded track and energy texture stable as it drains.
                m_energy.enabled = m_displayValue > 0f;
                if (m_instance != null)
                {
                    Configure(m_instance);
                    Material rendered = m_energy.materialForRendering;
                    if (rendered != m_instance) Configure(rendered);
                }
            }
        }

        private float Blend(float threshold) => Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(threshold, threshold + Mathf.Max(0.001f, m_colourBlendWidth), m_displayValue));

        private void Configure(Material material)
        {
            material.SetFloat(Fill, m_displayValue);
            material.SetVector(Wave, new Vector4(m_waveSpeed, m_waveFrequency, m_waveAmplitude, 0f));
            material.SetFloat(Glow, m_glowIntensity);
            material.SetFloat(FillFeather, m_fillFeatherPixels);
            Rect rect = m_energy.rectTransform.rect;
            material.SetFloat(Aspect, rect.width / Mathf.Max(0.001f, rect.height));
        }

        private void OnRectTransformDimensionsChange() => ApplyLayout();

        [ContextMenu("Apply Stamina Layout")]
        private void ApplyLayout()
        {
            if (m_holderRect == null || m_holder == null || m_holder.sprite == null) return;
            Rect parent = ((RectTransform)transform).rect;
            Rect sprite = m_holder.sprite.rect;
            float scale = Mathf.Min(parent.width / sprite.width, parent.height / sprite.height) * m_artworkScale;
            m_holderRect.anchorMin = m_holderRect.anchorMax = new Vector2(0.5f, 0.5f);
            m_holderRect.sizeDelta = sprite.size * scale;
            m_holderRect.anchoredPosition = Vector2.zero;
            if (m_energy != null)
                Place(m_energy.rectTransform, new Vector2(m_energyWindow.x, m_energyWindow.y),
                    new Vector2(m_energyWindow.z, m_energyWindow.w));
            if (m_lightningIcon != null)
                Place(m_lightningIcon.rectTransform, new Vector2(m_lightningWindow.x, m_lightningWindow.y),
                    new Vector2(m_lightningWindow.z, m_lightningWindow.w));
        }

        private static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (m_instance == null) return;
            if (m_energy != null) m_energy.material = m_energyMaterial;
            if (Application.isPlaying) Destroy(m_instance);
            else DestroyImmediate(m_instance);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplyLayout();
            if (Application.isPlaying) Present();
        }
#endif
    }
}
