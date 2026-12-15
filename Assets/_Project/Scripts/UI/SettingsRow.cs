using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    public sealed class SettingsRow : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public SettingKey Key;
        public TMP_Text Label, ValueLabel;
        public Slider Slider;
        public Button Decrease, Increase;
        public Graphic FocusBorder;
        public GameObject CheckMark;
        [TextArea] public string Description;
        public Selectable FocusControl => Slider != null ? Slider : Increase;
        private SharedSettingsMenuView m_owner;
        private float m_labelSize, m_valueSize;
        private bool m_selected, m_hover;
        private void Awake()
        {
            m_owner = GetComponentInParent<SharedSettingsMenuView>();
            if (m_labelSize <= 0) m_labelSize = Label.fontSize;
            if (m_valueSize <= 0) m_valueSize = ValueLabel.fontSize;
            if (Slider != null) Slider.onValueChanged.AddListener(Change);
            if (Decrease != null) Decrease.onClick.AddListener(() => Step(-1));
            if (Increase != null) Increase.onClick.AddListener(() => Step(1));
        }
        private void Change(float value) { m_owner.Set(Key, value); }
        private void Step(int direction)
        {
            int count = GameSettings.ChoiceCount(Key);
            m_owner.Set(Key, ((int)m_owner.Draft[Key] + direction + count) % count);
        }
        public void Refresh(SettingsSnapshot data)
        {
            if (m_labelSize <= 0) m_labelSize = Label.fontSize;
            if (m_valueSize <= 0) m_valueSize = ValueLabel.fontSize;
            float value = data[Key];
            if (Slider != null) Slider.SetValueWithoutNotify(value);
            ValueLabel.text = GameSettings.Format(Key, value);
            if (CheckMark != null) CheckMark.SetActive(value > .5f);
            float scale = data[SettingKey.SettingsTextScale];
            Label.fontSize = m_labelSize * scale; ValueLabel.fontSize = m_valueSize * scale;
            // VSync owns presentation timing while enabled; retain the user's cap for when it is disabled.
            if (Key == SettingKey.FrameLimit)
            { bool enabled = data[SettingKey.VSync] < .5f; Decrease.interactable = Increase.interactable = enabled; ValueLabel.text = enabled ? GameSettings.Format(Key, value) : "Using VSync"; }
        }
        private void LateUpdate()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool focused = m_hover || selected != null && selected.transform.IsChildOf(transform);
            if (FocusBorder != null && FocusBorder.enabled != focused) FocusBorder.enabled = focused;
            if (focused && !m_selected) m_owner.ShowDescription(Description);
            m_selected = focused;
        }
        public void OnSelect(BaseEventData e) => m_owner.ShowDescription(Description);
        public void OnDeselect(BaseEventData e) { m_selected = false; }
        public void OnPointerEnter(PointerEventData e) { m_hover = true; m_owner.ShowDescription(Description); }
        public void OnPointerExit(PointerEventData e) { m_hover = false; }
        private void OnDisable() { m_hover = m_selected = false; if (FocusBorder != null) FocusBorder.enabled = false; }
    }
}
