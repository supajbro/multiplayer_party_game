using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Animates the saved pause-menu group; never creates UI objects.</summary>
    public sealed class PauseMenuPresentation : MonoBehaviour
    {
        public RectTransform Content;
        public CanvasGroup ContentOpacity;
        public CanvasGroup BackdropOpacity;
        public Button SettingsButton;
        public SharedSettingsMenuView SettingsPrefab;
        private SharedSettingsMenuView m_settings;
        [Min(0)] public float EntranceDuration = .28f;
        [Min(0)] public float BackdropDuration = .12f;
        [Min(0)] public float ReducedMotionDuration = .12f;
        [Min(0)] public float OffscreenPadding = 32f;
        private Vector2 m_rest;
        private float m_elapsed;
        private bool m_reducedMotion;

        private void Awake()
        {
            if (Content != null) m_rest = Content.anchoredPosition;
            if (SettingsButton != null) SettingsButton.onClick.AddListener(OpenSettings);
        }
        private void OpenSettings()
        {
            if (SettingsPrefab == null) { Debug.LogError("Shared settings prefab is not assigned.", this); return; }
            if (m_settings == null) m_settings = Instantiate(SettingsPrefab, transform);
            m_settings.Open(SettingsButton.gameObject);
        }

        private void OnEnable()
        {
            m_reducedMotion = GameSettings.ReducedMotion;
            m_elapsed = 0;
            ApplyEntrance(0);
            StartCoroutine(SelectResume());
        }

        private IEnumerator SelectResume()
        {
            yield return null; // Allow the saved child EventSystem to enable first.
            var events = GetComponentInChildren<EventSystem>();
            var view = GetComponent<SessionMenuView>();
            if (events != null && view.PrimaryButton != null)
                events.SetSelectedGameObject(view.PrimaryButton.gameObject);
        }

        private void Update()
        {
            float duration = m_reducedMotion ? ReducedMotionDuration : EntranceDuration;
            if (m_elapsed >= Mathf.Max(duration, BackdropDuration)) return;
            m_elapsed += Time.unscaledDeltaTime;
            ApplyEntrance(m_elapsed);
        }

        private void ApplyEntrance(float elapsed)
        {
            if (Content == null) return;
            float duration = m_reducedMotion ? ReducedMotionDuration : EntranceDuration;
            float p = duration <= 0 ? 1 : Mathf.Clamp01(elapsed / duration);
            float eased = 1 - Mathf.Pow(1 - p, 3);
            // Include the proportional left anchor as well as the pixel inset at every aspect ratio.
            var parent = Content.parent as RectTransform;
            float leftInset = (parent != null ? parent.rect.width * Content.anchorMin.x : 0) + m_rest.x;
            float distance = Content.rect.width * (1 - Content.pivot.x) + Mathf.Max(0, leftInset) + OffscreenPadding;
            Content.anchoredPosition = m_rest + (m_reducedMotion ? Vector2.zero : Vector2.left * distance * (1 - eased));
            if (ContentOpacity != null) ContentOpacity.alpha = m_reducedMotion ? p : 1;
            if (BackdropOpacity != null) BackdropOpacity.alpha = BackdropDuration <= 0 ? 1 : Mathf.Clamp01(elapsed / BackdropDuration);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (Content != null) Content.anchoredPosition = m_rest;
        }
    }
}
