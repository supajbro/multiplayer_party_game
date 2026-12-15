using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Shared settings modal over either menu. All controls and modal objects are saved in the prefab.</summary>
    public sealed class SharedSettingsMenuView : MonoBehaviour
    {
        [Serializable] public sealed class Tab
        {
            public string Title;
            public Button Button;
            public GameObject Page;
            public Graphic SelectedSurface;
            public GameObject SelectedMark;
            public SettingsRow[] Rows;
        }
        public Tab[] Tabs;
        public Button BackButton, ResetButton, ApplyButton, TestAudioButton;
        public TMP_Text SectionTitle, DescriptionLabel, StatusLabel;
        public CanvasGroup PanelOpacity;
        public GameObject Confirmation;
        public TMP_Text ConfirmationTitle, ConfirmationDescription;
        public Button ConfirmPrimary, ConfirmSecondary, ConfirmCancel;
        public TMP_Text ConfirmPrimaryLabel, ConfirmSecondaryLabel, ConfirmCancelLabel;
        public CanvasGroup MainControls;
        public EventSystem MenuEvents;
        public bool OverrideParentSorting = true;
        [Min(1)] public float DisplayConfirmSeconds = 15;
        [Min(0)] public float FadeSeconds = .18f;
        public Color SelectedColor = new Color32(45,78,94,255), NormalColor = new Color32(37,65,81,255);
        public SettingsSnapshot Draft { get; private set; }
        public static SharedSettingsMenuView Active { get; private set; }
        public static bool IsOpen => Active != null && Active.gameObject.activeInHierarchy;
        public static int ClosedFrame { get; private set; } = -1;
        public static bool BlocksBackThisFrame => IsOpen || ClosedFrame == Time.frameCount;
        private enum Modal { None, Unsaved, Reset, Display }
        private Modal m_modal;
        private SettingsSnapshot m_openSnapshot;
        private int m_tab, m_openFrame;
        private bool m_bound, m_closeAfterApply, m_closing;
        private float m_deadline;
        private int m_lastSeconds = -1;
        private readonly List<EventSystem> m_suspended = new();
        private GameObject m_returnSelection, m_beforeModal;
        private Action m_closed;

        public void Open(GameObject returnSelection, Action closed = null)
        {
            m_returnSelection = returnSelection; m_closed = closed;
            gameObject.SetActive(true);
        }
        private void Awake()
        {
            if (m_bound) return; m_bound = true;
            // Unity ignores overrideSorting on a standalone prefab canvas. Apply it after parenting.
            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.overrideSorting = OverrideParentSorting;
            for (int i = 0; i < Tabs.Length; i++) { int index = i; Tabs[i].Button.onClick.AddListener(() => ShowTab(index)); }
            BackButton.onClick.AddListener(RequestBack); ResetButton.onClick.AddListener(RequestReset); ApplyButton.onClick.AddListener(Apply);
            TestAudioButton.onClick.AddListener(UIButtonAudio.PlayInteraction);
            ConfirmPrimary.onClick.AddListener(Confirm); ConfirmSecondary.onClick.AddListener(Secondary); ConfirmCancel.onClick.AddListener(CancelModal);
        }
        private void OnEnable()
        {
            Active = this; m_closing = false; m_closeAfterApply = false; m_beforeModal = null;
            m_openFrame = Time.frameCount; m_openSnapshot = GameSettings.Saved; Draft = m_openSnapshot.Copy();
            foreach (var events in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
                if (events != MenuEvents && events.enabled) { m_suspended.Add(events); events.enabled = false; }
            m_modal = Modal.None; Confirmation.SetActive(false); MainControls.interactable = MainControls.blocksRaycasts = true;
            StatusLabel.text = ""; ShowTab(Mathf.Clamp(m_tab, 0, Tabs.Length - 1));
            StartCoroutine(Entrance());
        }
        private IEnumerator Entrance()
        {
            PanelOpacity.alpha = 0;
            yield return null;
            MenuEvents.SetSelectedGameObject(Tabs[m_tab].Button.gameObject);
            float duration = GameSettings.ReducedMotion ? .1f : FadeSeconds;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime) { PanelOpacity.alpha = duration <= 0 ? 1 : Mathf.Clamp01(t / duration); yield return null; }
            PanelOpacity.alpha = 1;
        }
        private void Update()
        {
            if (m_modal == Modal.Display)
            {
                int seconds = Mathf.CeilToInt(m_deadline - Time.unscaledTime);
                if (seconds <= 0) { RevertDisplay(); return; }
                if (seconds != m_lastSeconds) { m_lastSeconds = seconds; ConfirmationDescription.text = "Keep these display settings?\nReverting in " + seconds + " seconds."; }
            }
            if (Time.frameCount == m_openFrame) return;
            if ((Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false))
            {
                if (m_modal == Modal.Display) RevertDisplay();
                else if (m_modal != Modal.None) CancelModal();
                else RequestBack();
            }
        }
        public void ShowTab(int index)
        {
            if (m_modal != Modal.None) return;
            m_tab = Mathf.Clamp(index, 0, Tabs.Length - 1);
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool selected = i == m_tab; Tabs[i].Page.SetActive(selected);
                Tabs[i].SelectedSurface.color = selected ? SelectedColor : NormalColor;
                Tabs[i].SelectedMark.SetActive(selected);
            }
            SectionTitle.text = Tabs[m_tab].Title.ToUpperInvariant(); TestAudioButton.gameObject.SetActive(m_tab == 2);
            DescriptionLabel.text = ""; Refresh();
            // Right from a tab enters its controls; left from each row returns to its active tab.
            var first = FirstControl(Tabs[m_tab]);
            foreach (var tab in Tabs) { var nav = tab.Button.navigation; nav.selectOnRight = first; tab.Button.navigation = nav; }
            var controls = new List<Selectable>();
            foreach (var row in Tabs[m_tab].Rows)
            {
                if (row.FocusControl != null && row.FocusControl.IsInteractable()) controls.Add(row.FocusControl);
                if (row.Decrease != null) { var n = row.Decrease.navigation; n.mode = Navigation.Mode.Explicit; n.selectOnLeft = Tabs[m_tab].Button; n.selectOnRight = row.Increase; row.Decrease.navigation = n; }
            }
            for (int i = 0; i < controls.Count; i++)
            {
                var nav = controls[i].navigation; nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = controls[i] is Slider ? Tabs[m_tab].Button : controls[i].GetComponentInParent<SettingsRow>().Decrease ?? Tabs[m_tab].Button;
                nav.selectOnUp = i == 0 ? Tabs[m_tab].Button : controls[i - 1]; nav.selectOnDown = i + 1 < controls.Count ? controls[i + 1] : ApplyButton;
                controls[i].navigation = nav;
                var row = controls[i].GetComponentInParent<SettingsRow>();
                if (row != null && row.Decrease != null) { var n = row.Decrease.navigation; n.selectOnUp = nav.selectOnUp; n.selectOnDown = nav.selectOnDown; row.Decrease.navigation = n; }
            }
            if (controls.Count > 0)
            {
                var back = BackButton.navigation; back.selectOnUp = Tabs[m_tab].Button; BackButton.navigation = back;
                var apply = ApplyButton.navigation; apply.selectOnUp = controls[controls.Count - 1]; ApplyButton.navigation = apply;
                var reset = ResetButton.navigation; reset.selectOnUp = controls[controls.Count - 1]; ResetButton.navigation = reset;
                if (m_tab == 2)
                {
                    TestAudioButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = Tabs[m_tab].Button, selectOnDown = controls[0], selectOnUp = Tabs[m_tab].Button, selectOnRight = controls[0] };
                    var firstRow = controls[0].navigation; firstRow.selectOnUp = TestAudioButton; controls[0].navigation = firstRow;
                }
            }
        }
        private static Selectable FirstControl(Tab tab)
        { foreach (var row in tab.Rows) if (row.FocusControl != null && row.FocusControl.IsInteractable()) return row.FocusControl; return tab.Button; }
        public void Set(SettingKey key, float value)
        {
            Draft[key] = GameSettings.Clamp(key, value);
            if (key == SettingKey.Resolution) { var size = GameSettings.Resolutions[(int)Draft[key]]; Draft.Width = size.x; Draft.Height = size.y; }
            // Video applies only after Apply, with a timed confirmation. Audio/input/accessibility preview immediately.
            GameSettings.Preview(Draft); Refresh();
            if (key == SettingKey.VSync) ShowTab(m_tab);
        }
        private void Refresh()
        {
            foreach (var tab in Tabs) foreach (var row in tab.Rows) row.Refresh(Draft);
            bool dirty = !GameSettings.Equal(Draft, m_openSnapshot);
            StatusLabel.text = dirty ? "Unsaved changes" : "";
        }
        public void ShowDescription(string description) { DescriptionLabel.text = description; }
        public void RequestBack()
        {
            if (m_modal != Modal.None) return;
            if (!GameSettings.Equal(Draft, m_openSnapshot)) ShowModal(Modal.Unsaved, "UNSAVED CHANGES", "Apply your changes before leaving?", "Apply", "Discard", "Cancel");
            else Close();
        }
        public void RequestReset() => ShowModal(Modal.Reset, "RESET " + Tabs[m_tab].Title.ToUpperInvariant(), "Restore this tab to its defaults?", "Reset Tab", "Cancel", null);
        public void Apply()
        {
            if (GameSettings.VideoChanged(Draft, m_openSnapshot))
            {
                GameSettings.Preview(Draft, true); m_deadline = Time.unscaledTime + DisplayConfirmSeconds; m_lastSeconds = -1;
                ShowModal(Modal.Display, "KEEP DISPLAY SETTINGS?", "Keep these display settings?", "Keep", "Revert", null);
            }
            else Save();
        }
        private void Save()
        {
            GameSettings.Commit(Draft); m_openSnapshot = GameSettings.Saved; StatusLabel.text = "Settings saved";
            if (m_modal != Modal.None) CancelModal();
            if (m_closeAfterApply) Close();
        }
        private void ShowModal(Modal mode, string title, string description, string primary, string secondary, string cancel)
        {
            m_modal = mode; m_beforeModal = MenuEvents.currentSelectedGameObject;
            ConfirmationTitle.text = title; ConfirmationDescription.text = description;
            ConfirmPrimaryLabel.text = primary; ConfirmSecondaryLabel.text = secondary; ConfirmCancelLabel.text = cancel ?? "Cancel";
            ConfirmCancel.gameObject.SetActive(cancel != null); MainControls.interactable = MainControls.blocksRaycasts = false; Confirmation.SetActive(true);
            var buttons = cancel != null ? new[] { ConfirmPrimary, ConfirmSecondary, ConfirmCancel } : new[] { ConfirmPrimary, ConfirmSecondary };
            for (int i = 0; i < buttons.Length; i++) buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = buttons[(i + buttons.Length - 1) % buttons.Length], selectOnRight = buttons[(i + 1) % buttons.Length] };
            MenuEvents.SetSelectedGameObject(ConfirmSecondary.gameObject); // Revert/cancel is the safe display/reset default.
        }
        public void Confirm()
        {
            if (m_modal == Modal.Display) Save();
            else if (m_modal == Modal.Unsaved) { m_closeAfterApply = true; Apply(); }
            else if (m_modal == Modal.Reset)
            {
                foreach (var row in Tabs[m_tab].Rows) Draft[row.Key] = GameSettings.Default(row.Key);
                if (m_tab == 1) { var size = GameSettings.Resolutions[(int)Mathf.Max(0, Draft[SettingKey.Resolution])]; Draft.Width = size.x; Draft.Height = size.y; }
                GameSettings.Preview(Draft); CancelModal(); Refresh(); ShowTab(m_tab);
            }
        }
        public void Secondary()
        {
            if (m_modal == Modal.Display) RevertDisplay();
            else if (m_modal == Modal.Unsaved) { GameSettings.Restore(); Close(); }
            else CancelModal();
        }
        private void RevertDisplay()
        {
            Draft[SettingKey.DisplayMode] = m_openSnapshot[SettingKey.DisplayMode]; Draft[SettingKey.Resolution] = m_openSnapshot[SettingKey.Resolution];
            Draft.Width = m_openSnapshot.Width; Draft.Height = m_openSnapshot.Height;
            GameSettings.Preview(Draft, true); m_closeAfterApply = false; CancelModal(); Refresh();
        }
        public void CancelModal()
        {
            m_modal = Modal.None; Confirmation.SetActive(false); MainControls.interactable = MainControls.blocksRaycasts = true;
            if (m_beforeModal != null && m_beforeModal.activeInHierarchy) MenuEvents.SetSelectedGameObject(m_beforeModal);
            else MenuEvents.SetSelectedGameObject(Tabs[m_tab].Button.gameObject);
        }
        private void Close()
        {
            m_closing = true; m_closeAfterApply = false; gameObject.SetActive(false); m_closed?.Invoke(); m_closed = null;
        }
        private void OnDisable()
        {
            StopAllCoroutines();
            if (!m_closing && m_openSnapshot != null) GameSettings.Restore();
            foreach (var events in m_suspended) if (events != null) events.enabled = true;
            m_suspended.Clear(); if (Active == this) Active = null; ClosedFrame = Time.frameCount;
            if (m_returnSelection != null && m_returnSelection.activeInHierarchy && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(m_returnSelection);
        }
    }
}
