using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed class PlayerWeaponHudView : MonoBehaviour
    {
        [Header("Speed boost")]
        [SerializeField] private GameObject m_speedBoostPanel;
        [SerializeField] private Image m_speedBoostFill;
        public void PresentSpeedBoost(float fraction)
        {
            if (m_speedBoostPanel == null) return;
            bool visible = fraction > 0f;
            if (m_speedBoostPanel.activeSelf != visible) m_speedBoostPanel.SetActive(visible);
            if (m_speedBoostFill != null) m_speedBoostFill.fillAmount = Mathf.Clamp01(fraction);
        }

        [Header("Delivery completion")]
        [SerializeField] private CouchGuys.Feedback.DeliveryRewardView m_deliveryReward;
        public void PresentDeliverySuccess(int id, int reward) => m_deliveryReward?.Delivery(id, reward);

        [Header("Vehicle visibility")]
        [Tooltip("Only stamina and item slots hide while mounted on a hoverboard.")]
        [SerializeField] private CanvasGroup[] m_hideInVehicle;
        [Tooltip("Only stamina and item slots hide while in a truck.")]
        [SerializeField] private CanvasGroup[] m_hideInTruck;
        private bool m_inVehicle;
        private CanvasGroup[] m_hiddenVehiclePanels;
        private float[] m_previousAlphas;
        private bool[] m_previousInteractions, m_previousRaycasts;

        public void PresentVehicleMode(bool mounted, bool inTruck = true)
        {
            CanvasGroup[] panels = inTruck ? m_hideInTruck : m_hideInVehicle;
            if (mounted == m_inVehicle && (!mounted || panels == m_hiddenVehiclePanels)) return;
            // Restore the previous mount's exact state before switching or leaving it.
            if (m_inVehicle && m_hiddenVehiclePanels != null)
                for (int i = 0; i < m_hiddenVehiclePanels.Length; i++)
                {
                    CanvasGroup panel = m_hiddenVehiclePanels[i];
                    if (panel == null) continue;
                    panel.alpha = m_previousAlphas[i];
                    panel.interactable = m_previousInteractions[i];
                    panel.blocksRaycasts = m_previousRaycasts[i];
                }
            m_inVehicle = mounted;
            m_hiddenVehiclePanels = mounted ? panels : null;
            if (!mounted || panels == null) return;
            m_previousAlphas = new float[panels.Length];
            m_previousInteractions = new bool[panels.Length];
            m_previousRaycasts = new bool[panels.Length];
            for (int i = 0; i < panels.Length; i++)
            {
                CanvasGroup panel = panels[i];
                if (panel == null) continue;
                m_previousAlphas[i] = panel.alpha;
                m_previousInteractions[i] = panel.interactable;
                m_previousRaycasts[i] = panel.blocksRaycasts;
                panel.alpha = 0f;
                panel.interactable = false;
                panel.blocksRaycasts = false;
            }
        }

        [Header("Mounted vehicle health (shared truck / hoverboard panel)")]
        [SerializeField] private GameObject m_truckHealthPanel;
        [SerializeField] private PlayerStatusBar m_truckHealthBar;
        [SerializeField] private GameObject m_truckCriticalWarning;

        public void PresentTruckHealth(bool mounted, float fraction, float criticalThreshold)
        {
            if (m_truckHealthPanel == null) return;
            if (m_truckHealthPanel.activeSelf != mounted) m_truckHealthPanel.SetActive(mounted);
            if (!mounted) return;
            fraction = Mathf.Clamp01(fraction);
            bool critical = fraction <= Mathf.Clamp01(criticalThreshold);
            if (m_truckHealthBar != null) m_truckHealthBar.SetValue(fraction);
            if (m_truckCriticalWarning != null && m_truckCriticalWarning.activeSelf != critical)
                m_truckCriticalWarning.SetActive(critical);
        }

        public void PresentHoverboardHealth(bool mounted, float fraction, float criticalThreshold) =>
            PresentTruckHealth(mounted, fraction, criticalThreshold);

        [SerializeField] public InteractionPromptView m_interactionPrompt;
        [SerializeField] public RectTransform m_minimapRoot;
        [Tooltip("Decorative frame only; adjust its RectTransform independently of the live map.")]
        [SerializeField] public Image m_minimapFrame;
        [SerializeField] public RectTransform m_expandedMapRoot;
        [SerializeField] public Text m_healthText;
        [SerializeField] public DownedHudView m_downedPanel;
        [SerializeField] public Text m_deliveryTitle;
        [SerializeField] public Text m_deliveryDetail;
        [SerializeField] public Text m_deliveryDistance;
        [SerializeField] public Text m_currencyText;
        [SerializeField] public Image m_currencyHolder;
        [SerializeField] public Image m_currencySymbol;
        [SerializeField] public TMP_Text m_timerText;
        [SerializeField] public Text m_failureText;
        [SerializeField] private CanvasGroup m_failureGroup;
        [SerializeField, Min(0.1f)] private float m_failureDuration = 2.62f;
        [SerializeField, Min(0.01f)] private float m_failureEntrance = 0.77f;
        [SerializeField, Min(0.01f)] private float m_failureFade = 0.22f;
        [SerializeField, Min(0f)] private float m_failureBounce = 48f;
        private Vector2? m_failureRest;

        public bool PresentFailure(float elapsed, bool reducedMotion)
        {
            if (elapsed >= m_failureDuration)
            {
                m_failureText.gameObject.SetActive(false);
                return false;
            }

            RectTransform rect = m_failureText.rectTransform;
            m_failureRest ??= rect.anchoredPosition;
            float t = reducedMotion ? 1f : Mathf.Clamp01(elapsed / m_failureEntrance);
            float lift = 0f;
            float squash = 0f;
            if (t < 0.39f)
            {
                float fall = t / 0.39f;
                float drop = ((RectTransform)rect.parent).rect.height * (1f - rect.anchorMax.y) + rect.rect.height * 0.6f;
                lift = drop * (1f - fall * fall);
                squash = -0.09f * fall;
            }
            else if (t < 0.47f)
                squash = Mathf.Lerp(-0.09f, 0.24f, (t - 0.39f) / 0.08f);
            else if (t < 0.82f)
            {
                float rebound = (t - 0.47f) / 0.35f;
                lift = m_failureBounce * 4f * rebound * (1f - rebound);
                squash = Mathf.Lerp(0.24f, -0.05f, rebound * 5f);
            }
            else if (t < 1f)
            {
                float settle = (t - 0.82f) / 0.18f;
                squash = settle < 0.3f ? Mathf.Lerp(-0.05f, 0.065f, settle / 0.3f)
                    : Mathf.Lerp(0.065f, 0f, (settle - 0.3f) / 0.7f);
            }

            // Keep the lettering grounded while it compresses.
            rect.anchoredPosition = m_failureRest.Value + Vector2.up * (lift - squash * m_failureText.fontSize * 0.35f);
            rect.localScale = new Vector3(1f + squash * 0.38f, 1f - squash, 1f);
            m_failureGroup.alpha = Mathf.Clamp01((m_failureDuration - elapsed) / m_failureFade);
            if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
            return true;
        }

        [SerializeField] public Text m_ammoText;
        [SerializeField] public Slider m_grappleChargeSlider;
        [SerializeField] public PlayerStatusBar m_healthBar;
        [SerializeField] public PlayerStatusBar m_staminaBar;
        [SerializeField] public Image m_timerFill;
        [SerializeField] public GameObject m_timerPanel;
        [SerializeField] public CouchGuys.Gameplay.Shop.ShopCatalogue m_itemCatalogue;
        [SerializeField] public Image[] m_slotIcons;
        [SerializeField] public Image[] m_slotBackgrounds;
        [SerializeField] public Outline[] m_slotOutlines;
        [SerializeField] public GameObject m_ammoPanel;

        [SerializeField] public Sprite m_deliveryCouchSprite;
        [SerializeField] public DeliveryTimerHudView m_deliveryTimerTemplate;
        [Tooltip("Content area inside the saved deliveries frame.")]
        [SerializeField] public RectTransform m_deliveryTimerContent;
        [SerializeField] public RectTransform m_deliveryTimerFrame;
        [Tooltip("Space above and below delivery entries, in canvas units.")]
        [SerializeField] public Vector2 m_deliveryTimerVerticalPadding = new(50f, 20f);
        [SerializeField, Min(0f)] public float m_deliveryTimerEmptyHeight = 54f;
        [SerializeField] public TMP_Text m_deliveryCount;
        [SerializeField] public GameObject m_deliveryEmptyState;
        [SerializeField, Min(0f)] public float m_deliveryTimerSpacing = 4f;
        [SerializeField, Min(0f)] public float m_deliveryTimerBottomMargin = 204f;

        [SerializeField] private GameObject[] m_emptySlots;

        public void ShowEmptySlot(int slot, bool empty)
        {
            if (m_emptySlots == null || slot >= m_emptySlots.Length) return;
            var dot = m_emptySlots[slot];
            if (dot != null && dot.activeSelf != empty) dot.SetActive(empty);
        }

        [Header("Currency feedback")]
        [SerializeField] private CashGainGraphic m_cashGain;
        public void ShowCashGain(int before, int gain)
        {
            if (m_cashGain != null && isActiveAndEnabled) m_cashGain.Collect(before, gain);
        }

        [Tooltip("Seconds to count to a new balance. Zero applies it immediately.")]
        [SerializeField, Min(0f)] private float m_currencyAnimationDuration = 0.5f;
        [Tooltip("Peak text scale relative to its authored scale.")]
        [SerializeField, Range(1f, 1.3f)] private float m_currencyPulseScale = 1.1f;
        [SerializeField] private Color m_currencyIncreaseColour = new(0.2f, 1f, 0.3f, 1f);
        [SerializeField] private Color m_currencyDecreaseColour = new(1f, 0.25f, 0.2f, 1f);
        private bool m_currencyInitialized;
        private double m_currencyFrom, m_currencyDisplay, m_currencyTarget;
        private float m_currencyElapsed;
        private Color m_currencyBaseColour;
        private Vector3 m_currencyBaseScale;

        public void PresentCurrency(int amount, float deltaTime)
        {
            if (m_currencyText == null) return;
            bool reduced = CouchGuys.UI.GameSettings.ReducedMotion;
            double target = amount;
            if (m_cashGain != null && m_cashGain.gameObject.activeSelf)
            {
                int held = m_cashGain.Advance(amount, deltaTime, m_currencyText.rectTransform, reduced);
                // The balance can arrive before the pickup RPC. Hold the exact in-progress
                // value instead of rewinding it. Only the real balance can pull it down.
                target = System.Math.Min(amount, System.Math.Max(held, m_currencyDisplay));
            }
            if (!m_currencyInitialized)
            {
                // Show the initial balance without treating HUD creation as a gain.
                m_currencyInitialized = true;
                m_currencyBaseColour = m_currencyText.color;
                m_currencyBaseScale = m_currencyText.rectTransform.localScale;
                m_currencyFrom = m_currencyDisplay = m_currencyTarget = target;
                m_currencyElapsed = m_currencyAnimationDuration;
                m_currencyText.text = $"$ {target:N0}";
                return;
            }

            if (target != m_currencyTarget)
            {
                m_currencyFrom = m_currencyDisplay;
                m_currencyTarget = target;
                m_currencyElapsed = target == m_currencyFrom ? m_currencyAnimationDuration : 0f;
            }
            else if (m_currencyElapsed >= m_currencyAnimationDuration) return;

            m_currencyElapsed += Mathf.Max(0f, deltaTime);
            float t = m_currencyAnimationDuration > 0f
                ? Mathf.Clamp01(m_currencyElapsed / m_currencyAnimationDuration) : 1f;
            float eased = Mathf.SmoothStep(0f, 1f, t);
            m_currencyDisplay = m_currencyFrom + (m_currencyTarget - m_currencyFrom) * eased;
            int displayed = (int)System.Math.Round(m_currencyDisplay, System.MidpointRounding.AwayFromZero);
            string label = $"$ {displayed:N0}";
            if (m_currencyText.text != label) m_currencyText.text = label;

            bool changing = t < 1f && m_currencyFrom != m_currencyTarget;
            Color colour = m_currencyTarget > m_currencyFrom ? m_currencyIncreaseColour : m_currencyDecreaseColour;
            colour.a = m_currencyBaseColour.a;
            m_currencyText.color = changing ? colour : m_currencyBaseColour;
            float pulse = changing && !reduced ? Mathf.Sin(t * Mathf.PI) : 0f;
            m_currencyText.rectTransform.localScale = m_currencyBaseScale *
                Mathf.Lerp(1f, m_currencyPulseScale, pulse);
        }

        [Header("Delivery timer")]
        [SerializeField] private Color m_timerFillColour = new(0.05f, 0.9f, 1f, 1f);
        [SerializeField] private Color m_timerCountdownColour = new(1f, 0.7f, 0.08f, 1f);
        [SerializeField, Range(0f, 1f)] private float m_timerWarningThreshold = 0.3f;
        [SerializeField, Range(0f, 1f)] private float m_timerCriticalThreshold = 0.1f;
        [SerializeField] private Color m_timerWarningColour = new(1f, 0.42f, 0.06f, 1f);
        [SerializeField] private Color m_timerCriticalColour = new(1f, 0.15f, 0.1f, 1f);
        [SerializeField, Range(0f, 0.5f)] private float m_timerPulseIntensity = 0.18f;
        [Tooltip("Critical fill pulses per second.")]
        [SerializeField, Min(0f)] private float m_timerPulseSpeed = 2f;
        [Tooltip("Visual response to network ticks; zero disables smoothing.")]
        [SerializeField, Min(0f)] private float m_timerFillResponse = 18f;

        public void PresentDeliveryTimer(float ratio, bool reset)
            => PresentDeliveryTimer(ratio, reset, m_timerFill, m_timerText);

        public void PresentDeliveryTimer(float ratio, bool reset, Image fill, TMP_Text countdown)
        {
            ratio = Mathf.Clamp01(ratio);
            bool critical = ratio <= Mathf.Min(m_timerCriticalThreshold, m_timerWarningThreshold);
            Color colour = critical ? m_timerCriticalColour :
                ratio <= m_timerWarningThreshold ? m_timerWarningColour : m_timerFillColour;
            if (critical)
                colour.a *= 1f - m_timerPulseIntensity *
                    (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * m_timerPulseSpeed * Mathf.PI * 2f));
            if (fill != null)
            {
                fill.fillAmount = reset || ratio <= 0f || m_timerFillResponse <= 0f ? ratio :
                    Mathf.Lerp(fill.fillAmount, ratio,
                        1f - Mathf.Exp(-m_timerFillResponse * Time.unscaledDeltaTime));
                fill.color = colour;
            }
            if (countdown != null)
                countdown.color = critical ? m_timerCriticalColour : m_timerCountdownColour;
        }

        [Header("Item hotbar")]
        [SerializeField] private Image m_hotbarHolder;
        [SerializeField] private Image m_activeSlotHighlight;
        [SerializeField] private RectTransform[] m_hotbarSlots;
        [SerializeField] private Text[] m_healingQuantities;
        [SerializeField] private Vector2 m_highlightOffset;
        [SerializeField] private Vector2 m_highlightScale = Vector2.one;
        [SerializeField, Min(0f)] private float m_highlightAnimationDuration = 0.12f;
        private int m_highlightSlot = -1;
        private Vector3 m_highlightFrom;
        private float m_highlightElapsed;

        public void PresentHotbar(int selected)
        {
            if (m_activeSlotHighlight == null) return;
            bool visible = m_hotbarSlots != null && selected >= 0 && selected < m_hotbarSlots.Length &&
                m_hotbarSlots[selected] != null;
            m_activeSlotHighlight.gameObject.SetActive(visible);
            if (!visible)
            {
                m_highlightSlot = -1;
                return;
            }
            RectTransform highlight = m_activeSlotHighlight.rectTransform;
            RectTransform slot = m_hotbarSlots[selected];
            Vector3 target = highlight.parent.InverseTransformPoint(slot.TransformPoint(slot.rect.center));
            target += (Vector3)m_highlightOffset;
            if (selected != m_highlightSlot)
            {
                m_highlightFrom = m_highlightSlot < 0 ? target : highlight.localPosition;
                m_highlightSlot = selected;
                m_highlightElapsed = 0f;
            }
            m_highlightElapsed += Time.unscaledDeltaTime;
            float t = m_highlightAnimationDuration > 0f
                ? Mathf.Clamp01(m_highlightElapsed / m_highlightAnimationDuration) : 1f;
            highlight.localPosition = Vector3.Lerp(m_highlightFrom, target, Mathf.SmoothStep(0f, 1f, t));
            highlight.localScale = new Vector3(m_highlightScale.x, m_highlightScale.y, 1f);
        }

        [Header("Weapon display (independent of reticle)")]
        [SerializeField] private CanvasGroup m_ammoGroup;
        [SerializeField] private WeaponReloadRing m_reloadRing;
        [SerializeField] private Outline m_ammoGlow;
        [SerializeField] private Outline m_chargeGlow;
        [SerializeField] private Shadow m_ammoShadow;
        [SerializeField] private Shadow m_chargeShadow;
        [SerializeField] private Color m_weaponColour = new(169f / 255f, 216f / 255f, 1f, 1f);
        [SerializeField] private Color m_weaponOutlineColour = new(0.04f, 0.09f, 0.16f, 1f);
        [SerializeField] private Outline m_reloadOutline;
        [SerializeField] private Shadow m_reloadShadow;
        [SerializeField] private Color m_reserveColour = new(0.48f, 0.65f, 0.8f, 1f);
        [SerializeField, Range(0.5f, 1f)] private float m_reserveTextScale = 0.75f;
        [SerializeField, InspectorName("Outline Opacity"), Range(0f, 1f)] private float m_glowIntensity = 0.85f;
        [SerializeField, InspectorName("Outline Width"), Min(0f)] private float m_glowSpread = 1f;
        [SerializeField] private Color m_shadowColour = new(0.02f, 0.04f, 0.08f, 0.35f);
        [SerializeField] private Vector2 m_shadowOffset = new(0f, -1f);
        [SerializeField, Min(0f)] private float m_ammoTransitionDuration = 0.15f;
        [SerializeField, Range(0.1f, 1f)] private float m_hiddenAmmoScale = 0.75f;
        [SerializeField, Min(0.1f)] private float m_ammoScale = 1f;
        private float m_ammoVisibility = 1f;
        [Header("Passive jetpack display")]
        [SerializeField] private GameObject m_jetpackGauge;
        [SerializeField] private Image m_jetpackFlight;
        [SerializeField] private GameObject m_jetpackExhaust;
        [SerializeField] private TMP_Text m_jetpackCountdown;
        [SerializeField] private TMP_Text m_jetpackFuelPercent;
        [SerializeField] private RectTransform m_jetpackFuelDrop;
        [SerializeField, Min(0f)] private float m_jetpackFuelGap = 5f;
        [SerializeField] private Color m_jetpackFlightColour = new(.349f, .863f, 1f);
        [SerializeField] private Color m_jetpackFuelColour = new(1f, .965f, .898f);
        [SerializeField] private Color m_jetpackCooldownColour = new(1f, .749f, .278f);
        [SerializeField] private Color m_jetpackEmptyColour = new(1f, .51f, .459f);
        private int m_lastFuelPercent = -1;
        private int m_lastCooldownTenths = -1;
        private bool m_wasCharge;
        private int m_presentedSlot = -1;
        [Header("Grapple Gun")]
        [SerializeField] private Image m_grappleFill, m_grappleCollar, m_grappleCable, m_grappleBolt;
        [SerializeField] private TMP_Text m_grappleStatus, m_grapplePercent;
        [SerializeField, Range(1, 99)] private int m_grappleLowPercent = 20;
        [SerializeField, Min(0f)] private float m_grappleBoltGap = 5f;
        [SerializeField] private Color m_grappleReadyColour = new(.349f, .863f, 1f);
        [SerializeField] private Color m_grappleLowColour = new(1f, .749f, .278f);
        [SerializeField] private Color m_grappleEmptyColour = new(1f, .51f, .459f);
        private int m_lastGrapplePercent = -1;
        private string m_lastGrappleStatus;

        private void PresentGrapple(bool visible, PlayerWeaponController weapons)
        {
            if (m_grappleChargeSlider == null) return;
            if (m_grappleChargeSlider.gameObject.activeSelf != visible)
                m_grappleChargeSlider.gameObject.SetActive(visible);
            if (!visible) return;

            float amount = weapons.GrappleChargeFraction;
            bool empty = amount <= 0f;
            // Keep the slanted leading edge visible at the last few percent.
            m_grappleChargeSlider.SetValueWithoutNotify(empty ? 0f : Mathf.Max(.05f, amount));
            bool linked = !empty && weapons.GrappleLinked;
            int percent = empty ? 0 : Mathf.Max(1, Mathf.RoundToInt(amount * 100f));
            if (percent != m_lastGrapplePercent)
            {
                m_lastGrapplePercent = percent;
                m_grapplePercent.SetText("{0}%", percent);
                PositionResourceIcon(m_grappleBolt.rectTransform, m_grapplePercent, m_grappleBoltGap);
            }

            if (m_grappleCable.gameObject.activeSelf != linked)
                m_grappleCable.gameObject.SetActive(linked);
            bool low = percent <= m_grappleLowPercent;
            string status = empty ? "EMPTY" : low ? "LOW" : linked ? "LINKED" : "READY";
            if (status == m_lastGrappleStatus) return;
            m_lastGrappleStatus = status;
            m_grappleStatus.text = status;
            Color accent = empty ? m_grappleEmptyColour : low ? m_grappleLowColour : m_grappleReadyColour;
            m_grappleStatus.color = m_grappleFill.color = m_grappleCollar.color = m_grappleCable.color = accent;
        }

        [Header("Gnome Railgun")]
        [SerializeField] private GameObject m_railgunPanel;
        [SerializeField] private Image m_railgunReserve, m_railgunCoils, m_railgunPulse, m_railgunBolt;
        [SerializeField] private TMP_Text m_railgunCountdown, m_railgunEnergyPercent;
        [SerializeField, Min(0f)] private float m_railgunBoltGap = 5f;
        [SerializeField] private Color m_railgunReadyColour = new(.349f, .863f, 1f);
        [SerializeField] private Color m_railgunEnergyColour = new(1f, .965f, .898f);
        [SerializeField] private Color m_railgunCooldownColour = new(1f, .749f, .278f);
        [SerializeField] private Color m_railgunEmptyColour = new(1f, .51f, .459f);
        private int m_lastEnergyPercent = -1;
        private int m_lastRailgunTenths = -1;

        public void PresentRailgun(bool visible, float energy, float heat, bool overheated,
            bool firing, WeaponDefinition definition)
        {
            if (m_railgunPanel == null) return;
            if (m_railgunPanel.activeSelf != visible) m_railgunPanel.SetActive(visible);
            if (!visible) return;

            bool empty = energy <= 0f;
            bool cooling = overheated && !empty;
            bool pulse = firing && !empty && !cooling;
            if (m_railgunPulse.gameObject.activeSelf != pulse) m_railgunPulse.gameObject.SetActive(pulse);
            m_railgunPulse.color = m_railgunReadyColour;
            m_railgunCoils.color = empty ? m_railgunEmptyColour :
                cooling ? m_railgunCooldownColour : m_railgunReadyColour;
            m_railgunReserve.color = m_railgunCoils.color;
            m_railgunReserve.fillAmount = empty ? 0f : 1f - Mathf.Clamp01(heat);

            int percent = empty ? 0 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp01(energy) * 100f));
            if (percent != m_lastEnergyPercent)
            {
                m_lastEnergyPercent = percent;
                m_railgunBolt.color = m_railgunEnergyPercent.color = empty ? m_railgunEmptyColour : m_railgunEnergyColour;
                m_railgunEnergyPercent.SetText("{0}%", percent);
                PositionResourceIcon(m_railgunBolt.rectTransform, m_railgunEnergyPercent, m_railgunBoltGap);
            }

            // Overheat clears at the recovery threshold, before the barrel is fully cool.
            int tenths = 0;
            if (cooling && definition != null && definition.CoolingRate > 0f)
            {
                float excess = (heat - definition.OverheatRecoveryFraction) * definition.MaximumHeat;
                tenths = Mathf.Max(1, Mathf.CeilToInt(excess * 10f / definition.CoolingRate));
            }
            if (tenths == m_lastRailgunTenths) return;
            m_lastRailgunTenths = tenths;
            m_railgunCountdown.gameObject.SetActive(tenths > 0);
            if (tenths > 0)
            {
                m_railgunCountdown.color = m_railgunCooldownColour;
                m_railgunCountdown.SetText("{0}.{1}s", tenths / 10, tenths % 10);
            }
        }

        private static void PositionResourceIcon(RectTransform icon, TMP_Text percent, float gap)
        {
            RectTransform label = percent.rectTransform;
            Vector2 position = icon.anchoredPosition;
            position.x = label.anchoredPosition.x + label.rect.xMax - percent.preferredWidth - gap - icon.rect.xMax;
            icon.anchoredPosition = position;
        }

        public void PresentWeapon(PlayerWeaponController weapons)
        {
            bool railgun = weapons.RailgunEquipped;
            var definition = weapons.RailgunDefinition?.Weapon;
            PresentRailgun(railgun, definition != null ? weapons.RailgunEnergy / (float)definition.EnergyCapacity : 0f,
                weapons.RailgunHeatFraction, weapons.RailgunOverheated, weapons.RailgunFiring, definition);
            PresentJetpack(weapons);
            if (m_healingQuantities != null)
                for (int slot = 0; slot < m_healingQuantities.Length; slot++)
                {
                    Text label = m_healingQuantities[slot];
                    if (label == null) continue;
                    int quantity = weapons.GetInventoryHealingQuantity(slot) + weapons.GetGrillnadeCount(slot);
                    bool jetpackSlot = weapons.GetInventoryWeaponIndex(slot) == (int)PlayerWeaponType.Jetpack &&
                        weapons.JetpackDefinition?.SlotIcon == null;
                    label.gameObject.SetActive(jetpackSlot || quantity > 1);
                    label.text = jetpackSlot ? "JET" : quantity > 1 ? quantity.ToString() : string.Empty;
                }
            bool jetpack = weapons.JetpackSelected;
            bool healing = weapons.EquippedHealingItem != null;
            bool equipped = weapons.HasEquippedWeapon;
            bool melee = equipped && weapons.EquippedWeapon == PlayerWeaponType.BaseballBat;
            bool charge = equipped && weapons.EquippedWeapon == PlayerWeaponType.GrappleGun;
            bool reloading = equipped && !charge && weapons.IsReloading;
            bool switched = m_presentedSlot != weapons.SelectedHotbarSlot || charge != m_wasCharge;
            m_presentedSlot = weapons.SelectedHotbarSlot;
            m_wasCharge = charge;
            m_ammoPanel.SetActive(weapons.HasJetpack || jetpack || healing || (equipped && !melee));
            m_ammoText.gameObject.SetActive(!jetpack && !railgun && (healing || (equipped && !charge)));
            m_ammoText.color = m_weaponColour;
            if (m_ammoText.gameObject.activeSelf)
            {
                int grills = weapons.GetGrillnadeCount(weapons.SelectedHotbarSlot);
                string ammo = grills > 0 ? $"Grillnade  ×{grills}" : healing ? $"{weapons.EquippedWeaponName}  |  Click to use" :
                    $"{weapons.CurrentMagazine} <size={Mathf.RoundToInt(m_ammoText.fontSize * m_reserveTextScale)}><color=#{ColorUtility.ToHtmlStringRGBA(m_reserveColour)}>/ {weapons.CurrentReserve}</color></size>";
                if (m_ammoText.text != ammo) m_ammoText.text = ammo;
            }
            float target = healing || (equipped && !charge && !reloading) ? 1f : 0f;
            m_ammoVisibility = switched ? target : Mathf.MoveTowards(m_ammoVisibility, target,
                m_ammoTransitionDuration > 0f ? Time.unscaledDeltaTime / m_ammoTransitionDuration : 1f);
            if (m_ammoGroup != null) m_ammoGroup.alpha = m_ammoVisibility;
            m_ammoText.rectTransform.localScale = Vector3.one *
                (m_ammoScale * Mathf.Lerp(m_hiddenAmmoScale, 1f, m_ammoVisibility));
            Style(m_ammoGlow, m_ammoShadow);
            Style(m_chargeGlow, m_chargeShadow);
            Style(m_reloadOutline, m_reloadShadow);
            if (m_reloadRing != null)
            {
                m_reloadRing.gameObject.SetActive(reloading);
                m_reloadRing.color = m_weaponColour;
                m_reloadRing.Progress = reloading ? weapons.ReloadProgress : 0f;
            }
            PresentGrapple(charge, weapons);
        }

        private void PresentJetpack(PlayerWeaponController weapons)
        {
            if (m_jetpackGauge == null) return;
            bool visible = weapons.HasJetpack;
            if (m_jetpackGauge.activeSelf != visible) m_jetpackGauge.SetActive(visible);
            if (!visible) return;

            bool empty = weapons.JetpackFuelSeconds <= 0f;
            bool cooling = !empty && weapons.JetpackCooldownSeconds > 0f;
            bool boosting = !empty && !cooling && weapons.JetpackActive;
            if (m_jetpackExhaust.activeSelf != boosting) m_jetpackExhaust.SetActive(boosting);
            m_jetpackFlight.color = cooling ? m_jetpackCooldownColour : m_jetpackFlightColour;
            m_jetpackFlight.fillAmount = empty ? 0f :
                cooling ? weapons.JetpackCooldownProgress : weapons.JetpackFlightFraction;

            // Reserve zero for an exhausted pack, even during the last fraction of a second.
            int percent = empty ? 0 : Mathf.Max(1, Mathf.RoundToInt(weapons.JetpackFuelFraction * 100f));
            if (percent != m_lastFuelPercent)
            {
                m_lastFuelPercent = percent;
                m_jetpackFuelPercent.color = empty ? m_jetpackEmptyColour : m_jetpackFuelColour;
                m_jetpackFuelPercent.SetText("{0}%", percent);
                PositionResourceIcon(m_jetpackFuelDrop, m_jetpackFuelPercent, m_jetpackFuelGap);
            }

            int tenths = cooling ? Mathf.CeilToInt(weapons.JetpackCooldownSeconds * 10f) : 0;
            if (tenths == m_lastCooldownTenths) return;
            m_lastCooldownTenths = tenths;
            m_jetpackCountdown.gameObject.SetActive(cooling);
            if (cooling)
            {
                m_jetpackCountdown.color = m_jetpackCooldownColour;
                m_jetpackCountdown.SetText("{0}.{1}s", tenths / 10, tenths % 10);
            }
        }
        private void Style(Outline glow, Shadow shadow)
        {
            if (glow != null)
            {
                Color colour = m_weaponOutlineColour;
                colour.a *= m_glowIntensity;
                glow.effectColor = colour;
                glow.effectDistance = Vector2.one * m_glowSpread;
            }
            if (shadow != null)
            {
                shadow.effectColor = m_shadowColour;
                shadow.effectDistance = m_shadowOffset;
            }
        }
    }
}
