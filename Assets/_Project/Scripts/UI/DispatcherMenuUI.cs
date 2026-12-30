using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace CouchGuys.UI
{
    /// <summary>Client-local data binding for the saved world-space menu prefab.</summary>
    public sealed class DispatcherMenuUI : MonoBehaviour
    {
        [SerializeField] private Canvas m_canvas;
        [SerializeField] private CanvasGroup m_group;
        [SerializeField] private GameObject m_deliveriesPanel, m_shopPanel;
        [SerializeField] private DispatcherDeliveryButton[] m_deliveries;
        [SerializeField] private DispatcherDeliveryButton m_shopCardPrefab;
        [SerializeField] private Transform m_shopContent;
        [SerializeField] private ScrollRect m_shopScroll;
        [SerializeField] private TMP_Text m_funds, m_feedback;
        [SerializeField] private CouchDispatchUIStyle m_artwork;
        [SerializeField] private GearShopView m_gearShop;
        [Header("Delivery Purchase Action (optional)")]
        [SerializeField] private Button m_purchaseAction;
        [SerializeField] private TMP_Text m_purchaseLabel, m_purchasePrompt;
        [SerializeField] private Graphic m_purchaseSurface;
        [SerializeField] private GameObject m_keyboardKeycap, m_gamepadKeycap;
        [SerializeField, Min(0)] private float m_actionPadding = 16f, m_actionPromptWidth = 140f;
        [SerializeField] private Color m_actionColor = new Color32(255, 191, 71, 255);
        [SerializeField] private Color m_disabledActionColor = new Color32(65, 87, 104, 255);
        [SerializeField] private Color m_actionTextColor = new Color32(20, 41, 54, 255);
        [SerializeField] private Color m_disabledTextColor = new Color32(255, 243, 216, 255);
        [SerializeField] private string m_freeActionText = "ACCEPT FREE DELIVERY", m_paidActionText = "ACCEPT DELIVERY";
        [SerializeField, Tooltip("Show the selected job's upfront charge on the accept action.")]
        private bool m_includeActionFee;
        [Header("Inline delivery board")]
        [SerializeField] private TMP_Text m_deliveryHeading, m_feeDelta;
        [SerializeField] private AudioClip m_jobStarted, m_jobRejected;
        [SerializeField, Min(.1f)] private float m_resultSeconds = .95f;
        [SerializeField] private Color m_successTint = new Color32(137,230,165,255);
        [SerializeField] private Color m_errorTint = new Color32(255,130,117,255);
        private Coroutine m_deliveryResult;
        private string m_idleHeading;
        private Color m_idleTint;
        private DispatcherDeliveryButton m_focusedDelivery;
        private bool m_needsInitialFocus;
        private bool m_usingGamepad;
        private System.IDisposable m_inputSubscription;
        private void Awake()
        {
            if (m_deliveryHeading == null && m_purchaseAction == null) return;
            if (m_deliveryHeading != null)
            {
                m_idleHeading = m_deliveryHeading.text;
                m_idleTint = m_deliveryHeading.color;
            }
            foreach (var card in m_deliveries)
            {
                card.Focused += FocusDelivery;
                if (m_deliveryHeading != null) card.Rejected += OnRejected;
            }
            if (m_purchaseAction != null) m_purchaseAction.onClick.AddListener(AcceptDelivery);
        }
        private void OnEnable() { m_inputSubscription = InputSystem.onAnyButtonPress.Call(InputChanged); }
        private void OnDestroy()
        {
            foreach (var card in m_deliveries)
                if (card != null) { card.Focused -= FocusDelivery; card.Rejected -= OnRejected; }
        }
        private void InputChanged(InputControl control)
        {
            m_usingGamepad = control.device is Gamepad;
            if (m_purchasePrompt != null) m_purchasePrompt.text = m_usingGamepad ? "A" : "ENTER";
            if (m_gearShop != null) m_gearShop.SetInputDevice(m_usingGamepad);
            RefreshKeycaps();
        }
        private void FocusDelivery(DispatcherDeliveryButton card)
        {
            m_focusedDelivery = card;
            foreach (var delivery in m_deliveries) delivery.SetPurchaseFocus(delivery == card);
            RefreshPurchaseAction();
        }
        private void AcceptDelivery()
        {
            if (m_interactiveRequested && !IsConfirmingPurchase && SelectedCategory == 0) m_focusedDelivery?.Purchase();
        }
        private void RefreshPurchaseAction()
        {
            if (m_purchaseAction == null) return;
            bool available = m_focusedDelivery != null && m_focusedDelivery.Available;
            bool restoreDeliveryFocus = EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == m_purchaseAction.gameObject;
            m_purchaseAction.interactable = available;
            m_purchaseSurface.color = available ? m_actionColor : m_disabledActionColor;
            m_purchaseLabel.color = available ? m_actionTextColor : m_disabledTextColor;
            m_purchaseLabel.text = m_focusedDelivery == null ? "NO DELIVERIES AVAILABLE" : !available ?
                m_focusedDelivery.UnavailableReason : m_focusedDelivery.Price == "FREE" ? m_freeActionText : m_paidActionText;
            if (available && m_includeActionFee) m_purchaseLabel.text += $" · {m_focusedDelivery.Price}";
            m_purchasePrompt.gameObject.SetActive(available);
            float left = m_actionPadding + (available ? m_actionPromptWidth : 0f);
            var labelRect = m_purchaseLabel.rectTransform;
            labelRect.anchoredPosition = new Vector2(left, labelRect.anchoredPosition.y);
            labelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                ((RectTransform)m_purchaseAction.transform).rect.width - left - m_actionPadding);
            RefreshKeycaps();
            var nav = m_purchaseAction.navigation;
            nav.selectOnLeft = nav.selectOnUp = m_focusedDelivery != null ? m_focusedDelivery.Button : null;
            m_purchaseAction.navigation = nav;
            if (!available && restoreDeliveryFocus && m_focusedDelivery != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(m_focusedDelivery.gameObject);
        }
        private void RefreshKeycaps()
        {
            bool available = m_focusedDelivery != null && m_focusedDelivery.Available;
            if (m_keyboardKeycap != null) m_keyboardKeycap.SetActive(available && !m_usingGamepad);
            if (m_gamepadKeycap != null) m_gamepadKeycap.SetActive(available && m_usingGamepad);
        }
        [Header("Purchase Confirmation")]
        [SerializeField] private RectTransform m_menuContent;
        [SerializeField] private CanvasGroup m_contentGroup;
        [SerializeField] private TMP_Text m_confirmationText;
        [SerializeField, Min(0f)] private float m_confirmationSeconds = 2f;
        [SerializeField, Min(.01f)] private float m_confirmationTransitionSeconds = .18f;
        [SerializeField, Range(.1f, 1f)] private float m_confirmationScale = .75f;
        private readonly List<DispatcherDeliveryButton> m_shopCards = new();
        private Coroutine m_confirmation;
        private bool m_interactiveRequested = true;
        public bool IsConfirmingPurchase { get; private set; }
        public int SelectedCategory { get; private set; }

        public void ConfigureCamera(Camera camera) { m_canvas.worldCamera = camera; }
        public void SetInteractive(bool interactive)
        {
            m_interactiveRequested = interactive;
            if (m_group != null) m_group.interactable = m_group.blocksRaycasts = interactive && !IsConfirmingPurchase;
            if (m_gearShop != null) m_gearShop.SetInteractive(interactive && !IsConfirmingPurchase);
            if (interactive && !IsConfirmingPurchase && m_needsInitialFocus && SelectedCategory == 0 && m_focusedDelivery != null)
            {
                m_needsInitialFocus = false;
                EventSystem.current?.SetSelectedGameObject(m_focusedDelivery.gameObject);
            }
        }

        private void OnRejected(DispatcherDeliveryButton card) =>
            ShowDeliveryResult(System.Array.IndexOf(m_deliveries, card), false, "JOB LOCKED");

        public void ShowDeliveryResult(int tier, bool success, string message)
        {
            if (m_deliveryHeading == null || tier < 0 || tier >= m_deliveries.Length) return;
            if (m_deliveryResult != null) StopCoroutine(m_deliveryResult);
            var card = m_deliveries[tier];
            card.FlashResult(success, m_errorTint);
            m_deliveryHeading.color = success ? m_successTint : m_errorTint;
            m_deliveryHeading.text = message;
            m_feeDelta.text = success && card.Price != "FREE" ? "-" + card.Price : string.Empty;
            UIButtonAudio.PlayShopCue(success ? m_jobStarted : m_jobRejected, .6f);
            m_deliveryResult = StartCoroutine(RestoreDeliveryHeading());
        }

        private IEnumerator RestoreDeliveryHeading()
        {
            yield return new WaitForSecondsRealtime(m_resultSeconds);
            ResetDeliveryResult();
        }

        private void ResetDeliveryResult()
        {
            if (m_deliveryHeading == null) return;
            m_deliveryHeading.text = m_focusedDelivery != null ? m_idleHeading : "NO JOBS AVAILABLE";
            m_deliveryHeading.color = m_idleTint;
            m_feeDelta.text = string.Empty;
            m_deliveryResult = null;
        }

        public void ShowGearResult(string title, bool weapon, int price, bool success, string reason)
        {
            if (m_gearShop != null) m_gearShop.ShowResult(title, weapon, price, success, reason);
        }

        public void ShowPurchaseConfirmation(string message)
        {
            if (m_confirmation != null) StopCoroutine(m_confirmation);
            IsConfirmingPurchase = true;
            SetInteractive(m_interactiveRequested);
            m_confirmationText.text = message;
            m_confirmationText.gameObject.SetActive(true);
            m_confirmation = StartCoroutine(PurchaseConfirmation());
        }

        private IEnumerator PurchaseConfirmation()
        {
            yield return AnimateConfirmation(true);
            yield return new WaitForSecondsRealtime(m_confirmationSeconds);
            yield return AnimateConfirmation(false);
            m_confirmationText.gameObject.SetActive(false);
            IsConfirmingPurchase = false;
            m_confirmation = null;
            SetInteractive(m_interactiveRequested);
        }

        private IEnumerator AnimateConfirmation(bool showing)
        {
            Vector3 startScale = m_menuContent.localScale;
            Vector3 targetScale = Vector3.one * (showing ? m_confirmationScale : 1f);
            float startAlpha = m_contentGroup.alpha, startTextAlpha = m_confirmationText.alpha;
            float elapsed = 0f;
            while (elapsed < m_confirmationTransitionSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / m_confirmationTransitionSeconds));
                m_menuContent.localScale = Vector3.Lerp(startScale, targetScale, t);
                m_contentGroup.alpha = Mathf.Lerp(startAlpha, showing ? 0f : 1f, t);
                m_confirmationText.alpha = Mathf.Lerp(startTextAlpha, showing ? 1f : 0f, t);
                yield return null;
            }
            m_menuContent.localScale = targetScale;
            m_contentGroup.alpha = showing ? 0f : 1f;
            m_confirmationText.alpha = showing ? 1f : 0f;
        }

        private void OnDisable()
        {
            m_inputSubscription?.Dispose();m_inputSubscription = null;
            StopAllCoroutines();
            ResetDeliveryResult();
            m_confirmation = null;
            IsConfirmingPurchase = false;
            if (m_menuContent != null) m_menuContent.localScale = Vector3.one;
            if (m_contentGroup != null) m_contentGroup.alpha = 1f;
            if (m_confirmationText != null) { m_confirmationText.alpha = 0f; m_confirmationText.gameObject.SetActive(false); }
            SetInteractive(m_interactiveRequested);
        }

        public void Bind(IReadOnlyList<DialogueShopCategory> categories, int funds, string feedback)
        {
            if (m_gearShop != null && m_gearShop.HasPreview) m_gearShop.SetBalance(m_funds, funds);
            else if (m_deliveryHeading != null) m_funds.text = $"${funds:N0}";
            else m_funds.text = m_purchaseAction != null || m_gearShop != null ? $"TEAM CASH  <b>${funds:N0}</b>" : $"TEAM ${funds:N0}";
            if (!string.IsNullOrWhiteSpace(feedback)) m_feedback.text = feedback;
            var options = categories.Count > 0 ? categories[0].Options : null;
            for (int i = 0; i < m_deliveries.Length; i++)
            {
                bool visible = options != null && i < options.Count;
                m_deliveries[i].gameObject.SetActive(visible);
                if (visible) m_deliveries[i].Bind(options[i], ShowNotice);
            }
            if (m_purchaseAction != null || m_deliveryHeading != null)
            {
                if (m_focusedDelivery == null || !m_focusedDelivery.gameObject.activeSelf)
                {
                    m_focusedDelivery = System.Array.Find(m_deliveries, card => card.gameObject.activeSelf);
                    m_needsInitialFocus = m_focusedDelivery != null;
                }
                if (m_focusedDelivery != null) FocusDelivery(m_focusedDelivery); else RefreshPurchaseAction();
            }
            if (m_deliveryHeading != null)
            {
                if (m_deliveryResult == null)
                    m_deliveryHeading.text = m_focusedDelivery != null ? m_idleHeading : "NO JOBS AVAILABLE";
                return;
            }
            options = categories.Count > 1 ? categories[1].Options : null;
            if (m_gearShop != null) { m_gearShop.Bind(options, ShowNotice); return; }
            int count = options != null ? options.Count : 0;
            // Instantiate the saved reusable card; never construct a UI hierarchy at runtime.
            while (m_shopCards.Count < count) m_shopCards.Add(Instantiate(m_shopCardPrefab, m_shopContent));
            for (int i = 0; i < m_shopCards.Count; i++)
            {
                m_shopCards[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                var option = options[i];
                string icon = option.Group == "Weapons" ? "WeaponsIcon" : option.Group == "Upgrades" ? "UpgradeCrate" : "TruckIcon";
                m_shopCards[i].Bind(option, ShowNotice, m_artwork != null ? m_artwork.Get(icon) : null);
            }
        }

        public void ShowNotice(string text) { m_feedback.text = text; }
        public void ShowCategory(int index)
        {
            SelectedCategory = index == 1 ? 1 : 0;
            m_deliveriesPanel.SetActive(SelectedCategory == 0);
            m_shopPanel.SetActive(SelectedCategory == 1);
            if (SelectedCategory == 1) m_shopScroll.verticalNormalizedPosition = 1f;
            if (SelectedCategory == 1 && m_gearShop != null) m_gearShop.Show();
            if (m_purchaseAction != null || m_deliveryHeading != null)
            {
                m_needsInitialFocus = SelectedCategory == 0;
                if (SelectedCategory == 0 && m_focusedDelivery != null) FocusDelivery(m_focusedDelivery);
            }
        }
    }
}
