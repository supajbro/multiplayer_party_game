using System;
using System.Collections.Generic;
using System.Linq;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using System.Collections;

namespace CouchGuys.Gameplay.Delivery
{
    /// <summary>Server-authoritative state for independent couch deliveries.</summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NeighbourhoodGenerator))]
    [DisallowMultipleComponent]
    public sealed partial class DeliveryManager : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private NeighbourhoodGenerator m_generator;
        [SerializeField] private SuburbsChapterManager m_chapterManager;
        [SerializeField] private NetworkObject m_couchPrefab;

        [Header("Delivery Shop")]
        [SerializeField] private DeliveryTierConfig[] m_deliveryTiers = new DeliveryTierConfig[3];
        [SerializeField] private ShopCatalogue m_shopCatalogue;
        [SerializeField, Min(1f)] private float m_dialogueMaximumDistance = 4f;

        [Header("Vehicle Shop Spawning")]
        [SerializeField] private LayerMask m_vehicleGroundMask = ~0;
        [SerializeField] private LayerMask m_vehicleObstructionMask = ~0;
        [SerializeField] private Vector3 m_vehicleClearanceSize = new Vector3(3.4f, 2.8f, 7f);
        [SerializeField, Min(1)] private int m_vehicleSpawnAttempts = 12;
        [SerializeField, Min(0.5f)] private float m_vehicleSpawnSearchStep = 4.5f;
        [SerializeField, Min(1f)] private float m_vehicleGroundProbeHeight = 20f;
        [SerializeField, Min(1f)] private float m_vehicleGroundProbeDistance = 50f;
        [SerializeField, Range(0f, 45f)] private float m_vehicleMaximumSlope = 18f;
        [SerializeField, Min(0f)] private float m_vehicleGroundOffset = 0.12f;

        [Header("Delivery Feedback")]
        [SerializeField] private CouchGuys.Feedback.GameFeelSettings m_gameFeel;

        [Header("Delivery Completion")]
        [SerializeField, Min(0.25f)] private float m_collectionRadius = 5f;
        [SerializeField, Min(0.25f)] private float m_vehicleDeliveryRadius = 5f;

        [Header("Debug/Test Teleport")]
        [SerializeField, Min(0.25f)] private float m_testTeleportOutsideRadius = 1.5f;
        [SerializeField, Min(1f)] private float m_groundProbeHeight = 40f;
        [SerializeField, Min(1f)] private float m_groundProbeDistance = 100f;

        private readonly SyncVar<int> m_currency = new();
        private readonly SyncVar<DeliveryState> m_state = new(DeliveryState.Unavailable);
        private readonly SyncVar<DeliveryObjectiveStep> m_objectiveStep = new(DeliveryObjectiveStep.None);
        private readonly SyncVar<int> m_activeStageIndex = new(-1);
        private readonly SyncVar<int> m_attemptNumber = new();
        private readonly SyncVar<int> m_lastReward = new();
        private readonly SyncVar<int> m_deliveryFailureSequence = new();
        private readonly SyncVar<int> m_activeTierIndex = new(-1);
        private readonly SyncVar<bool> m_exitDoorOpen = new();
        private readonly SyncVar<bool> m_vehicleGarageDoorOpen = new();
        // A raw ID survives a missing or late client spawn, unlike a NetworkObject reference.
        private readonly SyncVar<int> m_showcaseId = new(-1);
        private float m_nextShowcaseCheck;
        private readonly Dictionary<NetworkConnection, (float nextAllowed, bool pending)> m_showcaseRequests = new();
        private readonly SyncVar<bool> m_flameCouchPurchased = new();
        private readonly SyncVar<float> m_flameCouchGlassProgress = new();
        private FlameCouchController m_showcaseCouch;

        private readonly List<PedestrianController> m_recipients = new();

        private readonly HashSet<int> m_usedDestinationIndices = new HashSet<int>();
        private readonly List<int>[] m_tierCandidates =
        {
            new List<int>(), new List<int>(), new List<int>()
        };
        // Ownership is server-only; replicate activity only on open/close for spectators and late joiners.
        private readonly SyncVar<bool> m_dispatcherSpeaking = new();
        public bool IsDispatcherSpeaking => m_dispatcherSpeaking.Value;
        private sealed class DispatcherSession
        {
            public DeliveryNPC Npc;
            public WeaponShopTerminal Terminal;
            public uint LastPurchaseRequest;
            public uint Id;
        }
        // A separate server-authorised session for every player; cosmetic state stays local.
        private readonly Dictionary<PlayerCouchCarrier, DispatcherSession> m_dialogues = new();
        private uint m_nextDialogueId;
        private bool m_refreshDialogues;
        private WheelieController m_courierSpeaker;
        private DeliveryNPC m_courierNpc;
        private float m_courierTalkEnd;

        public bool IsDispatcherInDialogue(DeliveryNPC npc) =>
            npc != null && (npc == m_courierNpc || m_dialogues.Values.Any(session => session.Npc == npc));
        public bool TryGetDispatcherLookTarget(DeliveryNPC npc, out Transform target)
        {
            target = null;
            if (npc == null) return false;
            uint firstSession = uint.MaxValue;
            // Keep attention on the first active speaker so concurrent users do not cause jitter.
            foreach (var pair in m_dialogues)
            {
                if (pair.Value.Npc != npc || pair.Key == null ||
                    (target != null && pair.Value.Id >= firstSession)) continue;
                firstSession = pair.Value.Id;
                target = pair.Key.transform;
            }
            if (target == null && npc == m_courierNpc && m_courierSpeaker != null)
                target = m_courierSpeaker.transform;
            return target != null;
        }
        private bool m_candidatesReady;
        private readonly Collider[] m_vehicleClearanceHits = new Collider[64];
        private DepotController m_depot;

        public event Action<int> CurrencyChanged;
        public event Action<DeliveryState> StateChanged;
        public event Action<DeliveryObjectiveStep> ObjectiveStepChanged;

        // Compatibility views for consumers that only need a general activity signal.
        public NetworkObject ActiveCouch => m_deliveries.Count > 0 ? m_deliveries[0].Couch : null;
        public int ActiveDestinationIndex => m_deliveries.Count > 0 ? m_deliveries[0].DestinationIndex : -1;
        public int CurrentCurrency => m_currency.Value;
        public DeliveryState State => m_state.Value;
        public DeliveryObjectiveStep ObjectiveStep => m_objectiveStep.Value;
        public int ActiveStageIndex => m_activeStageIndex.Value;
        public int AttemptNumber => m_attemptNumber.Value;
        public int LastReward => m_lastReward.Value;
        public int DeliveryFailureSequence => m_deliveryFailureSequence.Value;
        public int ActiveTierIndex => m_deliveries.Count > 0 ? m_deliveries[0].TierIndex : -1;
        public bool HasActiveDelivery => m_deliveries.Count > 0;
        public ShopCatalogue ShopCatalogue => m_shopCatalogue;
        public DeliveryDestination ActiveDestination => GetDestination(ActiveDestinationIndex);

        private void Awake()
        {
            m_generator ??= GetComponent<NeighbourhoodGenerator>();
            m_chapterManager ??= GetComponent<SuburbsChapterManager>();
            m_shopCatalogue ??= Resources.Load<ShopCatalogue>("Shop/DeliveryManagerShop");
            m_gameFeel ??= Resources.Load<CouchGuys.Feedback.GameFeelSettings>("Feedback/GameFeel");
            m_cashSettings ??= Resources.Load<NpcCashSettings>("NpcCashSettings");
            m_cashDrops.OnChange += CashChanged;
            m_currency.OnChange += OnCurrencyChanged;
            m_state.OnChange += OnStateChanged;
            m_objectiveStep.OnChange += OnObjectiveStepChanged;
            m_exitDoorOpen.OnChange += OnExitDoorOpenChanged;
            m_vehicleGarageDoorOpen.OnChange += OnVehicleGarageDoorOpenChanged;
            m_deliveries.OnChange += OnDeliveriesChanged;
            m_generator.RegionGenerated += OnRegionGenerated;
            m_generator.RegionClearing += OnRegionClearing;
        }

        private void OnDestroy()
        {
            ClearHousePings();
            m_deliveries.OnChange -= OnDeliveriesChanged;
            ClearCashViews();
            m_cashDrops.OnChange -= CashChanged;
            m_currency.OnChange -= OnCurrencyChanged;
            m_state.OnChange -= OnStateChanged;
            m_objectiveStep.OnChange -= OnObjectiveStepChanged;
            m_exitDoorOpen.OnChange -= OnExitDoorOpenChanged;
            m_vehicleGarageDoorOpen.OnChange -= OnVehicleGarageDoorOpenChanged;
            if (m_generator != null)
            {
                m_generator.RegionGenerated -= OnRegionGenerated;
                m_generator.RegionClearing -= OnRegionClearing;
            }
            if (IsServerInitialized)
                foreach (var player in m_dialogues.Keys.ToArray())
                    ReleaseDialogueLockServer(player, true, "Delivery Manager unavailable.");
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ResolveDepot();
            m_housePingsDirty = true;
            DeliveriesChanged?.Invoke();

            CurrencyChanged?.Invoke(m_currency.Value);
            StateChanged?.Invoke(m_state.Value);
            ObjectiveStepChanged?.Invoke(m_objectiveStep.Value);
        }

        public override void OnStopClient()
        {
            ClearHousePings();
            ClearCashViews();
            base.OnStopClient();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_courierElapsed = 0f;
            m_courierSpeaker = null;
            m_courierNpc = null;
            m_courierTalkEnd = 0f;
            m_dispatcherSpeaking.Value = false;
            m_dispatcherAttack.Value = default;
            m_dialogues.Clear();
            ClearDeliveriesServer();
            m_usedDestinationIndices.Clear();
            m_exitDoorOpen.Value = false;
            m_vehicleGarageDoorOpen.Value = false;
            m_showcaseId.Value = -1;
            m_showcaseRequests.Clear();
            m_flameCouchPurchased.Value = false;
            m_flameCouchGlassProgress.Value = 0f;
            m_state.Value = DeliveryState.Available;
            m_objectiveStep.Value = DeliveryObjectiveStep.AcceptDelivery;
            m_activeStageIndex.Value = -1;
            m_attemptNumber.Value = 0;
            m_lastReward.Value = 0;
            m_activeTierIndex.Value = -1;

            ResolveDepot();
            RebuildCandidateCache();
        }

        /// <summary>Adds shared test currency from an already-authorised server action.</summary>
        [Server]
        public void AddTestCurrencyServer(int amount)
        {
            AddCurrencyServer(amount);
        }

        /// <summary>Credits the replicated team balance from an authoritative gameplay action.</summary>
        [Server]
        public void AddCurrencyServer(int amount)
        {
            int before = m_currency.Value;
            if (amount <= 0 || before == int.MaxValue) return;
            m_currency.Value = (int)System.Math.Min(int.MaxValue, (long)before + amount);
            ShowCashGainObserversRpc(before, m_currency.Value - before);
        }

        // A balance sync alone can also be a late join or a delivery with its own reward stamp.
        [ObserversRpc]
        private void ShowCashGainObserversRpc(int before, int gain)
        {
            var player = CouchGuys.Networking.NetworkPlayerOwnership.LocalPlayer;
            if (player != null)
                player.GetComponent<CouchGuys.Gameplay.Weapons.PlayerWeaponHud>()?.View?.ShowCashGain(before, gain);
        }

        private void Update()
        {
            using var performanceScope = CouchGuys.Networking.PerformanceWorkload.Measure(CouchGuys.Networking.PerformanceWorkload.SystemId.DeliveryUpdate, Time.frameCount);
            TickCash();
            UpdateFlameCouchShowcase();
            RefreshHousePings();
            if (IsServerInitialized)
            {
                UpdateDeliveriesServer();
                // Expire interrupted interactions even if the courier despawns or is knocked down.
                if (m_courierTalkEnd > 0f && (Time.time > m_courierTalkEnd + .5f ||
                    m_courierSpeaker == null || !m_courierSpeaker.IsSpawned || m_courierNpc == null))
                    EndCourierDialogue();
                if (m_candidatesReady && m_generator.IsNavMeshReady)
                    TickCourierReward();
            }
            if (IsServerInitialized)
            {
                foreach (var pair in m_dialogues.ToArray())
                {
                    var player = pair.Key;
                    if (player == null || !player.IsSpawned || !player.Owner.IsValid ||
                        !IsSessionInRange(pair.Value, player.transform.position) ||
                        (player.TryGetComponent(out PlayerHealth health) && (!health.IsAlive || health.IsKnockedDown)))
                        ReleaseDialogueLockServer(player, true, "Dispatcher interaction ended.");
                }
                if (m_refreshDialogues)
                {
                    m_refreshDialogues = false;
                    foreach (var player in m_dialogues.Keys.ToArray()) SendDialogueState(player);
                }
            }
            if (IsServerInitialized && m_depot != null)
            {
                bool entranceOpen = m_depot.ShouldOpenAutomaticEntrance();
                if (m_exitDoorOpen.Value != entranceOpen)
                    m_exitDoorOpen.Value = entranceOpen;
                if (m_depot.IsDoorwayBlocked(DepotDoorKind.VehicleGarage)) m_depot.HoldGarageDoorOpen();
                bool garageOpen = m_depot.ShouldOpenAutomaticGarage();
                if (m_vehicleGarageDoorOpen.Value != garageOpen)
                    m_vehicleGarageDoorOpen.Value = garageOpen;
            }
        }

        private void FixedUpdate()
        {
            using var performanceScope = CouchGuys.Networking.PerformanceWorkload.Measure(CouchGuys.Networking.PerformanceWorkload.SystemId.DeliveryPhysics, Time.frameCount);
            if (!IsServerInitialized) return;
            for (int i = m_deliveries.Count - 1; i >= 0; i--)
            {
                DeliveryInstance job = m_deliveries[i];
                if (job.Status == DeliveryState.Transport) ResolveDeliveryServer(job.Id, true);
            }
        }

        public void SetCouchPrefab(NetworkObject couchPrefab)
        {
            m_couchPrefab = couchPrefab;
        }

        public DeliveryTierConfig GetTierConfig(int index) =>
            m_deliveryTiers != null && index >= 0 && index < m_deliveryTiers.Length
                ? m_deliveryTiers[index]
                : null;

        public void SetDeliveryTiers(DeliveryTierConfig[] tiers)
        {
            m_deliveryTiers = tiers;
            m_candidatesReady = false;
        }

        public void SetShopCatalogue(ShopCatalogue catalogue)
        {
            m_shopCatalogue = catalogue;
        }

        public ShopItemDefinition GetShopItem(int index) =>
            m_shopCatalogue != null && index >= 0 && index < m_shopCatalogue.Items.Count
                ? m_shopCatalogue.Items[index]
                : null;

        [Server]
        public bool TryBeginDialogueServer(DeliveryNPC npc, PlayerCouchCarrier player)
        {
            if (!IsServerInitialized || npc == null || player == null || !player.Owner.IsValid)
                return false;
            if (npc.InteractionDistanceSquared(player.transform.position) > m_dialogueMaximumDistance * m_dialogueMaximumDistance)
                return false;
            if (player.TryGetComponent(out PlayerHealth health) && !health.IsAlive) return false;
            if (!m_dialogues.TryGetValue(player, out var session))
            {
                session = new DispatcherSession { Npc = npc, Id = ++m_nextDialogueId };
                m_dialogues.Add(player, session);
            }
            else if (session.Npc != npc)
            {
                session = new DispatcherSession { Npc = npc, Id = ++m_nextDialogueId };
                m_dialogues[player] = session;
            }
            m_dispatcherSpeaking.Value = true;
            SendDialogueState(player);
            return true;
        }

        private bool IsSessionInRange(DispatcherSession session, Vector3 position) =>
            session.Terminal != null ? session.Terminal.IsInRange(position, .35f) :
            session.Npc != null && session.Npc.isActiveAndEnabled &&
            session.Npc.InteractionDistanceSquared(position) <= m_dialogueMaximumDistance * m_dialogueMaximumDistance;

        public static bool IsShopItemAllowed(ShopItemDefinition item, bool dedicatedTerminal,
            ShopItemCategory category = ShopItemCategory.Weapon) =>
            item != null && dedicatedTerminal &&
            (item.Category == category || (category == ShopItemCategory.Weapon &&
                item.PurchaseBehaviour is CouchGuys.Gameplay.Healing.HealingItemSettings));

        [Server]
        public bool TryBeginWeaponTerminalServer(WeaponShopTerminal terminal, PlayerCouchCarrier player)
        {
            if (!IsServerInitialized || terminal == null || player == null || !player.IsSpawned ||
                !player.Owner.IsValid || !terminal.IsInRange(player.transform.position, .35f) || player.IsCarrying ||
                (player.TryGetComponent(out PlayerHealth health) && (!health.IsAlive || health.IsKnockedDown)) ||
                (player.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null) ||
                (player.TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted)) return false;
            m_dialogues[player] = new DispatcherSession { Terminal = terminal, Id = ++m_nextDialogueId };
            m_dispatcherSpeaking.Value = m_courierNpc != null || m_dialogues.Values.Any(s => s.Npc != null);
            SendDialogueState(player);
            return true;
        }

        [Server]
        public void ReleaseDialogueLockServer(PlayerCouchCarrier player)
        {
            ReleaseDialogueLockServer(player, false, string.Empty);
        }

        [Server]
        public void ReleaseDialogueLockServer(PlayerCouchCarrier player, uint sessionId)
        {
            // A delayed close from the dispatcher must not close a newer terminal session.
            if (player != null && m_dialogues.TryGetValue(player, out var session) && session.Id == sessionId)
                ReleaseDialogueLockServer(player, false, string.Empty);
        }

        [Server]
        private void ReleaseDialogueLockServer(PlayerCouchCarrier player, bool closeClient, string message)
        {
            if (ReferenceEquals(player, null) || !m_dialogues.Remove(player)) return;
            m_dispatcherSpeaking.Value = m_courierNpc != null || m_dialogues.Values.Any(s => s.Npc != null);
            if (closeClient && player != null && player.Owner.IsValid)
                player.CloseDeliveryDialogueTargetRpc(player.Owner, message);
        }

        [Server]
        public void NotifyNpcUnavailableServer(DeliveryNPC npc)
        {
            foreach (var pair in m_dialogues.ToArray())
                if (pair.Value.Npc == npc)
                    ReleaseDialogueLockServer(pair.Key, true, "Delivery Manager unavailable.");
        }

        [Server]
        public bool TryPurchaseDeliveryServer(PlayerCouchCarrier player, int tierIndex, uint sessionId = 0)
        {
            m_chapterManager ??= GetComponent<SuburbsChapterManager>();
            if (!IsServerInitialized || player == null || !m_dialogues.TryGetValue(player, out var session)) return false;
            if (sessionId != 0 && session.Id != sessionId) return false;
            DeliveryNPC npc = session.Npc;
            DeliveryTierConfig tier = GetTierConfig(tierIndex);
            if (npc == null || tier == null || session.Terminal != null) return false;
            if (npc.InteractionDistanceSquared(player.transform.position) >
                m_dialogueMaximumDistance * m_dialogueMaximumDistance)
            {
                ReleaseDialogueLockServer(player, true, "You moved too far from the Delivery Manager.");
                return false;
            }

            if (player.TryGetComponent(out PlayerHealth health) && (!health.IsAlive || health.IsKnockedDown))
            {
                SendDialogueState(player, "Cannot start a job right now", deliveryReply: tierIndex);
                return false;
            }

            if (!TryStartDeliveryServer(npc, tierIndex))
            {
                SendDialogueState(player, "Job unavailable", deliveryReply: tierIndex);
                return false;
            }
            SendDialogueState(player, $"Started {tier.DisplayName}", purchaseSucceeded: true, deliveryReply: tierIndex);
            m_refreshDialogues = true;
            return true;
        }

        // Shared validated purchase path for dispatcher interaction and authoritative AI.
        [Server]
        public bool TryStartDeliveryServer(DeliveryNPC npc, int tierIndex) =>
            TryStartJob(npc, tierIndex, false, out _);

        private bool TryStartJob(DeliveryNPC npc, int tierIndex, bool mainlandOnly, out int jobId)
        {
            jobId = 0;
            m_chapterManager ??= GetComponent<SuburbsChapterManager>();
            DeliveryTierConfig tier = GetTierConfig(tierIndex);
            if (!IsServerInitialized || npc == null || !npc.isActiveAndEnabled || npc.Manager != this || tier == null ||
                m_couchPrefab == null || m_couchPrefab.GetComponent<CouchCarryController>() == null ||
                m_currency.Value < tier.PurchasePrice) return false;
            EnsureCandidateCache();
            int destinationIndex = SelectDestinationIndex(tierIndex, mainlandOnly);
            if (destinationIndex < 0) return false;
            jobId = BeginDeliveryServer(tierIndex, destinationIndex, npc);
            m_currency.Value -= tier.PurchasePrice;
            m_refreshDialogues = true;
            return true;
        }

        [Server]
        public bool TryPurchaseShopItemServer(
            PlayerCouchCarrier player,
            string itemId,
            uint requestId)
        {
            if (!IsServerInitialized || player == null || !m_dialogues.TryGetValue(player, out var session)) return false;
            DeliveryNPC npc = session.Npc;
            if (npc == null && session.Terminal == null) return false;

            // A monotonically increasing client request ID makes retransmitted or
            // duplicated button input harmless while the dialogue remains open.
            if (requestId == 0 || requestId <= session.LastPurchaseRequest)
                return false;
            session.LastPurchaseRequest = requestId;

            if (!IsSessionInRange(session, player.transform.position))
            {
                ReleaseDialogueLockServer(player, true, "You moved too far from the Delivery Manager.");
                return false;
            }

            ShopItemDefinition item = m_shopCatalogue != null ? m_shopCatalogue.Find(itemId) : null;
            if (!IsShopItemAllowed(item, session.Terminal != null, session.Terminal != null ? session.Terminal.Category : ShopItemCategory.Weapon) || item.PurchaseBehaviour == null)
            {
                SendDialogueState(player, "That item is not available.", true, shopReply: requestId);
                return false;
            }

            if (player.TryGetComponent(out PlayerHealth health) && (!health.IsAlive || health.IsKnockedDown))
            {
                SendDialogueState(player, "You cannot shop right now.", true, shopReply: requestId);
                return false;
            }

            if (m_currency.Value < item.Price)
            {
                SendDialogueState(player, $"You need ${item.Price - m_currency.Value:N0} more.", true, shopReply: requestId);
                return false;
            }

            if (!item.PurchaseBehaviour.CanPurchase(this, npc, player, out string reason) ||
                !item.PurchaseBehaviour.TryFulfil(this, npc, player, out reason))
            {
                SendDialogueState(player, string.IsNullOrWhiteSpace(reason)
                    ? "The purchase could not be completed."
                    : reason, true, shopReply: requestId);
                return false;
            }

            // Fulfilment has succeeded on the authoritative server. Charging here
            // ensures a failed purchase can never consume the player's money.
            m_currency.Value -= item.Price;
            SendDialogueState(player, $"Purchased {item.DisplayName}", true, purchaseSucceeded: true, shopReply: requestId);
            return true;
        }

        private void UpdateFlameCouchShowcase()
        {
            bool hasDepot = m_depot != null && m_depot.HasFlameCouchShowcase;
            if (IsServerInitialized && hasDepot && m_showcaseId.Value < 0)
            {
                var display = m_depot.FlameCouchDisplay;
                m_showcaseCouch = Instantiate(m_depot.FlameCouchPrefab, display.position, display.rotation);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_showcaseCouch.gameObject, gameObject.scene);
                m_showcaseCouch.PrepareShowcase(m_generator, m_depot);
                Spawn(m_showcaseCouch.NetworkObject);
                if (!m_showcaseCouch.IsSpawned)
                {
                    Destroy(m_showcaseCouch.gameObject);
                    return;
                }
                m_showcaseId.Value = m_showcaseCouch.ObjectId;
            }

            int id = m_showcaseId.Value;
            bool present = IsServerInitialized ? m_showcaseCouch != null && m_showcaseCouch.IsSpawned :
                IsClientInitialized && HasLocalShowcase(id);
            if (!IsServerInitialized && IsClientInitialized && id >= 0)
            {
                if (present) m_nextShowcaseCheck = Time.unscaledTime + 1f;
                else if (Time.unscaledTime >= m_nextShowcaseCheck)
                {
                    m_nextShowcaseCheck = Time.unscaledTime + 3f;
                    RequestShowcaseServerRpc(id);
                }
            }
            if (!hasDepot) return;
            m_depot.UpdateFlameCouchShowcase(present || m_flameCouchPurchased.Value,
                m_flameCouchPurchased.Value, Time.deltaTime, m_flameCouchGlassProgress.Value);
            if (IsServerInitialized) m_flameCouchGlassProgress.Value = m_depot.FlameCouchGlassProgress;
        }

        private bool HasLocalShowcase(int id) => id >= 0 &&
            ClientManager.Objects.Spawned.TryGetValue(id, out var copy) && copy != null &&
            copy.IsClientInitialized && copy.TryGetComponent<FlameCouchController>(out _);

        private bool CanRecoverShowcase(int id, NetworkConnection sender) =>
            sender != null && sender.IsActive && !sender.IsLocalClient && NetworkObject.Observers.Contains(sender) &&
            id == m_showcaseId.Value && m_showcaseCouch != null && m_showcaseCouch.IsSpawned &&
            m_showcaseCouch.ObjectId == id && !m_showcaseCouch.IsTransferring;

        [ServerRpc(RequireOwnership = false)]
        private void RequestShowcaseServerRpc(int id, NetworkConnection sender = null)
        {
            if (!CanRecoverShowcase(id, sender)) return;
            if (m_showcaseRequests.TryGetValue(sender, out var request) && Time.unscaledTime < request.nextAllowed) return;
            m_showcaseRequests[sender] = (Time.unscaledTime + 2f, true);
            // This reliable RPC follows any in-flight spawn. Confirm absence before resending.
            CheckShowcaseTargetRpc(sender, id);
        }

        [TargetRpc]
        private void CheckShowcaseTargetRpc(NetworkConnection target, int id)
        {
            if (id == m_showcaseId.Value && !HasLocalShowcase(id)) RecoverShowcaseServerRpc(id);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RecoverShowcaseServerRpc(int id, NetworkConnection sender = null)
        {
            if (!CanRecoverShowcase(id, sender) || !m_showcaseRequests.TryGetValue(sender, out var request) ||
                !request.pending) return;
            m_showcaseRequests[sender] = (request.nextAllowed, false);
            // FishNet only sends spawn state to newly added observers. Rebuild just this
            // missing replica, preserving the authoritative ride and everyone else's seats.
            var couch = m_showcaseCouch.NetworkObject;
            couch.Observers.Remove(sender);
            ServerManager.Objects.RebuildObservers(couch, sender);
        }

        private void ClearFlameCouchShowcaseServer()
        {
            if (!IsServerInitialized) return;
            if (m_showcaseCouch != null && m_showcaseCouch.IsSpawned && !m_showcaseCouch.IsTransferring)
                Despawn(m_showcaseCouch.NetworkObject);
            m_showcaseCouch = null;
            m_showcaseId.Value = -1;
            m_showcaseRequests.Clear();
            m_flameCouchPurchased.Value = false;
            m_flameCouchGlassProgress.Value = 0f;
        }

        [Server]
        public bool CanSpawnPurchasedVehicleServer(
            NetworkObject vehiclePrefab,
            DeliveryNPC npc,
            out string failureReason,
            PlayerCouchCarrier player = null,
            Vector3 spawnClearanceSize = default)
        {
            if (vehiclePrefab == null)
            {
                failureReason = "Vehicle is not configured";
                return false;
            }

            if (vehiclePrefab.GetComponent<FlameCouchController>() != null)
            {
                ResolveDepot();
                if (m_depot != null && m_depot.HasFlameCouchShowcase)
                {
                    if (npc == null && FindVehicleShopTerminal(player) == null)
                    {
                        failureReason = "Vehicle shop is unavailable";
                        return false;
                    }
                    if (m_flameCouchPurchased.Value || m_showcaseCouch == null ||
                        m_depot.VehicleArrival == null || m_depot.VehicleSpawnSurface == null)
                    {
                        failureReason = m_flameCouchPurchased.Value ? "Flame Couch already purchased" : "Flame Couch is not ready";
                        return false;
                    }
                    failureReason = string.Empty;
                    return true;
                }
            }
            if (m_showcaseCouch != null && m_showcaseCouch.Phase == FlameCouchRidePhase.Delivering)
            {
                failureReason = "Flame Couch is moving into the garage";
                return false;
            }
            bool found = TryFindVehicleSpawnPoseForPlayer(npc, player, out _, out _, spawnClearanceSize);
            failureReason = found ? string.Empty : "No clear vehicle spawn location nearby";
            return found;
        }

        [Server]
        public bool TrySpawnPurchasedVehicleServer(
            NetworkObject vehiclePrefab,
            DeliveryNPC npc,
            out string failureReason,
            PlayerCouchCarrier player = null,
            Vector3 spawnClearanceSize = default)
        {
            if (m_showcaseCouch != null && m_showcaseCouch.Phase == FlameCouchRidePhase.Delivering)
            {
                failureReason = "Flame Couch is moving into the garage";
                return false;
            }
            if (vehiclePrefab != null && vehiclePrefab.GetComponent<FlameCouchController>() != null)
            {
                ResolveDepot();
                if (m_depot != null && m_depot.HasFlameCouchShowcase)
                {
                    if (!CanSpawnPurchasedVehicleServer(vehiclePrefab, npc, out failureReason, player, spawnClearanceSize))
                        return false;

                    Vector3 clearance = spawnClearanceSize == Vector3.zero ? m_vehicleClearanceSize : spawnClearanceSize;
                    m_showcaseCouch.DeliverFromShowcase(this, clearance);
                    m_flameCouchPurchased.Value = true;
                    failureReason = string.Empty;
                    return true;
                }
            }

            if (vehiclePrefab == null || !TryFindVehicleSpawnPoseForPlayer(npc, player, out Vector3 position, out Quaternion rotation, spawnClearanceSize))
            {
                failureReason = "No clear vehicle spawn location nearby";
                return false;
            }

            NetworkObject vehicle = Instantiate(vehiclePrefab, position, rotation);
            if (vehicle == null)
            {
                failureReason = "Vehicle could not be created";
                return false;
            }

            if (vehicle.TryGetComponent(out FlameCouchController flameCouch))
                flameCouch.SetDepartureWorld(m_generator, m_depot);
            Spawn(vehicle);
            m_vehicleGarageDoorOpen.Value = true;
            failureReason = string.Empty;
            return true;
        }

        private bool TryFindVehicleSpawnPose(
            DeliveryNPC npc,
            out Vector3 position,
            out Quaternion rotation) => TryFindVehicleSpawnPoseForPlayer(npc, null, out position, out rotation);

        private bool TryFindVehicleSpawnPoseForPlayer(DeliveryNPC npc, PlayerCouchCarrier player,
            out Vector3 position, out Quaternion rotation, Vector3 spawnClearanceSize = default)
        {
            position = default;
            rotation = default;
            WeaponShopTerminal terminal = npc == null ? FindVehicleShopTerminal(player) : null;
            if (npc == null && terminal == null) return false;
            Transform source = npc != null ? npc.transform : terminal.transform;

            ResolveDepot();
            if (terminal != null) m_depot = terminal.GetComponentInParent<DepotController>() ?? m_depot;
            if (m_depot != null)
                return TryFindDepotVehicleSpawnPose(source, null, Vector3.Max(m_vehicleClearanceSize, spawnClearanceSize),
                    out position, out rotation);

            Vector3 primary = npc != null ? npc.VehicleSpawnPosition : terminal.VehicleSpawnPosition;
            Vector3 right = Vector3.ProjectOnPlane(source.right, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(source.forward, Vector3.up).normalized;
            Quaternion spawnRotation = npc != null ? npc.VehicleSpawnRotation : terminal.VehicleSpawnRotation;
            Quaternion heading = Quaternion.Euler(0f, spawnRotation.eulerAngles.y, 0f);
            int attempts = Mathf.Max(1, m_vehicleSpawnAttempts);
            for (int index = 0; index < attempts; index++)
            {
                Vector3 offset = Vector3.zero;
                if (index > 0)
                {
                    int ring = ((index - 1) / 8) + 1;
                    float angle = ((index - 1) % 8) * 45f * Mathf.Deg2Rad;
                    offset = (right * Mathf.Cos(angle) + forward * Mathf.Sin(angle)) *
                             (ring * m_vehicleSpawnSearchStep);
                }

                if (TryValidateVehicleSpawnPose(primary + offset, heading, source,
                        out position, out rotation, spawnClearanceSize)) return true;
            }

            return false;
        }

        private WeaponShopTerminal FindVehicleShopTerminal(PlayerCouchCarrier player)
        {
            if (player != null && m_dialogues.TryGetValue(player, out var session) &&
                session.Terminal != null && session.Terminal.Category is ShopItemCategory.Vehicle or ShopItemCategory.FlameCouch)
                return session.Terminal;
            return null;
        }

        internal bool TryFindShowcaseDeliveryPose(Transform couch, Vector3 clearanceSize,
            out Vector3 position, out Quaternion rotation)
        {
            if (m_depot != null)
                return TryFindDepotVehicleSpawnPose(m_depot.transform, couch, clearanceSize, out position, out rotation);
            position = default;
            rotation = default;
            return false;
        }

        private bool TryFindDepotVehicleSpawnPose(Transform shopSource, Transform ignoredVehicle,
            Vector3 clearanceSize, out Vector3 position, out Quaternion rotation)
        {
            foreach (Transform marker in m_depot.EnumerateVehicleSpawnMarkers())
            {
                Quaternion heading = m_depot.VehicleArrival != null ? m_depot.VehicleArrival.rotation : marker.rotation;
                if (TryGetGroundedVehiclePose(marker.position, heading, shopSource, out position, out rotation) &&
                    IsVehicleSpawnPoseClear(position, rotation, clearanceSize, ignoredVehicle))
                    return true;
            }
            position = default;
            rotation = default;
            return false;
        }
        private bool TryValidateVehicleSpawnPose(Vector3 markerPosition,
            Quaternion markerRotation, Transform shopSource, out Vector3 position,
            out Quaternion rotation, Vector3 spawnClearanceSize = default)
        {
            if (TryGetGroundedVehiclePose(markerPosition, markerRotation, shopSource, out position, out rotation) &&
                IsVehicleSpawnPoseClear(position, rotation, Vector3.Max(m_vehicleClearanceSize, spawnClearanceSize), null))
                return true;
            position = default;
            rotation = default;
            return false;
        }

        private bool TryGetGroundedVehiclePose(Vector3 markerPosition, Quaternion markerRotation,
            Transform shopSource, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            Vector3 probeOrigin = markerPosition + Vector3.up * m_vehicleGroundProbeHeight;
            if (!TryFindVehicleGround(probeOrigin, shopSource, out RaycastHit ground) ||
                Vector3.Angle(ground.normal, Vector3.up) > m_vehicleMaximumSlope)
                return false;

            Quaternion heading = Quaternion.Euler(0f, markerRotation.eulerAngles.y, 0f);
            rotation = Quaternion.FromToRotation(Vector3.up, ground.normal) * heading;
            position = ground.point + ground.normal * m_vehicleGroundOffset;
            return true;
        }

        internal bool IsVehicleSpawnPoseClear(Vector3 position, Quaternion rotation,
            Vector3 clearanceSize, Transform ignoredVehicle)
        {
            Vector3 halfExtents = Vector3.Max(clearanceSize * 0.5f, Vector3.one * 0.1f);
            Vector3 centre = position + rotation * (Vector3.up * halfExtents.y);
            int hitCount = Physics.OverlapBoxNonAlloc(centre,
                new Vector3(halfExtents.x, Mathf.Max(0.05f, halfExtents.y - 0.08f), halfExtents.z),
                m_vehicleClearanceHits, rotation, m_vehicleObstructionMask,
                QueryTriggerInteraction.Ignore);
            if (hitCount >= m_vehicleClearanceHits.Length) return false;
            for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
            {
                Collider hit = m_vehicleClearanceHits[hitIndex];
                if (hit == null || hit.isTrigger ||
                    (ignoredVehicle != null && hit.transform.IsChildOf(ignoredVehicle))) continue;
                return false;
            }
            return true;
        }

        private bool TryFindVehicleGround(
            Vector3 probeOrigin,
            Transform shopSource,
            out RaycastHit ground)
        {
            // The saved depot floor is authoritative for indoor spawn markers.
            // A probe from above the building must not choose its roof or skylights.
            if (m_depot != null && m_depot.VehicleSpawnSurface != null)
                return m_depot.VehicleSpawnSurface.Raycast(new Ray(probeOrigin, Vector3.down),
                    out ground, m_vehicleGroundProbeDistance);
            RaycastHit[] hits = Physics.RaycastAll(
                probeOrigin,
                Vector3.down,
                m_vehicleGroundProbeDistance,
                m_vehicleGroundMask,
                QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            for (int index = 0; index < hits.Length; index++)
            {
                Collider collider = hits[index].collider;
                if (collider == null || collider.transform.IsChildOf(shopSource) ||
                    collider.GetComponentInParent<TruckController>() != null ||
                    collider.GetComponentInParent<MagneticHoverboardController>() != null ||
                    collider.GetComponentInParent<PlayerCouchCarrier>() != null)
                {
                    continue;
                }

                ground = hits[index];
                return true;
            }

            ground = default;
            return false;
        }

        /// <summary>Server-validated temporary test shortcut used by the T input.</summary>
        public bool TryTeleportActiveDeliveryServer(PlayerCouchCarrier requestingPlayer)
        {
            CouchCarryController requestedCouch = requestingPlayer != null
                ? requestingPlayer.GetCarriedCouchServer()
                : null;
            if (!IsServerInitialized || requestedCouch == null ||
                !TryGetDelivery(requestedCouch.DeliveryId, out DeliveryInstance job) ||
                job.Couch != requestedCouch.NetworkObject || requestedCouch.ServerCarrierCount <= 0)
            {
                return false;
            }

            CouchCarryController couch = requestedCouch;
            DeliveryDestination destination = GetDestination(job.DestinationIndex);
            if (destination == null || !destination.CanReceiveDelivery)
            {
                return false;
            }

            Vector3 awayFromHouse = Vector3.ProjectOnPlane(
                destination.DropPosition.position - destination.transform.position,
                Vector3.up);
            if (awayFromHouse.sqrMagnitude < 0.01f)
            {
                awayFromHouse = Vector3.ProjectOnPlane(destination.DropPosition.forward, Vector3.up);
            }

            awayFromHouse = awayFromHouse.sqrMagnitude > 0.01f
                ? awayFromHouse.normalized
                : Vector3.forward;
            Vector3 couchPosition = destination.DropPosition.position +
                awayFromHouse * (m_collectionRadius + m_testTeleportOutsideRadius);
            float pivotToBottom = CalculatePivotToBottom(couch);
            couchPosition.y = FindGroundHeight(couchPosition, destination.DropPosition.position.y) + pivotToBottom;
            Quaternion couchRotation = Quaternion.LookRotation(-awayFromHouse, Vector3.up);

            couch.TeleportServer(couchPosition, couchRotation);
            for (int index = 0; index < CouchCarryController.MaximumCarryPoints; index++)
            {
                PlayerCouchCarrier carrier = couch.GetServerCarrier(index);
                CouchCarryPoint point = couch.GetPoint(index);
                if (carrier == null || point == null)
                {
                    continue;
                }

                Vector3 outward = Vector3.ProjectOnPlane(point.transform.position - couchPosition, Vector3.up);
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : -awayFromHouse;
                Vector3 playerPosition = point.transform.position + outward * 0.75f;
                playerPosition.y = FindGroundHeight(
                    playerPosition,
                    destination.DropPosition.position.y,
                    couch.transform);
                Vector3 facing = Vector3.ProjectOnPlane(couchPosition - playerPosition, Vector3.up);
                Quaternion playerRotation = facing.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(facing.normalized, Vector3.up)
                    : couchRotation;
                carrier.TeleportWithCouchServer(playerPosition, playerRotation);
            }

            return true;
        }

        [Server]
        public bool TryToggleNearbyDepotDoorServer(PlayerCouchCarrier player, float maximumDistance)
        {
            ResolveDepot();
            if (!IsServerInitialized || player == null || m_depot == null ||
                !m_depot.HasNearbyButton(player.transform.position, maximumDistance,
                    out DepotDoorKind kind))
                return false;

            if (kind == DepotDoorKind.Exit)
            {
                bool open = !m_exitDoorOpen.Value;
                if (!open && m_depot.IsDoorwayBlocked(kind)) return false;
                m_exitDoorOpen.Value = open;
            }
            else
            {
                bool open = !m_vehicleGarageDoorOpen.Value;
                if (!open && m_depot.IsDoorwayBlocked(kind)) return false;
                if (!open && m_depot.ShouldOpenAutomaticGarage()) return false;
                if (open) m_depot.HoldGarageDoorOpen();
                m_vehicleGarageDoorOpen.Value = open;
            }
            return true;
        }

        internal static IEnumerator MoveCouchAlongConveyor(Rigidbody body,
            IReadOnlyList<Transform> path, float speed)
        {
            if (body == null || path == null) yield break;
            speed = Mathf.Max(.1f, speed);
            for (int index = 0; index < path.Count; index++)
            {
                Transform waypoint = path[index];
                if (waypoint == null) continue;
                if (body == null) yield break;
                Vector3 start = body.position;
                Quaternion startRotation = body.rotation;
                Vector3 target = waypoint.position;
                Quaternion targetRotation = waypoint.rotation;
                float duration = Vector3.Distance(start, target) / speed;
                float elapsed = 0f;
                // Interpolated render transforms can lag physics. A timed segment
                // cannot wait forever for that displayed pose to reach a waypoint.
                while (elapsed < duration)
                {
                    if (body == null) yield break;
                    elapsed = Mathf.Min(duration, elapsed + Time.fixedDeltaTime);
                    body.MovePosition(Vector3.Lerp(start, target, elapsed / duration));
                    body.MoveRotation(Quaternion.Slerp(startRotation, targetRotation, elapsed / duration));
                    yield return new WaitForFixedUpdate();
                }
                body.position = target;
                body.rotation = targetRotation;
            }
        }

        [Server]
        private void SetStateServer(DeliveryState state, DeliveryObjectiveStep objectiveStep)
        {
            m_state.Value = state;
            m_objectiveStep.Value = objectiveStep;
        }

        private void OnRegionGenerated(NeighbourhoodGenerator generator)
        {
            m_housePingsDirty = true;
            ResolveDepot();
            m_depot?.ApplyDoorStates(m_exitDoorOpen.Value,
                m_vehicleGarageDoorOpen.Value, true);
            RebuildCandidateCache();
        }

        private void OnRegionClearing(NeighbourhoodGenerator generator)
        {
            ClearHousePings();
            if (IsServerInitialized) m_cashDrops.Clear();
            if (IsServerInitialized) EndCourierDialogue();
            m_courierElapsed = 0f;
            if (IsServerInitialized && m_courierReward != null && m_courierReward.IsSpawned)
                Despawn(m_courierReward.NetworkObject);
            m_courierReward = null;
            ClearFlameCouchShowcaseServer();
            if (IsServerInitialized) m_dispatcherAttack.Value = default;
            ClearDeliveriesServer();
            ClearGetawaysServer();
            ClearRecipientsServer();
            m_depot = null;
            m_candidatesReady = false;
            for (int i = 0; i < m_tierCandidates.Length; i++) m_tierCandidates[i].Clear();
        }

        private void ResolveDepot()
        {
            m_depot = m_generator != null && m_generator.GeneratedStartingArea != null
                ? m_generator.GeneratedStartingArea.Depot
                : null;
        }

        private int EasyTierIndex => m_deliveryTiers == null ? -1 :
            Array.FindIndex(m_deliveryTiers, config => config != null && config.Tier == DeliveryTier.Easy);
        private float m_courierElapsed;
        private WheelieSquadReward m_courierReward;

        private void TickCourierReward()
        {
            var region = m_generator.SelectedRegion;
            if (region == null || region.RegionId != "suburbs" || region.CourierCube == null ||
                region.CourierChance <= 0f || Networking.GameplaySessionController.IsServerGameOver) return;

            m_courierElapsed += Time.deltaTime;
            if (m_courierElapsed < region.CourierIntervalSeconds) return;
            // Keep the cadence even when an unclaimed cube occupies this interval.
            m_courierElapsed %= region.CourierIntervalSeconds;
            if (m_courierReward != null && m_courierReward.IsSpawned) return;
            if (region.CourierChance < 1f && UnityEngine.Random.value >= region.CourierChance) return;

            int tier = EasyTierIndex;
            if (tier < 0 || tier >= m_tierCandidates.Length) return;
            var houses = m_tierCandidates[tier];
            int start = UnityEngine.Random.Range(0, houses.Count);
            for (int i = 0; i < houses.Count; i++)
            {
                var house = GetDestination(houses[(start + i) % houses.Count]);
                if (!house.TryGetComponent(out GeneratedProperty property) || !property.IsEasyDeliveryHouse ||
                    property.Zone != SuburbZone.Easy || !m_generator.TryGetRoadConnections(property.RoadCoordinate, out _)) continue;
                Vector3 road = m_generator.GridToWorld(property.RoadCoordinate);
                Vector3 side = Vector3.ProjectOnPlane(house.transform.position - road, Vector3.up).normalized;
                Vector3 verge = road + side * (m_generator.TileSize * .46f);
                if (!UnityEngine.AI.NavMesh.SamplePosition(verge, out var hit, 1.25f, UnityEngine.AI.NavMesh.AllAreas) ||
                    Physics.CheckSphere(hit.position + Vector3.up, .8f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) continue;
                m_courierReward = Instantiate(region.CourierCube, hit.position + Vector3.up, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_courierReward.gameObject, gameObject.scene);
                Spawn(m_courierReward.NetworkObject);
                return;
            }
        }

        internal DepotController CourierDepot => m_depot;

        internal Vector3 DispatcherApproach(DeliveryNPC npc, Vector3 position) =>
            m_depot != null ? m_depot.CourierRouteTarget(position, m_depot.DispatcherApproach(npc.transform.position))
                : npc.transform.position;

        internal bool HasCourierWork() => SelectDestinationIndex(EasyTierIndex, true) >= 0;

        internal bool CanTalkToDispatcher(DeliveryNPC npc, Vector3 position)
        {
            if (m_depot == null || !m_depot.IsInsideDepot(position) || npc == null || npc.Manager != this || !npc.isActiveAndEnabled ||
                npc.InteractionDistanceSquared(position) > m_dialogueMaximumDistance * m_dialogueMaximumDistance)
                return false;
            return m_depot.CanUseDispatcherCounter(npc.transform.position, position) ||
                (npc.transform.position - position).sqrMagnitude <= 2.25f;
        }

        // A short server-side exchange uses the same speaking and attention state as player dialogue.
        // Only the courier that began it can claim the resulting job.
        internal bool TalkToDispatcher(WheelieController courier, DeliveryNPC npc, out int jobId)
        {
            jobId = 0;
            if (!IsServerInitialized || courier == null || !courier.IsSpawned || !courier.IsCourier ||
                courier.gameObject.scene != gameObject.scene || !CanTalkToDispatcher(npc, courier.transform.position))
                return false;
            if (m_courierSpeaker == null)
            {
                if (IsDispatcherInDialogue(npc) || !HasCourierWork()) return false;
                m_courierSpeaker = courier;
                m_courierNpc = npc;
                m_courierTalkEnd = Time.time + 1f;
                m_dispatcherSpeaking.Value = true;
            }
            if (m_courierSpeaker != courier || m_courierNpc != npc) return false;
            if (Time.time < m_courierTalkEnd) return true;

            EndCourierDialogue();
            TryStartJob(npc, EasyTierIndex, true, out jobId);
            return false;
        }

        private void EndCourierDialogue()
        {
            m_courierSpeaker = null;
            m_courierNpc = null;
            m_courierTalkEnd = 0f;
            m_dispatcherSpeaking.Value = m_dialogues.Values.Any(s => s.Npc != null);
        }

        private void EnsureCandidateCache()
        {
            if (!m_candidatesReady) RebuildCandidateCache();
        }

        private void RebuildCandidateCache()
        {
            for (int tierIndex = 0; tierIndex < m_tierCandidates.Length; tierIndex++)
                m_tierCandidates[tierIndex].Clear();
            m_candidatesReady = m_generator != null && m_generator.HasGeneratedNeighbourhood &&
                                m_generator.IsDeliveryDifficultyReady;
            if (!m_candidatesReady) return;

            IReadOnlyList<DeliveryDestination> destinations = m_generator.DeliveryDestinations;
            for (int destinationIndex = 0; destinationIndex < destinations.Count; destinationIndex++)
            {
                for (int tierIndex = 0; tierIndex < m_tierCandidates.Length; tierIndex++)
                {
                    DeliveryTierConfig config = GetTierConfig(tierIndex);
                    if (config != null && config.IsDestinationEligible(destinations[destinationIndex]))
                        m_tierCandidates[tierIndex].Add(destinationIndex);
                }
            }
        }

        private int SelectDestinationIndex(int tierIndex, bool mainlandOnly = false)
        {
            EnsureCandidateCache();
            if (tierIndex < 0 || tierIndex >= m_tierCandidates.Length ||
                m_tierCandidates[tierIndex].Count == 0) return -1;

            List<int> candidates = m_tierCandidates[tierIndex];
            List<int> unused = new List<int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
                if (!m_usedDestinationIndices.Contains(candidates[i]) &&
                    (!mainlandOnly || GetDestination(candidates[i]).TryGetComponent<GeneratedProperty>(out _)))
                    unused.Add(candidates[i]);
            if (unused.Count == 0) return -1;
            List<int> pool = unused;
            unchecked
            {
                int seed = m_generator.CurrentSeed;
                seed = (seed * 397) ^ tierIndex;
                seed = (seed * 397) ^ m_attemptNumber.Value;
                return pool[new System.Random(seed).Next(pool.Count)];
            }
        }

        [Server]
        private void SendDialogueState(
            PlayerCouchCarrier player,
            string notice = "",
            bool openShop = false,
            bool purchaseSucceeded = false, uint shopReply = 0, int deliveryReply = -1)
        {
            if (player == null || !player.Owner.IsValid || !m_dialogues.TryGetValue(player, out var session) ||
                (session.Npc == null && session.Terminal == null)) return;
            EnsureCandidateCache();
            bool[] available = new bool[3];
            string[] reasons = new string[3];
            for (int index = 0; index < 3; index++)
            {
                DeliveryTierConfig tier = GetTierConfig(index);
                if (tier == null) reasons[index] = "Not configured";
                else if (SelectDestinationIndex(index) < 0) reasons[index] = "No routes available";
                else if (m_currency.Value < tier.PurchasePrice) reasons[index] = $"Need ${tier.PurchasePrice - m_currency.Value:N0} more";
                else available[index] = true;
            }

            int shopCount = m_shopCatalogue != null ? m_shopCatalogue.Items.Count : 0;
            bool[] shopAvailable = new bool[shopCount];
            string[] shopReasons = new string[shopCount];
            for (int index = 0; index < shopCount; index++)
            {
                ShopItemDefinition item = m_shopCatalogue.Items[index];
                if (!IsShopItemAllowed(item, session.Terminal != null, session.Terminal != null ? session.Terminal.Category : ShopItemCategory.Weapon)) shopReasons[index] = "Available at the other shop";
                else if (item.PurchaseBehaviour == null) shopReasons[index] = "Purchase behaviour is missing";
                else if (m_currency.Value < item.Price)
                    shopReasons[index] = $"Need ${item.Price - m_currency.Value:N0} more";
                else if (!item.PurchaseBehaviour.CanPurchase(this, session.Npc, player, out string reason))
                    shopReasons[index] = string.IsNullOrWhiteSpace(reason) ? "Currently unavailable" : reason;
                else shopAvailable[index] = true;
            }

            player.OpenDeliveryDialogueTargetRpc(player.Owner, session.Terminal != null ? session.Terminal.transform.position : session.Npc.transform.position, session.Id,
                available[0], reasons[0], available[1], reasons[1], available[2], reasons[2],
                shopAvailable, shopReasons, m_currency.Value, notice, openShop, purchaseSucceeded, session.Terminal != null, shopReply, deliveryReply);
        }

        private void OnCurrencyChanged(int previous, int next, bool asServer)
        {
            CurrencyChanged?.Invoke(next);
            if (asServer) m_refreshDialogues = true;
        }

        private void OnStateChanged(DeliveryState previous, DeliveryState next, bool asServer)
        {
            StateChanged?.Invoke(next);
        }

        private void OnObjectiveStepChanged(
            DeliveryObjectiveStep previous,
            DeliveryObjectiveStep next,
            bool asServer)
        {
            ObjectiveStepChanged?.Invoke(next);
        }

        private void OnExitDoorOpenChanged(bool previous, bool next, bool asServer)
        {
            ResolveDepot();
            m_depot?.ApplyDoorStates(next, m_vehicleGarageDoorOpen.Value);
        }

        private void OnVehicleGarageDoorOpenChanged(bool previous, bool next, bool asServer)
        {
            ResolveDepot();
            m_depot?.ApplyDoorStates(m_exitDoorOpen.Value, next);
        }

        internal void RecipientDiedServer(PedestrianController recipient)
        {
            if (!IsServerInitialized) return;
            foreach (var entry in m_jobs)
                if (entry.Value.Recipient == recipient)
                {
                    entry.Value.Recipient = null;
                    ResolveDeliveryServer(entry.Key, false);
                    break;
                }
        }

        private void ClearRecipientsServer()
        {
            if (!IsServerInitialized) return;
            foreach (var recipient in m_recipients)
                if (recipient != null && recipient.IsSpawned) Despawn(recipient.NetworkObject);
            m_recipients.Clear();
        }

        public override void OnStopServer()
        {
            if (IsServerStarted)
            {
                m_cashDrops.Clear();
                ClearDeliveriesServer();
                ClearGetawaysServer();
                ClearRecipientsServer();
            }
            else
            {
                // FishNet despawns the objects and resets the SyncList during shutdown.
                foreach (JobRuntime job in m_jobs.Values)
                    if (job.Dispatch != null) StopCoroutine(job.Dispatch);
                m_jobs.Clear();
                m_dispatchingId = 0;
                m_usedDestinationIndices.Clear();
                m_getaways.Clear();
                m_recipients.Clear();
            }
            base.OnStopServer();
        }

        private float FindGroundHeight(
            Vector3 position,
            float fallbackHeight,
            Transform ignoredRoot = null)
        {
            Vector3 origin = position + Vector3.up * m_groundProbeHeight;
            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                Vector3.down,
                m_groundProbeDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float highestGround = float.NegativeInfinity;
            for (int index = 0; index < hits.Length; index++)
            {
                Transform hitTransform = hits[index].collider.transform;
                if (ignoredRoot != null &&
                    (hitTransform == ignoredRoot || hitTransform.IsChildOf(ignoredRoot)))
                {
                    continue;
                }

                highestGround = Mathf.Max(highestGround, hits[index].point.y);
            }

            return float.IsNegativeInfinity(highestGround) ? fallbackHeight : highestGround;
        }

        private static float CalculatePivotToBottom(CouchCarryController couch)
        {
            Collider[] colliders = couch.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0)
            {
                return 0.5f;
            }

            float minimumY = float.PositiveInfinity;
            for (int index = 0; index < colliders.Length; index++)
            {
                if (colliders[index] != null && !colliders[index].isTrigger)
                {
                    minimumY = Mathf.Min(minimumY, colliders[index].bounds.min.y);
                }
            }

            return float.IsPositiveInfinity(minimumY)
                ? 0.5f
                : Mathf.Max(0f, couch.transform.position.y - minimumY);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            m_collectionRadius = Mathf.Max(0.25f, m_collectionRadius);
            m_vehicleDeliveryRadius = Mathf.Max(0.25f, m_vehicleDeliveryRadius);
            m_testTeleportOutsideRadius = Mathf.Max(0.25f, m_testTeleportOutsideRadius);
        }
#endif
    }
}
