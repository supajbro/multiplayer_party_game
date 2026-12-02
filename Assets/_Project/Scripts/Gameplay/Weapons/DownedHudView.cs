using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Presents downed state using the saved, Inspector-editable HUD hierarchy.</summary>
    [DisallowMultipleComponent]
    public sealed class DownedHudView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup m_visibility;
        [SerializeField] private RectTransform m_motionRoot;
        [SerializeField] private Text m_countdown;
        [SerializeField] private Text m_guidance;
        [SerializeField] private Image m_progress;
        [SerializeField] private Image m_pulseAccent;
        [Header("Copy")]
        [SerializeField] private string m_countdownFormat = "Back at the depot in {0}s";
        [SerializeField] private string m_returningText = "Returning to the depot…";
        [SerializeField] private string m_reviveHint = "A teammate can revive you";
        [SerializeField] private string m_revivingText = "Revive in progress";
        [SerializeField] private string m_revivingHint = "Respawn countdown paused";
        [SerializeField] private string m_waitHint = "Hang tight. We'll get you rolling again.";
        [Header("Transitions (unscaled time)")]
        [SerializeField, Min(0.01f)] private float m_fadeDuration = 0.22f;
        [SerializeField, Min(0f)] private float m_urgentSeconds = 5f;
        [SerializeField, Min(0f)] private float m_pulseFrequency = 0.85f;
        [SerializeField, Min(0f)] private float m_urgentPulseFrequency = 1.8f;
        [SerializeField, Range(0f, 0.05f)] private float m_pulseScale = 0.008f;
        [SerializeField, Range(0f, 0.05f)] private float m_urgentPulseScale = 0.018f;
        [SerializeField] private Color m_accentColour = new(1f, 0.62f, 0.22f, 1f);
        [SerializeField] private Color m_urgentColour = new(1f, 0.35f, 0.18f, 1f);
        private Vector3 m_restScale;
        private float m_phase, m_urgency;
        private bool m_initialized;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (m_initialized) return;
            m_initialized = true;
            m_restScale = m_motionRoot.localScale;
            m_visibility.alpha = 0f;
            m_visibility.interactable = false;
            m_visibility.blocksRaycasts = false;
        }

        public void Present(bool downed, float remaining, float duration, bool canBeRevived,
            bool beingRevived, float deltaTime)
        {
            Initialize();
            float dt = Mathf.Max(0f, deltaTime);
            m_visibility.alpha = Mathf.MoveTowards(m_visibility.alpha, downed ? 1f : 0f,
                dt / Mathf.Max(0.01f, m_fadeDuration));
            if (!downed && m_visibility.alpha <= 0f)
            {
                m_phase = m_urgency = 0f;
                m_motionRoot.localScale = m_restScale;
                return;
            }

            remaining = Mathf.Max(0f, remaining);
            bool urgent = downed && remaining <= m_urgentSeconds;
            m_urgency = Mathf.MoveTowards(m_urgency, urgent ? 1f : 0f, dt / 0.3f);
            m_phase = Mathf.Repeat(m_phase + dt * Mathf.Lerp(m_pulseFrequency, m_urgentPulseFrequency, m_urgency), 1f);
            float pulse = 0.5f - 0.5f * Mathf.Cos(m_phase * Mathf.PI * 2f);
            float amplitude = Mathf.Lerp(m_pulseScale, m_urgentPulseScale, m_urgency);
            // Keep text legible: a gentle scale breath and accent pulse, with no flashing text.
            m_motionRoot.localScale = m_restScale * (1f + pulse * amplitude);
            Color accent = Color.Lerp(m_accentColour, m_urgentColour, m_urgency);
            m_progress.color = accent;
            accent.a *= Mathf.Lerp(Mathf.Lerp(0.35f, 0.55f, m_urgency), 1f, pulse);
            m_pulseAccent.color = accent;
            if (!downed) return;
            m_countdown.text = beingRevived ? m_revivingText : remaining > 0f
                ? string.Format(m_countdownFormat, Mathf.CeilToInt(remaining)) : m_returningText;
            m_guidance.text = beingRevived ? m_revivingHint
                : remaining > 0f && canBeRevived ? m_reviveHint : m_waitHint;
            m_progress.fillAmount = duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
        }

        private void OnDisable()
        {
            if (!m_initialized) return;
            m_visibility.alpha = 0f;
            m_motionRoot.localScale = m_restScale;
            m_phase = m_urgency = 0f;
        }
    }
}
