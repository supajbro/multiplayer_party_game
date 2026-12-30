using System;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Animates Inspector-authored HUD graphics; never creates UI objects at runtime.</summary>
    [DisallowMultipleComponent]
    public sealed class InteractionPromptView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup m_visibility;
        [SerializeField] private RectTransform m_motionRoot;
        [SerializeField] private CanvasGroup m_content;
        [SerializeField] private Text m_key;
        [SerializeField] private GameObject m_keycap;
        [SerializeField] private GameObject m_pressHolder;
        [SerializeField] private Text m_action;
        [SerializeField] private Image m_holdFill;
        [SerializeField] private GameObject m_holdTrack;
        [SerializeField] private Image m_teammateBacking;
        [SerializeField] private float m_loadPromptWidth = 312f;
        [SerializeField] private float m_fullPromptWidth = 264f;
        private float m_defaultWidth;
        [SerializeField] private RectTransform m_pickupKey;
        [SerializeField] private TMPro.TMP_Text m_pickupNumber;
        private int m_lastPickupId = -1;
        private bool m_teammate, m_displayingTeammate;
        private int m_lastPercent = -1;
        private static readonly string[] PercentLabels = new string[101];
        [Header("Transitions (unscaled seconds)")]
        [SerializeField, Min(0.01f)] private float m_appearDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float m_disappearDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float m_changeDuration = 0.18f;
        [SerializeField, Range(0.5f, 1f)] private float m_hiddenScale = 0.9f;
        [SerializeField, Range(0f, 0.2f)] private float m_overshoot = 0.06f;

        private string m_requested;
        private string m_displayed;
        private bool m_visible;
        private bool m_transitioning;
        private float m_time, m_startAlpha, m_startScale;
        private Vector3 m_authoredScale;
        private float m_contentAlpha = 1f;

        private void Awake()
        {
            m_defaultWidth = ((RectTransform)m_content.transform).sizeDelta.x;
            m_authoredScale = m_motionRoot.localScale;
            m_visibility.alpha = 0f;
            m_visibility.interactable = false;
            m_visibility.blocksRaycasts = false;
            m_motionRoot.localScale = m_authoredScale * m_hiddenScale;
        }

        // Called once per local HUD frame, after interaction detection has run.
        public void Present(string prompt, float progress, float duration, bool teammate = false,
            Transform pickupTarget = null, Camera playerCamera = null)
        {
            m_teammate = teammate;
            if (!CouchGuys.UI.GameSettings.Enabled(CouchGuys.UI.SettingKey.InteractionPrompts)) prompt = null;
            if (m_pickupKey != null)
            {
                bool pickup = prompt == CouchGuys.Player.PlayerCouchCarrier.CarryPrompt;
                if (pickup)
                {
                    // Keep the key on screen even when a nearby carry point is behind the player.
                    Vector3 point = pickupTarget != null && playerCamera != null
                        ? playerCamera.WorldToViewportPoint(pickupTarget.position) : Vector3.zero;
                    Rect bounds = ((RectTransform)m_pickupKey.parent).rect;
                    Vector2 local = bounds.min + Vector2.Scale(point, bounds.size);
                    Vector2 inset = m_pickupKey.rect.size * .5f;
                    if (m_pickupNumber != null)
                    {
                        var carryPoint = pickupTarget != null ? pickupTarget.GetComponent<Couch.CouchCarryPoint>() : null;
                        int id = carryPoint != null && carryPoint.Couch != null ? carryPoint.Couch.DeliveryId : 0;
                        if (id != m_lastPickupId)
                        {
                            m_lastPickupId = id;
                            m_pickupNumber.transform.parent.gameObject.SetActive(id > 0);
                            if (id > 0)
                            {
                                m_pickupNumber.text = $"{id:00}";
                                m_pickupNumber.color = new Color(1f, .75f, .23f);
                            }
                        }
                        if (id > 0) bounds.xMax -= ((RectTransform)m_pickupNumber.transform.parent).rect.width;
                    }
                    bounds.min += inset;
                    bounds.max -= inset;
                    m_pickupKey.localPosition = point.z > 0 && bounds.Contains(local)
                        ? local : ((RectTransform)transform).localPosition;
                    prompt = null;
                }
                if (m_pickupKey.gameObject.activeSelf != pickup) m_pickupKey.gameObject.SetActive(pickup);
            }
            bool visible = !string.IsNullOrEmpty(prompt);
            m_requested = prompt;
            if (visible != m_visible)
            {
                m_visible = visible;
                m_time = 0f;
                m_startAlpha = m_visibility.alpha;
                m_startScale = m_motionRoot.localScale.x / m_authoredScale.x;
                m_transitioning = true;
                if (visible && m_startAlpha <= 0f)
                {
                    ApplyContent(prompt);
                    m_contentAlpha = 1f;
                    m_content.alpha = 1f;
                }
            }

            float dt = Time.unscaledDeltaTime;
            if (CouchGuys.UI.GameSettings.ReducedMotion)
            {
                m_transitioning = false;
                m_visibility.alpha = m_visible ? 1 : 0;
                m_motionRoot.localScale = m_authoredScale;
            }
            if (m_transitioning)
            {
                m_time += dt;
                float t = Mathf.Clamp01(m_time / Mathf.Max(0.01f, m_visible ? m_appearDuration : m_disappearDuration));
                float smooth = t * t * (3f - 2f * t);
                m_visibility.alpha = Mathf.Lerp(m_startAlpha, m_visible ? 1f : 0f, smooth);
                float scale = Mathf.Lerp(m_startScale, m_visible ? 1f : m_hiddenScale, smooth);
                // A small late bump settles exactly at the authored scale, including on reversal.
                if (m_visible) scale += Mathf.Sin(t * Mathf.PI) * t * m_overshoot * 2f;
                m_motionRoot.localScale = m_authoredScale * scale;
                if (t >= 1f) m_transitioning = false;
            }

            if (m_visible)
            {
                // Latest request wins while fading out. Retarget from the current alpha,
                // without restarting the backing animation or scheduling delayed callbacks.
                bool changing = !string.Equals(m_requested, m_displayed, StringComparison.Ordinal);
                m_contentAlpha = Mathf.MoveTowards(m_contentAlpha, changing ? 0f : 1f,
                    dt * 2f / Mathf.Max(0.01f, m_changeDuration));
                if (changing && m_contentAlpha <= 0f) ApplyContent(m_requested);
                if (m_content.alpha != m_contentAlpha) m_content.alpha = m_contentAlpha;
            }

            bool hold = visible && duration > 0f;
            bool press = visible && m_keycap.activeSelf && !hold;
            if (m_pressHolder.activeSelf != press) m_pressHolder.SetActive(press);
            if (m_holdTrack.activeSelf != hold) m_holdTrack.SetActive(hold);
            float fill = hold ? Mathf.Clamp01(progress / duration) : 0f;
            if (m_holdFill.fillAmount != fill) m_holdFill.fillAmount = fill;
            if (m_displayingTeammate && visible)
            {
                int percent = Mathf.RoundToInt(fill * 100);
                if (percent != m_lastPercent) m_key.text = PercentLabels[percent] ??= percent + "%";
                m_lastPercent = percent;
            }
        }

        private void ApplyContent(string prompt)
        {
            m_displayed = prompt;
            m_displayingTeammate = m_teammate;
            bool loadPrompt = prompt.StartsWith("Tap ", StringComparison.Ordinal);
            bool full = loadPrompt && prompt.EndsWith("Truck full", StringComparison.Ordinal);
            var rect = (RectTransform)m_content.transform;
            rect.sizeDelta = new Vector2(loadPrompt ? (full ? m_fullPromptWidth : m_loadPromptWidth) : m_defaultWidth, rect.sizeDelta.y);
            if (m_teammateBacking != null) m_teammateBacking.enabled = m_teammate || loadPrompt;
            if (m_teammate)
            {
                m_lastPercent = -1;
                m_keycap.SetActive(true);
                m_action.text = prompt;
                return;
            }
            bool hold = prompt.StartsWith("Hold ", StringComparison.Ordinal);
            bool press = prompt.StartsWith("Press ", StringComparison.Ordinal);
            int separator = hold || press || loadPrompt ? prompt.IndexOf(" to ", StringComparison.Ordinal) : -1;
            int start = loadPrompt ? 4 : hold ? 5 : 6;
            bool hasKey = separator > start;
            m_keycap.SetActive(hasKey);
            if (hasKey)
            {
                m_key.text = prompt.Substring(start, separator - start);
                string action = prompt.Substring(separator + 4);
                if (loadPrompt)
                {
                    string color = full ? "#FFC353" : "#59DCFF";
                    action = "Tap to " + action.Replace("\n", "\n<color=" + color + ">") + "</color>";
                }
                m_action.text = hold ? "Hold to " + action : action;
            }
            else m_action.text = prompt;
        }
    }
}
