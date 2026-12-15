using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Presentation only: never creates or reparents UI objects.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class DepotMenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public TMP_Text Label;
        public Graphic FocusBorder;
        public GameObject FocusPointer;
        public GameObject ChosenMark;
        [Header("Optional saved-selection styling")]
        public Graphic ChosenSurface;
        public Color ChosenColor = new Color32(53, 84, 102, 255);
        public Color UnchosenColor = new Color32(37, 65, 81, 255);
        [Header("Optional focused-action styling")]
        public Graphic FocusSurface;
        public Color FocusedSurfaceColor = new Color32(255,174,30,255);
        public Color NormalSurfaceColor = new Color32(37,65,81,255);
        public Color DisabledSurfaceColor = new Color32(53,76,90,255);
        public Color FocusedLabelColor = new Color32(20,41,54,255);
        public Color NormalLabelColor = new Color32(255,243,216,255);
        [TextArea] public string Hint;
        [SerializeField, Range(1f, 1.1f)] private float m_focusScale = 1.025f;
        [SerializeField, Range(.9f, 1f)] private float m_pressScale = .975f;
        [SerializeField, Min(1f)] private float m_response = 20f;
        private Button m_button;
        private DepotMenuController m_menu;
        private bool m_hover, m_selected, m_pressed;

        public void SetChosen(bool chosen)
        {
            if (ChosenMark != null) ChosenMark.SetActive(chosen);
            if (ChosenSurface != null) ChosenSurface.color = chosen ? ChosenColor : UnchosenColor;
        }
        private void Awake() { m_button = GetComponent<Button>(); m_menu = GetComponentInParent<DepotMenuController>(); }
        private void OnDisable() { m_hover = m_selected = m_pressed = false; transform.localScale = Vector3.one; }
        private void Update()
        {
            bool focused = m_button.IsInteractable() && (FocusSurface != null ? m_selected : m_hover || m_selected);
            if (FocusBorder != null) FocusBorder.enabled = focused;
            if (FocusPointer != null) FocusPointer.SetActive(focused);
            if (FocusSurface != null)
            {
                var surface = !m_button.IsInteractable() ? DisabledSurfaceColor : focused ? FocusedSurfaceColor : NormalSurfaceColor;
                if (FocusSurface.color != surface) FocusSurface.color = surface;
                var text = focused ? FocusedLabelColor : NormalLabelColor;
                if (Label.color != text) Label.color = text;
            }
            float scale = (m_menu != null ? m_menu.ReducedMotion : GameSettings.ReducedMotion) ? 1f :
                !m_button.IsInteractable() ? 1f : m_pressed ? m_pressScale : focused ? m_focusScale : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * scale,
                1f - Mathf.Exp(-m_response * Time.unscaledDeltaTime));
        }
        private void Focus() { if (m_button.IsInteractable()) m_menu?.ShowHint(Hint); }
        public void OnSelect(BaseEventData e) { m_selected = true; Focus(); m_menu?.EnsureRowVisible(this); }
        public void OnDeselect(BaseEventData e) { m_selected = m_pressed = false; }
        public void OnPointerEnter(PointerEventData e)
        {
            m_hover = true;
            if (FocusSurface != null && m_button.IsInteractable()) EventSystem.current?.SetSelectedGameObject(gameObject);
            Focus();
        }
        public void OnPointerExit(PointerEventData e) { m_hover = m_pressed = false; }
        public void OnPointerDown(PointerEventData e) { m_pressed = true; }
        public void OnPointerUp(PointerEventData e) { m_pressed = false; }
    }
}
