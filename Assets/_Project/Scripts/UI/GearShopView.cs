using System.Collections;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Tabs and state binding for saved shop controls. Only instantiates the saved row prefab.</summary>
    public sealed class GearShopView : MonoBehaviour
    {
        [SerializeField] private DispatcherMenuUI m_owner;
        [SerializeField] private DispatcherDeliveryButton m_rowPrefab;
        [SerializeField] private RectTransform m_content;
        [SerializeField] private ScrollRect m_scroll;
        [SerializeField] private Scrollbar m_scrollbar;
        [SerializeField] private Button m_weaponsTab, m_itemsTab, m_buy;
        [SerializeField] private GameObject m_weaponsUnderline, m_itemsUnderline;
        [SerializeField] private GameObject m_moreBelow, m_bottomArrow, m_empty, m_keyboardKeycap, m_gamepadKeycap;
        [SerializeField] private TMP_Text m_buyLabel, m_keyLabel, m_note;
        [SerializeField] private Graphic m_buySurface;
        [SerializeField] private Color m_actionColor = new Color32(255,191,71,255), m_disabledColor = new Color32(65,87,104,255);
        [SerializeField] private Color m_actionTextColor = new Color32(20,41,54,255), m_disabledTextColor = new Color32(255,243,216,255);
        [SerializeField] private string m_weaponAction = "BUY & EQUIP", m_itemAction = "BUY ITEM";
        [SerializeField] private string m_weaponNote = "Equips immediately. Previous weapon drops nearby.";
        [SerializeField] private string m_itemNote = "Use from an item slot.";
        [SerializeField] private string m_emptyMessage = "NO ITEMS AVAILABLE";
        [Header("Selected gear")]
        [SerializeField] private Image m_preview;
        [SerializeField] private TMP_Text m_previewTitle, m_effect, m_unavailable;
        [Header("Inline purchase feedback")]
        [SerializeField] private TMP_Text m_receipt, m_debit;
        [SerializeField] private AudioClip m_successClip, m_errorClip;
        [SerializeField, Range(0, 1)] private float m_cueVolume = .6f;
        [SerializeField, Min(.1f)] private float m_receiptDuration = .8f;
        [SerializeField, Min(0)] private float m_balanceDuration = .18f;
        [SerializeField] private Color m_successColor = new Color32(137,230,165,255);
        [SerializeField] private Color m_errorColor = new Color32(255,130,117,255);
        private Coroutine m_receiptAnimation, m_balanceAnimation;
        private string m_lastItem, m_resultTitle;
        private Color m_effectColor;
        private int m_quantity, m_balance, m_displayed;
        private bool m_hasBalance;
        public bool HasPreview => m_preview != null;
        [Header("Optional single-category shop")]
        [SerializeField] private bool m_singleCategory;
        [SerializeField] private string m_categoryGroup = "Vehicles", m_categoryAction = "BUY VEHICLE";
        [SerializeField] private string m_categoryNote = "Spawns in a clear space near the vehicle bay.";
        [SerializeField] private TMP_Text m_catalogueCount;
        [Serializable] private struct Presentation
        {
            public string Title;
            public Sprite MissingIcon;
            public string Summary;
        }
        [SerializeField] private Presentation[] m_presentations = Array.Empty<Presentation>();
        [SerializeField, Min(0)] private float m_actionPadding = 16, m_keyWidth = 140;
        private readonly List<DialogueShopOption> m_options = new(), m_filtered = new();
        private readonly List<DispatcherDeliveryButton> m_rows = new();
        private readonly string[] m_rememberedTitle = new string[2];
        private DispatcherDeliveryButton m_selected;
        private Action<string> m_notice;
        private int m_tab;
        private bool m_interactive, m_pendingFocus, m_gamepad;
        public int ActiveTab => m_tab;
        public IReadOnlyList<DispatcherDeliveryButton> Rows => m_rows;
        public ScrollRect Scroll => m_scroll;

        private void Awake()
        {
            if (m_effect != null) m_effectColor = m_effect.color;
            m_weaponsTab.onClick.AddListener(() => SelectTab(0));
            m_itemsTab.onClick.AddListener(() => SelectTab(1));
            if (m_buy != null) m_buy.onClick.AddListener(Buy);
            m_scroll.onValueChanged.AddListener(Scrolled);
        }
        private void OnDestroy()
        {
            foreach (var row in m_rows)
                if (row != null) { row.Focused -= Focus; row.Rejected -= OnRejected; }
            if (m_scroll != null) m_scroll.onValueChanged.RemoveListener(Scrolled);
        }
        public void Bind(IReadOnlyList<DialogueShopOption> options, Action<string> notice)
        {
            m_notice = notice;
            m_options.Clear();
            if (options != null) for (int i=0;i<options.Count;i++) m_options.Add(options[i]);
            RefreshTab(false);
        }
        public void Show()
        {
            m_scroll.StopMovement();m_scroll.verticalNormalizedPosition = 1;
            m_pendingFocus = true;
            UpdateScrollAffordance();
        }
        public void SelectTab(int index)
        {
            if (!m_interactive || m_owner.IsConfirmingPurchase) return;
            m_notice?.Invoke(string.Empty);
            m_tab = index == 1 ? 1 : 0;
            RefreshTab(true);
            SetInteractive(true);
        }
        public void SetInputDevice(bool gamepad)
        {
            if (m_buy == null) return;
            m_gamepad = gamepad;m_keyLabel.text = gamepad ? "A" : "ENTER";
            UpdateKeycaps();
        }
        public void SetInteractive(bool interactive)
        {
            m_interactive = interactive;
            if (!interactive || !m_pendingFocus || !m_scroll.gameObject.activeInHierarchy) return;
            m_pendingFocus = false;
            EventSystem.current?.SetSelectedGameObject(m_selected != null ? m_selected.gameObject : m_singleCategory ? null : CurrentTab.gameObject);
            if (m_selected != null) EnsureVisible(m_selected);
        }
        private Button CurrentTab => m_tab == 0 ? m_weaponsTab : m_itemsTab;
        private void RefreshTab(bool resetScroll)
        {
            m_filtered.Clear();
            foreach (var option in m_options)
                if (m_singleCategory ? option.Group == m_categoryGroup : (option.Group == "Weapons") == (m_tab == 0)) m_filtered.Add(Present(option));
            m_filtered.Sort((a,b)=>
            {
                int price=(a.PriceValue<0?int.MaxValue:a.PriceValue).CompareTo(b.PriceValue<0?int.MaxValue:b.PriceValue);
                return price!=0?price:string.Compare(a.Title,b.Title,StringComparison.Ordinal);
            });
            while (m_rows.Count < m_filtered.Count)
            {
                var row = Instantiate(m_rowPrefab, m_content);
                row.Focused += Focus;
                if (HasPreview) row.Rejected += OnRejected;
                m_rows.Add(row);
            }
            string selectedTitle = m_rememberedTitle[m_tab];
            m_selected = null;
            for (int i=0;i<m_rows.Count;i++)
            {
                bool visible = i<m_filtered.Count;
                m_rows[i].gameObject.SetActive(visible);
                if (!visible) continue;
                // The supplied catalogue sprite is used directly, without replacement or tinting.
                m_rows[i].Bind(m_filtered[i], m_notice);
                if (m_selected == null || m_filtered[i].Title == selectedTitle) m_selected = m_rows[i];
                if (m_filtered[i].Title == selectedTitle) selectedTitle = null;
            }
            m_weaponsUnderline.SetActive(m_tab == 0 && (!m_singleCategory || HasPreview));
            m_itemsUnderline.SetActive(!m_singleCategory && m_tab == 1);
            m_note.text = m_singleCategory ? m_categoryNote : m_tab == 0 ? m_weaponNote : m_itemNote;
            if (m_singleCategory && m_catalogueCount != null) m_catalogueCount.text = $"{m_filtered.Count} VEHICLES";
            m_empty.SetActive(m_filtered.Count == 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(m_content);
            if (resetScroll) {m_scroll.StopMovement();m_scroll.verticalNormalizedPosition = 1;}
            foreach (var row in m_rows) row.SetPurchaseFocus(row == m_selected);
            RefreshAction();
            ConfigureNavigation();
            var current=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            m_pendingFocus |= resetScroll || current==null || !current.activeInHierarchy;
            UpdateScrollAffordance();
        }
        private void ConfigureNavigation()
        {
            if (m_singleCategory)
            {
                var buy = m_buy != null && m_buy.interactable ? m_buy : null;
                for(int i=0;i<m_filtered.Count;i++)
                    m_rows[i].Button.navigation=new Navigation{mode=Navigation.Mode.Explicit,
                        selectOnUp=i>0?m_rows[i-1].Button:null,
                        selectOnDown=i+1<m_filtered.Count?m_rows[i+1].Button:buy,
                        selectOnRight=buy};
                if (m_buy != null) m_buy.navigation=new Navigation{mode=Navigation.Mode.Explicit,
                    selectOnUp=m_selected!=null?m_selected.Button:null,selectOnLeft=m_selected!=null?m_selected.Button:null};
                return;
            }
            var action = m_buy != null && m_buy.interactable ? m_buy : null;
            for (int i=0;i<m_filtered.Count;i++)
            {
                var nav = new Navigation{mode=Navigation.Mode.Explicit,
                    selectOnUp=i==0?CurrentTab:m_rows[i-1].Button,
                    selectOnDown=i+1<m_filtered.Count?m_rows[i+1].Button:action != null ? action : CurrentTab,
                    selectOnLeft=CurrentTab,selectOnRight=action};
                m_rows[i].Button.navigation=nav;
            }
            m_weaponsTab.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnRight=m_itemsTab,selectOnDown=m_selected!=null?m_selected.Button:null};
            m_itemsTab.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=m_weaponsTab,selectOnDown=m_selected!=null?m_selected.Button:null};
            if (m_buy != null) m_buy.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=m_selected!=null?m_selected.Button:CurrentTab,selectOnLeft=m_selected!=null?m_selected.Button:CurrentTab};
        }
        private void Focus(DispatcherDeliveryButton row)
        {
            if (!row.gameObject.activeInHierarchy) return;
            if(m_selected!=row)m_notice?.Invoke(string.Empty);
            m_selected = row;
            int index=m_rows.IndexOf(row);
            if (index>=0 && index<m_filtered.Count) m_rememberedTitle[m_tab]=m_filtered[index].Title;
            foreach (var candidate in m_rows) candidate.SetPurchaseFocus(candidate==row);
            RefreshAction();ConfigureNavigation();EnsureVisible(row);
        }
        private void RefreshAction()
        {
            bool available=m_selected!=null && m_selected.Available;
            if (HasPreview)
            {
                var option = m_selected != null ? m_filtered[m_rows.IndexOf(m_selected)] : default;
                m_preview.sprite = option.Icon;
                m_preview.enabled = option.Icon != null;
                m_previewTitle.text = option.Title ?? string.Empty;
                m_effect.text = (m_tab == 1 ? option.Description : option.Price) ?? string.Empty;
                m_effect.color = m_tab == 0 && option.VisualState == DialogueShopVisualState.Unaffordable
                    ? m_errorColor : m_effectColor;
                if (m_singleCategory) m_note.text = option.Description ?? string.Empty;
                m_note.enabled = m_selected != null;
                if (m_unavailable != null)
                {
                    m_unavailable.enabled = m_resultTitle == null || m_resultTitle != option.Title;
                    string reason = m_selected == null || available ? string.Empty : option.UnavailableReason;
                    m_unavailable.text = ShortReason(reason);
                }
            }
            if (m_buy == null) return;
            bool restoreFocus=EventSystem.current!=null && EventSystem.current.currentSelectedGameObject==m_buy.gameObject;
            m_buy.interactable=available;
            m_buySurface.color=available?m_actionColor:m_disabledColor;
            m_buyLabel.color=available?m_actionTextColor:m_disabledTextColor;
            m_buyLabel.text=m_selected==null?m_emptyMessage:!available?m_selected.UnavailableReason:
                $"{(m_singleCategory?m_categoryAction:m_tab==0?m_weaponAction:m_itemAction)} · {m_selected.Price}";
            m_keyLabel.gameObject.SetActive(available);
            float left=m_actionPadding+(available?m_keyWidth:0);
            var rect=m_buyLabel.rectTransform;
            rect.anchoredPosition=new Vector2(left,rect.anchoredPosition.y);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,((RectTransform)m_buy.transform).rect.width-left-m_actionPadding);
            UpdateKeycaps();
            if (!available && restoreFocus) EventSystem.current.SetSelectedGameObject(m_selected!=null?m_selected.gameObject:m_singleCategory?null:CurrentTab.gameObject);
        }
        private DialogueShopOption Present(DialogueShopOption option)
        {
            if (!m_singleCategory) return option;
            foreach(var presentation in m_presentations)
                if(presentation.Title==option.Title)
                    return new DialogueShopOption(option.Title,string.IsNullOrWhiteSpace(presentation.Summary)?option.Description:presentation.Summary,
                        option.Price,option.Reward,option.Colour,option.Available,option.UnavailableReason,option.Selected,
                        option.Icon!=null?option.Icon:presentation.MissingIcon,option.Group,option.VisualState,option.PriceValue);
            return option;
        }
        private void UpdateKeycaps()
        {
            bool available=m_selected!=null && m_selected.Available;
            m_keyboardKeycap.SetActive(available && !m_gamepad);m_gamepadKeycap.SetActive(available && m_gamepad);
        }
        private void Buy()
        {
            if(m_interactive && !m_owner.IsConfirmingPurchase && m_selected!=null && m_selected.Available)m_selected.Purchase();
        }
        public void SetBalance(TMP_Text label, int funds)
        {
            if (m_hasBalance && m_balance == funds) return;
            if (m_balanceAnimation != null) StopCoroutine(m_balanceAnimation);
            m_balance = funds;
            if (!m_hasBalance || !isActiveAndEnabled || GameSettings.ReducedMotion || m_balanceDuration <= 0)
            {
                m_hasBalance = true;
                m_displayed = funds;
                label.text = $"${funds:N0}";
                return;
            }
            m_balanceAnimation = StartCoroutine(CountBalance(label));
        }

        private IEnumerator CountBalance(TMP_Text label)
        {
            int start = m_displayed;
            for (float t = 0; t < m_balanceDuration; t += Time.unscaledDeltaTime)
            {
                int value = Mathf.RoundToInt(Mathf.SmoothStep(start, m_balance, t / m_balanceDuration));
                if (value != m_displayed)
                {
                    m_displayed = value;
                    label.text = $"${value:N0}";
                }
                yield return null;
            }
            m_displayed = m_balance;
            label.text = $"${m_balance:N0}";
            m_balanceAnimation = null;
        }

        private static string ShortReason(string reason) =>
            reason == "Cannot carry this item (inventory full or player unavailable)"
                ? "Inventory full or player unavailable" : reason;

        private void OnRejected(DispatcherDeliveryButton row)
        {
            int index = m_rows.IndexOf(row);
            if (index >= 0 && index < m_filtered.Count)
                ShowResult(m_filtered[index].Title, m_tab == 0, 0, false, row.UnavailableReason);
        }

        public void ShowResult(string title, bool weapon, int price, bool success, string reason)
        {
            if (m_receipt == null || !isActiveAndEnabled) return;
            if (m_receiptAnimation != null) StopCoroutine(m_receiptAnimation);
            m_resultTitle = title;
            if (m_unavailable != null) m_unavailable.enabled = m_previewTitle.text != title;
            m_quantity = success && !weapon && m_lastItem == title ? m_quantity + 1 : 1;
            m_lastItem = success && !weapon ? title : null;
            string count = m_quantity > 1 ? $" \u00D7{m_quantity}" : string.Empty;
            if (!success) reason = ShortReason(reason);
            m_receipt.color = success ? m_successColor : m_errorColor;
            m_receipt.text = success ? $"{(weapon ? "EQUIPPED" : "BOUGHT")}{count}\n{title}" :
                string.IsNullOrWhiteSpace(reason) ? "Purchase failed" : reason;
            m_debit.text = success && price > 0 ? $"-${(long)price * m_quantity:N0}" : string.Empty;
            m_debit.alpha = 1;
            if (m_singleCategory || weapon == (m_tab == 0))
            {
                int index = m_filtered.FindIndex(option => option.Title == title);
                if (index >= 0) m_rows[index].FlashResult(success, m_errorColor);
            }
            UIButtonAudio.PlayShopCue(success ? m_successClip : m_errorClip, m_cueVolume);
            m_receiptAnimation = StartCoroutine(FadeReceipt());
        }

        private IEnumerator FadeReceipt()
        {
            for (float t = 0; t < m_receiptDuration; t += Time.unscaledDeltaTime)
            {
                float alpha = GameSettings.ReducedMotion ? 1 : 1 - Mathf.InverseLerp(.7f, 1, t / m_receiptDuration);
                m_receipt.alpha = m_debit.alpha = alpha;
                yield return null;
            }
            m_receipt.text = m_debit.text = string.Empty;
            m_lastItem = m_resultTitle = null;
            if (m_unavailable != null) m_unavailable.enabled = true;
            m_receiptAnimation = null;
        }

        private void EnsureVisible(DispatcherDeliveryButton row)
        {
            var rect=(RectTransform)row.transform;
            float top=-rect.anchoredPosition.y, bottom=top+rect.rect.height;
            float offset=m_content.anchoredPosition.y, height=m_scroll.viewport.rect.height;
            float target=top<offset?top:bottom>offset+height?bottom-height:offset;
            float maximum=Mathf.Max(0,m_content.rect.height-height);
            int index=m_rows.IndexOf(row);
            if(index==0)target=0;
            else if(index==m_filtered.Count-1)target=maximum;
            target=Mathf.Clamp(target,0,maximum);
            if(!Mathf.Approximately(offset,target))
            {m_scroll.StopMovement();m_content.anchoredPosition=new Vector2(m_content.anchoredPosition.x,target);}
            UpdateScrollAffordance();
        }
        private void Scrolled(Vector2 value)=>UpdateScrollAffordance();
        private void UpdateScrollAffordance()
        {
            bool overflow=m_filtered.Count>0 && m_content.rect.height>m_scroll.viewport.rect.height+1;
            bool more=overflow && m_scroll.verticalNormalizedPosition>.01f;
            m_scrollbar.gameObject.SetActive(overflow);
            if (m_moreBelow != null) m_moreBelow.SetActive(more);
            m_bottomArrow.SetActive(more);
        }
    }
}
