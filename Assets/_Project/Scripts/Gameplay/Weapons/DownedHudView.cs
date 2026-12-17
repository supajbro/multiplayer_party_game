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
        [Header("Give up prompt")]
        [SerializeField] private Image m_giveUpKey;
        [SerializeField] private TMPro.TMP_Text m_giveUpKeyText;
        [SerializeField] private TMPro.TMP_Text m_giveUpPrompt;
        [SerializeField] private TMPro.TMP_Text m_giveUpHint;
        [SerializeField] private string m_holdText = "Hold to give up";
        [SerializeField] private string m_heldText = "Giving up";
        [SerializeField] private string m_holdHint = "Countdown runs 4× faster while held";
        [SerializeField] private string m_heldHint = "Release to return to normal speed";
        [SerializeField] private string m_reviveGiveUpHint = "Hold tight. Your teammate is helping.";
        [SerializeField] private Color m_promptColour = new(0.98f, 0.96f, 0.90f, 1f);
        [SerializeField] private Color m_keyRestColour = new(0.17f, 0.23f, 0.25f, 1f);
        [SerializeField] private Color m_keyPressedTextColour = new(0.045f, 0.075f, 0.09f, 1f);
        [SerializeField, Min(1f)] private float m_giveUpPulseMultiplier = 4f;
        [SerializeField, Range(0f, 0.05f)] private float m_giveUpPulseScale = 0.02f;
        [SerializeField, Min(0f)] private float m_giveUpBounceHeight = 4f;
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
        private Vector2 m_restPosition;
        private Vector2 m_promptRestPosition;
        private float m_phase, m_urgency;
        private bool m_initialized;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (m_initialized) return;
            m_initialized = true;
            m_restScale = m_motionRoot.localScale;
            m_restPosition = m_motionRoot.anchoredPosition;
            if (m_giveUpPrompt != null) m_promptRestPosition = m_giveUpPrompt.rectTransform.anchoredPosition;
            m_visibility.alpha = 0f;
            m_visibility.interactable = false;
            m_visibility.blocksRaycasts = false;
        }

        public void Present(bool downed, float remaining, float duration, bool canBeRevived,
            bool beingRevived, float deltaTime, bool givingUp = false, bool reducedMotion = false)
        {
            Initialize();
            float dt = Mathf.Max(0f, deltaTime);
            m_visibility.alpha = Mathf.MoveTowards(m_visibility.alpha, downed ? 1f : 0f,
                dt / Mathf.Max(0.01f, m_fadeDuration));
            if (!downed && m_visibility.alpha <= 0f)
            {
                m_phase = m_urgency = 0f;
                m_motionRoot.localScale = m_restScale;
                m_motionRoot.anchoredPosition = m_restPosition;
                return;
            }

            remaining = Mathf.Max(0f, remaining);
            givingUp &= downed && remaining > 0f && !beingRevived;
            bool urgent = downed && remaining <= m_urgentSeconds;
            m_urgency = Mathf.MoveTowards(m_urgency, urgent ? 1f : 0f, dt / 0.3f);
            float frequency = Mathf.Lerp(m_pulseFrequency, m_urgentPulseFrequency, m_urgency);
            if (givingUp) frequency = Mathf.Max(frequency, m_pulseFrequency * m_giveUpPulseMultiplier);
            m_phase = Mathf.Repeat(m_phase + dt * frequency, 1f);
            float pulse = 0.5f - 0.5f * Mathf.Cos(m_phase * Mathf.PI * 2f);
            if (reducedMotion) pulse = 0f;
            float amplitude = Mathf.Lerp(m_pulseScale, m_urgentPulseScale, m_urgency);
            if (givingUp) amplitude = Mathf.Max(amplitude, m_giveUpPulseScale);
            // Keep text legible: a gentle scale breath and accent pulse, with no flashing text.
            m_motionRoot.localScale = m_restScale * (1f + pulse * amplitude);
            m_motionRoot.anchoredPosition = m_restPosition + Vector2.up * (givingUp ? pulse * m_giveUpBounceHeight : 0f);
            Color accent = Color.Lerp(m_accentColour, m_urgentColour, m_urgency);
            m_progress.color = accent;
            accent.a *= Mathf.Lerp(Mathf.Lerp(0.35f, 0.55f, m_urgency), 1f, pulse);
            m_pulseAccent.color = accent;
            if (!downed) return;
            if (m_giveUpKey != null) m_giveUpKey.gameObject.SetActive(!beingRevived && remaining > 0f);
            if (m_giveUpKey != null) m_giveUpKey.color = givingUp ? m_accentColour : m_keyRestColour;
            if (m_giveUpKeyText != null) m_giveUpKeyText.color = givingUp ? m_keyPressedTextColour : m_promptColour;
            if (m_giveUpPrompt != null)
            {
                m_giveUpPrompt.rectTransform.anchoredPosition = beingRevived || remaining <= 0f
                    ? new Vector2(0f, m_promptRestPosition.y) : m_promptRestPosition;
                m_giveUpPrompt.text = beingRevived ? "Teammate rebooting you" : remaining <= 0f ? "Returning to depot" : givingUp ? m_heldText : m_holdText;
                m_giveUpPrompt.color = givingUp ? m_accentColour : m_promptColour;
            }
            if (m_giveUpHint != null) m_giveUpHint.text = beingRevived ? m_reviveGiveUpHint :
                remaining <= 0f ? m_waitHint : givingUp ? m_heldHint : m_holdHint;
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
            m_motionRoot.anchoredPosition = m_restPosition;
            m_phase = m_urgency = 0f;
        }
    }
}
