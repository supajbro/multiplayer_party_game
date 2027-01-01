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
        [SerializeField] private Text m_depotLabel;
        [SerializeField] private Text m_guidance;
        [SerializeField] private Image m_progress;
        [SerializeField] private Image m_pulseAccent;
        [SerializeField] private Color m_borderColour = new(0.65f, 0.86f, 1f, 0.18f);
        [Header("Give up prompt")]
        [SerializeField] private Image m_giveUpKey;
        [SerializeField] private TMPro.TMP_Text m_giveUpKeyText;
        [SerializeField] private TMPro.TMP_Text m_giveUpPrompt;
        [SerializeField] private TMPro.TMP_Text m_giveUpHint;
        [SerializeField] private string m_holdText = "Hold";
        [SerializeField] private string m_holdHint = "to give up";
        [SerializeField] private string m_heldText = "Release";
        [SerializeField] private string m_heldHint = "to cancel";
        [SerializeField] private Color m_promptColour = new(0.98f, 0.96f, 0.90f, 1f);
        [SerializeField] private Color m_keyRestColour = new(1f, 0.95f, 0.85f, 1f);
        [UnityEngine.Serialization.FormerlySerializedAs("m_keyPressedTextColour")]
        [SerializeField] private Color m_keyTextColour = new(0.055f, 0.114f, 0.17f, 1f);
        [SerializeField, Min(1f)] private float m_giveUpPulseMultiplier = 4f;
        [SerializeField, Range(0f, 0.05f)] private float m_giveUpPulseScale = 0.02f;
        [SerializeField, Min(0f)] private float m_giveUpBounceHeight = 4f;
        [Header("Copy")]
        [SerializeField] private string m_countdownFormat = "{0}s";
        [SerializeField] private string m_returningText = "Returning...";
        [SerializeField] private string m_reviveHint = "Teammate can revive you";
        [SerializeField] private string m_revivingText = "Reviving...";
        [SerializeField] private string m_revivingHint = "Respawn countdown paused";
        [SerializeField] private string m_waitHint = "Waiting for respawn";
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
        private int m_lastSecond = -1;
        private float m_phase, m_urgency;
        private bool m_initialized;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (m_initialized) return;
            m_initialized = true;
            m_restScale = m_motionRoot.localScale;
            m_restPosition = m_motionRoot.anchoredPosition;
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
            Color border = m_borderColour;
            border.a *= 1f + pulse * 0.5f;
            m_pulseAccent.color = border;
            if (!downed) return;

            bool counting = !beingRevived && remaining > 0f;
            if (m_depotLabel.gameObject.activeSelf != counting)
            {
                m_depotLabel.gameObject.SetActive(counting);
                m_giveUpKey.gameObject.SetActive(counting);
                m_giveUpPrompt.gameObject.SetActive(counting);
                m_giveUpHint.gameObject.SetActive(counting);
            }
            m_giveUpKey.color = givingUp ? m_accentColour : m_keyRestColour;
            m_giveUpKeyText.color = m_keyTextColour;
            m_giveUpPrompt.color = m_giveUpHint.color = givingUp ? m_accentColour : m_promptColour;
            m_giveUpPrompt.text = givingUp ? m_heldText : m_holdText;
            m_giveUpHint.text = givingUp ? m_heldHint : m_holdHint;

            int seconds = Mathf.CeilToInt(remaining);
            if (!counting)
                m_countdown.text = beingRevived ? m_revivingText : m_returningText;
            else if (seconds != m_lastSecond)
                m_countdown.text = string.Format(m_countdownFormat, seconds);
            m_lastSecond = counting ? seconds : -1;
            m_countdown.color = accent;
            m_guidance.alignment = counting ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            m_guidance.text = beingRevived ? m_revivingHint
                : counting && canBeRevived ? m_reviveHint : m_waitHint;

            // Resize the sliced sprite to retain rounded ends at every countdown value.
            m_progress.color = accent;
            float fraction = duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
            m_progress.rectTransform.anchorMax = new Vector2(fraction, 1f);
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
