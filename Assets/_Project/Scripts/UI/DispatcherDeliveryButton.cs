using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Reusable whole-card delivery/shop view. Its hierarchy is authored in the prefab.</summary>
    public sealed class DispatcherDeliveryButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Button m_button;
        [SerializeField] private Image m_artwork;
        [SerializeField, Tooltip("Editable house/item image used when an option has no icon. Override per delivery card.")]
        private Sprite m_placeholder;
        [SerializeField] private Image m_highlight;
        [SerializeField] private TMP_Text m_title, m_description, m_economy, m_reason;
        [Header("Optional delivery purchase layout")]
        [SerializeField] private TMP_Text m_cost, m_payout;
        [SerializeField] private Graphic m_purchaseFocus;
        [SerializeField] private GameObject m_focusPointer, m_lock;
        [SerializeField] private string m_routeSummary;
        [Header("Optional gear-shop row")]
        [SerializeField] private bool m_gearShopLayout;
        [SerializeField] private Vector2 m_weaponTitlePosition = new(260, -62), m_weaponTitleSize = new(500, 100);
        [SerializeField] private Vector2 m_itemTitlePosition = new(260, -10), m_itemTitleSize = new(500, 112);
        [Header("Optional gear result")]
        [SerializeField] private Graphic m_flashSurface;
        [SerializeField] private GameObject m_check;
        [SerializeField] private Color m_flashColor = new Color32(29,109,78,255);
        [SerializeField, Min(.05f)] private float m_flashSeconds = .4f;
        private Color m_surfaceBase, m_priceBase;
        private Coroutine m_flash;
        public event Action<DispatcherDeliveryButton> Rejected;
        private DialogueShopOption m_option;
        private Action<string> m_notice;
        private bool m_purchaseFocused;
        public event Action<DispatcherDeliveryButton> Focused;
        public bool Available => m_option.Available;
        public string Price => m_option.Price;
        public string UnavailableReason => m_option.UnavailableReason;
        public Button Button => m_button;
        private bool m_hovered, m_selected;

        public void Bind(DialogueShopOption option, Action<string> notice, Sprite artwork = null)
        {
            if (m_option.Title != option.Title) ResetFlash();
            m_option = option;
            m_notice = notice;
            m_title.text = option.Title;
            m_description.text = string.IsNullOrWhiteSpace(m_routeSummary) ? option.Description : m_routeSummary;
            if (m_gearShopLayout)
            {
                bool weapon = option.Group == "Weapons";
                m_title.rectTransform.anchoredPosition = weapon ? m_weaponTitlePosition : m_itemTitlePosition;
                m_title.rectTransform.sizeDelta = weapon ? m_weaponTitleSize : m_itemTitleSize;
                m_description.gameObject.SetActive(!weapon);
            }
            m_economy.text = string.IsNullOrEmpty(option.Reward) ? option.Price : $"Cost {option.Price}  ·  Payout {option.Reward}";
            if (m_cost != null) m_cost.text = option.Price;
            if (m_payout != null) m_payout.text = option.Reward;
            if (m_lock != null) m_lock.SetActive(!option.Available && (m_check == null || !m_check.activeSelf));
            m_reason.text = option.Available ? string.Empty : option.UnavailableReason;
            if(m_gearShopLayout && m_reason.text == "Cannot carry this item (inventory full or player unavailable)")
                m_reason.text = "Inventory full or player unavailable";
            m_artwork.sprite = option.Icon != null ? option.Icon : artwork != null ? artwork : m_placeholder;
            m_artwork.enabled = m_artwork.sprite != null;
            m_title.alpha = m_cost != null || option.Available ? 1f : .65f;
            m_button.onClick.RemoveAllListeners();
            // Unavailable cards still explain why. Only the existing authorised callback can purchase.
            m_button.onClick.AddListener(Purchase);
            RefreshHighlight();
        }

        public void Purchase()
        {
            if (m_option.Available) m_option.Selected?.Invoke();
            else if (Rejected != null) Rejected(this);
            else m_notice?.Invoke(m_option.UnavailableReason);
        }
        public void FlashResult(bool success, Color error)
        {
            if (m_flashSurface == null || !isActiveAndEnabled) return;
            ResetFlash();
            m_surfaceBase = m_flashSurface.color;
            m_priceBase = m_cost.color;
            if (success)
            {
                m_flashSurface.color = m_flashColor;
                m_lock.SetActive(false);
                m_check.SetActive(true);
            }
            else m_cost.color = error;
            m_flash = StartCoroutine(EndFlash());
        }

        private System.Collections.IEnumerator EndFlash()
        {
            yield return new WaitForSecondsRealtime(m_flashSeconds);
            ResetFlash();
        }

        private void ResetFlash()
        {
            if (m_flash == null) return;
            StopCoroutine(m_flash);
            m_flash = null;
            m_flashSurface.color = m_surfaceBase;
            m_cost.color = m_priceBase;
            m_check.SetActive(false);
            m_lock.SetActive(!Available);
        }

        public void SetPurchaseFocus(bool focused) { m_purchaseFocused = focused; RefreshHighlight(); }
        public void OnPointerEnter(PointerEventData data)
        {
            m_hovered = true;
            // Keep the visible delivery and keyboard/controller submit target in sync.
            if (m_purchaseFocus != null) EventSystem.current?.SetSelectedGameObject(gameObject);
            Focused?.Invoke(this); RefreshHighlight();
        }
        public void OnPointerExit(PointerEventData data) { m_hovered = false; RefreshHighlight(); }
        public void OnSelect(BaseEventData data) { m_selected = true; Focused?.Invoke(this); RefreshHighlight(); }
        public void OnDeselect(BaseEventData data) { m_selected = false; RefreshHighlight(); }
        private void OnDisable() { ResetFlash(); m_selected = m_hovered = m_purchaseFocused = false; RefreshHighlight(); }
        private void RefreshHighlight()
        {
            if (m_highlight != null) m_highlight.enabled = m_purchaseFocus == null && (m_hovered || m_selected);
            if (m_purchaseFocus != null) m_purchaseFocus.enabled = m_purchaseFocused;
            if (m_focusPointer != null) m_focusPointer.SetActive(m_purchaseFocused);
        }
    }
}
