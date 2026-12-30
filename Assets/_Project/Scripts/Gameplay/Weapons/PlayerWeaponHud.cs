using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using CouchGuys.UI;
using FishNet.Object;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Owner-only HUD behaviour backed by an editable canvas prefab.</summary>
    [DefaultExecutionOrder(250)] // After the local camera (200), before world beacons (310).
    [RequireComponent(typeof(NetworkObject), typeof(PlayerWeaponController), typeof(PlayerHealth))]
    [RequireComponent(typeof(PlayerStamina))]
    [DisallowMultipleComponent]
    public sealed class PlayerWeaponHud : MonoBehaviour
    {
        private static readonly Color Gold = new(1f, 0.66f, 0.08f, 1f);
        private static readonly Color Inactive = new(0.36f, 0.4f, 0.45f, 1f);
        private static readonly Color Yellow = new(1f, 0.7f, 0.08f, 1f);
        private static readonly Color Red = new(1f, 0.2f, 0.15f, 1f);

        private NetworkObject m_networkObject;
        private VehicleHud m_vehicleHud;
        private PlayerTruckInteractor m_truck;
        private PlayerHoverboardInteractor m_hoverboard;
        private TruckController m_healthTruck;
        private MagneticHoverboardController m_healthHoverboard;
        private PlayerWeaponController m_weapons;
        private PlayerHealth m_health;
        private Traffic.WantedHud m_wanted;
        private PlayerStamina m_stamina;
        private PlayerSpeedBoost m_speedBoost;
        private DeliveryManager m_delivery;
        private NeighbourhoodMap m_navigation;
        private GameObject m_canvasRoot;
        private bool m_hudBuilt;
        private bool m_hiddenForDispatcher, m_activeBeforeDispatcher;
        [SerializeField] private PlayerWeaponHudView m_hudPrefab;
        public PlayerWeaponHudView View => m_view;
        private PlayerWeaponHudView m_view;
        private float m_healthTarget = 1f;
        private float m_healthDisplay = 1f;
        private float m_staminaTarget = 1f;
        private float m_nextSlowRefresh;
        private readonly Dictionary<int, DeliveryTimerHudView> m_deliveryTimers = new();
        private readonly List<int> m_removedTimers = new();
        private readonly List<DeliveryInstance> m_sortedDeliveries = new();
        private PlayerCouchCarrier m_carrier;
        private readonly List<Rect> m_pingBounds = new();
        private readonly List<DeliveryTimerHudView> m_downedPings = new();
        private int m_seenFailureSequence;
        private float m_failureStartedAt = float.NegativeInfinity;

        private void Awake()
        {
            m_networkObject = GetComponent<NetworkObject>();
            m_vehicleHud = GetComponent<VehicleHud>();
            m_truck = GetComponent<PlayerTruckInteractor>();
            m_hoverboard = GetComponent<PlayerHoverboardInteractor>();
            m_weapons = GetComponent<PlayerWeaponController>();
            m_health = GetComponent<PlayerHealth>();
            m_stamina = GetComponent<PlayerStamina>();
            m_speedBoost = GetComponent<PlayerSpeedBoost>();
            m_carrier = GetComponent<PlayerCouchCarrier>();
            m_navigation = GetComponent<NeighbourhoodMap>();
        }

        private void Update()
        {
            if (!EnsureHud()) return;

            m_healthDisplay = Mathf.MoveTowards(m_healthDisplay, m_healthTarget, Time.unscaledDeltaTime * 2.8f);
            m_view.m_healthBar.SetValue(m_healthDisplay);
            m_view.m_staminaBar.SetValue(m_staminaTarget);

            RefreshWeapons();
            m_view.PresentSpeedBoost(m_speedBoost != null ? m_speedBoost.Fraction : 0f);
            if (m_view.m_downedPanel != null)
            {
                bool canBeRevived = false;
                if (m_health.IsDowned)
                    foreach (PlayerHealth teammate in PlayerHealth.Instances)
                        if (teammate != null && teammate != m_health && teammate.CanRevive)
                        {
                            canBeRevived = true;
                            break;
                        }
                m_view.m_downedPanel.Present(m_health.IsDowned, m_health.DownedRemaining,
                    m_health.RespawnDelay, canBeRevived, m_health.IsBeingRevived, Time.unscaledDeltaTime,
                    m_health.IsGivingUp, GameSettings.ReducedMotion);
            }
            if (Time.unscaledTime >= m_nextSlowRefresh)
            {
                ResolveWorldReferences();
                RefreshDeliveryObjective();
                m_nextSlowRefresh = Time.unscaledTime + 0.25f;
            }
            m_view.PresentCurrency(m_delivery != null ? m_delivery.CurrentCurrency : 0, Time.unscaledDeltaTime);
        }

        public void NotifyDeliveryCompleted(int id, int reward)
        {
            if (EnsureHud()) m_view.PresentDeliverySuccess(id, reward);
        }

        private bool EnsureHud()
        {
            if (!isActiveAndEnabled) return false;
            bool owner = m_networkObject != null && m_networkObject.IsOwner && !m_health.IsAiTeammate;
            // The standalone canvas and its delivery timers belong to the old scene.
            // Drop those bindings while the player travels and rebind on landing.
            var ride = m_truck != null ? m_truck.CurrentFlameCouch : null;
            if (!owner || (ride != null && ride.IsTransferring))
            {
                if (m_hudBuilt) ReleaseHud();
                return false;
            }
            if (m_hudBuilt && m_view == null) ReleaseHud();
            if (!m_hudBuilt)
            {
                if (m_hudPrefab == null)
                {
                    Debug.LogError("PlayerWeaponHud prefab is not assigned.", this);
                    enabled = false;
                    return false;
                }
                m_view = Instantiate(m_hudPrefab);
                m_canvasRoot = m_view.gameObject;
                BindEvents();
                m_hudBuilt = true;
            }

            return true;
        }

        private void BindEvents()
        {
            m_health.HealthChanged += OnHealthChanged;
            m_wanted = m_view.GetComponentInChildren<Traffic.WantedHud>(true);
            if (m_wanted != null)
            {
                m_health.WantedChanged += m_wanted.Present;
                m_wanted.Present(m_health.WantedPhase, m_health.WantedLevel);
            }
            m_stamina.StaminaChanged += OnStaminaChanged;
            OnHealthChanged(m_health.CurrentHealth, m_health.MaximumHealth);
            OnStaminaChanged(m_stamina.CurrentStamina, m_stamina.MaximumStamina);
            OnVehicleHealthChanged();
        }

        private void ResolveWorldReferences()
        {
            if (m_delivery == null)
            {
                m_delivery = FindFirstObjectByType<DeliveryManager>();
                if (m_delivery != null)
                {
                    m_seenFailureSequence = m_delivery.DeliveryFailureSequence;
                    m_delivery.DeliveriesChanged += SyncDeliveryTimers;
                    SyncDeliveryTimers();
                }
            }
        }

        private void OnHealthChanged(float current, float maximum)
        {
            m_healthTarget = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            m_view.m_healthBar.SetHealthExpression(m_healthTarget);
            if (m_view.m_healthText != null) m_view.m_healthText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(maximum)}";
        }

        private void OnStaminaChanged(float current, float maximum) =>
            m_staminaTarget = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;

        private void RefreshWeapons()
        {
            if (m_view.m_slotIcons != null)
            {
                for (int slot = 0; slot < m_view.m_slotIcons.Length; slot++)
                {
                    Image icon = m_view.m_slotIcons[slot];
                    if (icon == null) continue;
                    int index = m_weapons.GetInventoryWeaponIndex(slot);
                    var item = m_view.m_itemCatalogue != null ? m_view.m_itemCatalogue.FindInventoryItem(index) : null;
                    icon.sprite = index == (int)PlayerWeaponType.Grillnade ? m_weapons.GrillSettings?.Icon :
                        index == (int)PlayerWeaponType.GnomeRailgun ? m_weapons.RailgunDefinition?.SlotIcon :
                        index == (int)PlayerWeaponType.BalloonGun ? m_weapons.BalloonGunDefinition?.SlotIcon :
                        index == (int)PlayerWeaponType.Jetpack ? m_weapons.JetpackDefinition?.SlotIcon :
                        item != null ? item.SlotIcon : null;
                    icon.enabled = icon.sprite != null;
                    m_view.ShowEmptySlot(slot, !icon.enabled);
                }
            }
            m_view.PresentHotbar(m_weapons.SelectedHotbarSlot);

            m_view.PresentWeapon(m_weapons);
        }

        private void RefreshDeliveryObjective()
        {
            DeliveryDestination destination = m_delivery != null ? m_delivery.GetDestinationForCouch(m_carrier != null ? m_carrier.CarriedCouch : null) : null;
            bool active = m_delivery != null && m_delivery.HasActiveDelivery;
            m_view.m_deliveryDetail.gameObject.SetActive(m_delivery != null && !active && destination == null);
            if (destination != null)
            {
                int number = m_carrier.CarriedCouch.DeliveryId;
                m_view.m_deliveryTitle.text = $"Delivery {number}";
                m_view.m_deliveryDetail.text = $"Take couch to {destination.DisplayName}";
                Vector3 delta = destination.DropPosition.position - transform.position;
                delta.y = 0f;
                m_view.m_deliveryDistance.text = $"●  {Mathf.RoundToInt(delta.magnitude)} m";
            }
            else
            {
                m_view.m_deliveryTitle.text = "OBJECTIVE";
                m_view.m_deliveryDetail.text = active ? "Collect a Couch" : "Visit the dispatcher for a couch";
                m_view.m_deliveryDistance.text = string.Empty;
            }
        }

        private void RefreshDeliveryTimer()
        {
            if (m_view.m_deliveryTimerTemplate == null) return;
            int carriedId = m_carrier != null && m_carrier.CarriedCouch != null ? m_carrier.CarriedCouch.DeliveryId : 0;
            int primary = m_navigation != null && m_navigation.PrimaryDeliveryId > 0
                ? m_navigation.PrimaryDeliveryId : carriedId;
            string cycle = m_navigation != null && m_navigation.CanCycleCargo
                ? m_navigation.CycleControl : null;
            if (m_delivery != null)
                foreach (var job in m_sortedDeliveries)
                    if (m_deliveryTimers.TryGetValue(job.Id, out var timer))
                        timer.Present(m_view, m_delivery.GetRemainingTime(job), job.Duration, job.Id == primary,
                            m_navigation != null && m_navigation.IsOnboard(job.Id), primary > 0, cycle);

            if (m_delivery != null && m_seenFailureSequence != m_delivery.DeliveryFailureSequence)
            {
                m_seenFailureSequence = m_delivery.DeliveryFailureSequence;
                m_failureStartedAt = Time.unscaledTime;
            }
            if (float.IsNegativeInfinity(m_failureStartedAt)) return;
            float elapsed = Time.unscaledTime - m_failureStartedAt;
            if (!m_view.PresentFailure(elapsed, CouchGuys.UI.GameSettings.ReducedMotion))
                m_failureStartedAt = float.NegativeInfinity;
        }


        private void SyncDeliveryTimers()
        {
            if (m_view != null) RefreshDeliveryObjective();
            if (m_view == null || m_delivery == null || m_view.m_deliveryTimerTemplate == null) return;
            var template = m_view.m_deliveryTimerTemplate;
            template.gameObject.SetActive(false);
            m_sortedDeliveries.Clear();
            foreach (var job in m_delivery.Deliveries)
            {
                m_sortedDeliveries.Add(job);
                if (m_deliveryTimers.ContainsKey(job.Id)) continue;
                var timer = Instantiate(template, template.transform.parent, false);
                timer.Bind(job.Id, $"{job.Id:00}");
                timer.ShowIdentifier(true);
                timer.gameObject.SetActive(true);
                m_deliveryTimers.Add(job.Id, timer);
            }
            m_removedTimers.Clear();
            foreach (var entry in m_deliveryTimers)
                if (!m_delivery.TryGetDelivery(entry.Key, out _))
                {
                    entry.Value.gameObject.SetActive(false);
                    Destroy(entry.Value.gameObject);
                    m_removedTimers.Add(entry.Key);
                }
            foreach (int id in m_removedTimers) m_deliveryTimers.Remove(id);
            m_sortedDeliveries.Sort((a, b) => a.TierIndex != b.TierIndex ? a.TierIndex.CompareTo(b.TierIndex) : a.Id.CompareTo(b.Id));
            if (m_view.m_deliveryTimerFrame != null)
                m_view.m_deliveryTimerFrame.gameObject.SetActive(m_sortedDeliveries.Count > 0);
            if (m_view.m_deliveryCount != null)
                m_view.m_deliveryCount.text = m_sortedDeliveries.Count.ToString();
            if (m_view.m_deliveryEmptyState != null)
                m_view.m_deliveryEmptyState.SetActive(m_sortedDeliveries.Count == 0);
        }

        private void LayoutPings()
        {
            var camera = CouchGuys.Networking.NetworkPlayerOwnership.LocalPlayer?.PlayerCamera;
            m_pingBounds.Clear();
            // Reserve space for rescue pings even when the delivery panel is hidden.
            int used = 0;
            var template = m_view.m_deliveryTimerTemplate;
            if (camera != null && camera.isActiveAndEnabled && template != null)
            {
                var players = PlayerHealth.Instances;
                for (int i = 0; i < players.Count; i++)
                {
                    var target = players[i];
                    if (target == null || target == m_health || !target.isActiveAndEnabled ||
                        !target.IsSpawned || !target.IsDownedTeammate) continue;

                    if (used == m_downedPings.Count)
                    {
                        var marker = Instantiate(template, m_view.transform, false);
                        marker.name = "DownedTeammatePing";
                        marker.ShowIdentifier(true);
                        marker.Bind(0, "+");
                        m_downedPings.Add(marker);
                    }
                    var badge = m_downedPings[used++];
                    badge.gameObject.SetActive(true);
                    badge.PresentDowned(target.IsBeingRevived, target.ReviveFraction, target.HasPendingRespawn,
                        target.DownedRemaining, target.RespawnDelay);
                    badge.Place(camera.WorldToViewportPoint(target.AimPoint), m_pingBounds, m_view.m_deliveryTimerSpacing);
                }
            }
            for (int i = used; i < m_downedPings.Count; i++)
                m_downedPings[i].gameObject.SetActive(false);

            if (m_delivery == null || m_sortedDeliveries.Count == 0) return;
            // Reserve the true destination first when several pings share an edge.
            for (int priority = 0; priority <= 2; priority++)
            foreach (var job in m_sortedDeliveries)
            {
                var timer = m_deliveryTimers[job.Id];
                if (timer.Priority != priority) continue;
                var ping = m_delivery.GetHousePing(job.DestinationIndex);
                Vector3 viewport = camera != null && ping != null
                    ? camera.WorldToViewportPoint(ping.ClaimAnchor())
                    : new Vector3(.5f, .93f, 1f);
                timer.Place(viewport, m_pingBounds, m_view.m_deliveryTimerSpacing);
            }
        }

        private void LateUpdate()
        {
            if (!m_hudBuilt || m_view == null) return;
            RefreshMountedVehicle();
            var dispatcher = DispatcherMenuController.Active;
            bool hideForDispatcher = dispatcher != null && dispatcher.Owner == m_carrier;
            if (hideForDispatcher && !m_hiddenForDispatcher)
            {
                m_activeBeforeDispatcher = m_canvasRoot.activeSelf;
                m_canvasRoot.SetActive(false); // Also disables all HUD interaction without destroying the view.
            }
            else if (!hideForDispatcher && m_hiddenForDispatcher)
                m_canvasRoot.SetActive(m_activeBeforeDispatcher);
            m_hiddenForDispatcher = hideForDispatcher;
            if (m_hiddenForDispatcher) return;
            RefreshDeliveryTimer();
            LayoutPings();
            if (m_view.m_interactionPrompt != null)
            {
                float progress = 0f, duration = 0f;
                string prompt = m_carrier != null ? m_carrier.TeammatePrompt(out progress, out duration) : null;
                if (prompt == null) prompt = m_health.GetRevivePrompt(out progress, out duration);
                if (prompt == null && m_weapons != null)
                    prompt = m_weapons.GetItemReleasePrompt(out progress, out duration, m_view.m_itemCatalogue);
                if (prompt == null && !m_health.IsKnockedDown && m_vehicleHud != null)
                    prompt = m_vehicleHud.GetInteractionPrompt(out progress, out duration);
                m_view.m_interactionPrompt.Present(prompt, progress, duration, m_carrier != null && m_carrier.InTeammateGrab,
                    m_carrier != null ? m_carrier.CouchPromptTarget : null,
                    CouchGuys.Networking.NetworkPlayerOwnership.LocalPlayer?.PlayerCamera);
            }
        }

        private void RefreshMountedVehicle()
        {
            TruckController truck = m_truck != null && m_truck.CurrentTruck != null ? m_truck.CurrentTruck : null;
            m_view.PresentVehicleMode(truck != null || (m_hoverboard != null && m_hoverboard.IsMounted), truck != null);
            MagneticHoverboardController board = truck == null && m_hoverboard != null && m_hoverboard.IsMounted &&
                m_hoverboard.CurrentBoard != null ? m_hoverboard.CurrentBoard : null;
            if (!ReferenceEquals(truck, m_healthTruck) || !ReferenceEquals(board, m_healthHoverboard))
            {
                if (!ReferenceEquals(m_healthTruck, null)) m_healthTruck.HealthChanged -= OnVehicleHealthChanged;
                if (!ReferenceEquals(m_healthHoverboard, null)) m_healthHoverboard.HealthChanged -= OnVehicleHealthChanged;
                m_healthTruck = truck;
                m_healthHoverboard = board;
                if (truck != null) truck.HealthChanged += OnVehicleHealthChanged;
                if (board != null) board.HealthChanged += OnVehicleHealthChanged;
                OnVehicleHealthChanged();
            }
        }

        private void OnDisable() => ReleaseHud();

        private void OnVehicleHealthChanged()
        {
            if (m_view == null) return;
            if (m_healthTruck != null)
                m_view.PresentTruckHealth(true, m_healthTruck.HealthFraction,
                    m_healthTruck.Settings != null ? m_healthTruck.Settings.CriticalHealthThreshold : .2f);
            else
            {
                bool mounted = m_healthHoverboard != null;
                var damageSettings = mounted && m_healthHoverboard.Settings != null ? m_healthHoverboard.Settings.DamageSettings : null;
                m_view.PresentHoverboardHealth(mounted, mounted ? m_healthHoverboard.HealthFraction : 0f,
                    damageSettings != null ? damageSettings.CriticalHealthThreshold : .2f);
            }
        }

        private void ReleaseHud()
        {
            if (!ReferenceEquals(m_healthTruck, null)) m_healthTruck.HealthChanged -= OnVehicleHealthChanged;
            m_healthTruck = null;
            if (!ReferenceEquals(m_healthHoverboard, null)) m_healthHoverboard.HealthChanged -= OnVehicleHealthChanged;
            m_healthHoverboard = null;
            if (m_health != null) m_health.HealthChanged -= OnHealthChanged;
            if (m_health != null && !ReferenceEquals(m_wanted, null)) m_health.WantedChanged -= m_wanted.Present;
            m_wanted = null;
            if (m_stamina != null) m_stamina.StaminaChanged -= OnStaminaChanged;
            if (m_canvasRoot != null) Destroy(m_canvasRoot);
            m_canvasRoot = null;
            m_view = null;
            m_hudBuilt = false;
            m_hiddenForDispatcher = false;
            if (m_delivery != null) m_delivery.DeliveriesChanged -= SyncDeliveryTimers;
            m_delivery = null;
            m_deliveryTimers.Clear();
            m_downedPings.Clear();
            m_sortedDeliveries.Clear();
            m_nextSlowRefresh = 0f;
        }

        private void OnDestroy() => ReleaseHud();
    }
}
