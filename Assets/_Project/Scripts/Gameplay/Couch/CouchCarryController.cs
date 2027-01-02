using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Component.Transforming;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Delivery;

namespace CouchGuys.Gameplay.Couch
{
    /// <summary>Server-only carrier contract shared by players and thieves.</summary>
    public interface ICouchCarrierServer
    {
        NetworkObject CarrierNetworkObject { get; }
        bool IsCarrierAvailable { get; }
        Vector3 CalculateDesiredCarryPosition(Vector3 couchCentre);
        Vector3 GetServerMovementIntent();
        void SetCarriedCouchServer(CouchCarryController couch, int pointIndex);
        void ClearCarriedCouchServer(CouchCarryController couch, int pointIndex);
    }

    /// <summary>
    /// Runs the couch's single authoritative Rigidbody simulation on the server.
    /// Every occupied point contributes an independent spring force.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkObject))]
    [DisallowMultipleComponent]
    public sealed partial class CouchCarryController : NetworkBehaviour
    {
        public const int MaximumCarryPoints = 4;
        private readonly SyncVar<bool> m_jetpackLifted = new();
        public bool JetpackLifted => m_jetpackLifted.Value;
        private readonly SyncVar<int> m_deliveryId = new();
        public int DeliveryId => m_deliveryId.Value;
        [Server] public void AssignDeliveryServer(int id) => m_deliveryId.Value = id;

        [Header("References")]
        [SerializeField] private Rigidbody m_rigidbody;
        [SerializeField] private CouchCarryPoint[] m_carryPoints = new CouchCarryPoint[MaximumCarryPoints];
        [SerializeField] private Transform m_modelRoot;
        [SerializeField, Range(0f, .12f)] private float m_impactSquash = .09f;
        private readonly Feedback.VisualSquash m_impactShape = new();
        private float m_nextSquash;
        [SerializeField] private GameObject[] m_modelPrefabs;
        [Tooltip("Shared Easy delivery visual list. Legacy indices remain reserved for the original models.")]
        [SerializeField] private CouchGuys.Gameplay.Delivery.DeliveryTierConfig m_easyDeliveryVisuals;
        [Tooltip("Shared Medium delivery visual list. Uses the same server-selected variant index on every client.")]
        [SerializeField] private DeliveryTierConfig m_mediumDeliveryVisuals;
        [Tooltip("Hard-only saved luxury couch visuals. The server synchronizes the selected index to every client.")]
        [SerializeField] private DeliveryTierConfig m_hardDeliveryVisuals;
        [SerializeField] private CouchCarrySettings m_settings;
        [SerializeField] private SledSettings m_sledSettings;

        [Header("Drag dust")]
        [SerializeField] private DragDustVfx m_dragDustPrefab;
        [Tooltip("Optional ground contact points in body-local space. Leave empty to use the couch collision bounds.")]
        [SerializeField] private Vector3[] m_dragDustContactPoints;

        [Header("Automatic loading")]
        [SerializeField, Min(0f)] private float m_autoLoadingDelay = .25f;
        [SerializeField, Min(0f)] private float m_autoLoadingCooldown = 1.5f;
        private NetworkBehaviour m_autoLoadingTarget;
        private float m_autoLoadingReadyTime;
        private float m_nextAutoLoadingScan;
        private float m_autoLoadingBlockedUntil;

        // The designer controls live in CouchCarrySettings. The remaining
        // physical response is deliberately kept internal so each setting has one job.
        private const float CouchWeight = 35f;
        private const float CarryForce = 500f;
        private const float CarryDamping = 65f;
        private const float MaximumHorizontalForce = 700f;
        private const float RotationInfluence = 0.85f;
        private const float MinimumSlopeAngle = 3f;
        private const float MaximumSlopeAngle = 45f;
        private const float SlopeGravityInfluence = 0.75f;
        private const float SlopeRollingResistance = 0.04f;
        private const float LiftForce = 450f;
        private const float LiftDamping = 55f;
        private const float MaximumLiftForce = 350f;
        private const float SingleCarrierEfficiency = 0.35f;
        private const float MaximumCarrierEfficiency = 1f;
        private const float CarrierCountCurveExponent = 1.55f;
        private const float MinimumConflictEfficiency = 0.45f;
        private const float MaximumMovementAcceleration = 14f;
        private const float MaximumBrakingAcceleration = 8f;
        private const float MaximumReverseAcceleration = 18f;
        private const float SpeedLimitTransitionRate = 5f;
        private const float MaximumAngularVelocity = 9f;
        private const float CarriedUprightStrength = 18f;
        private const float CarriedUprightDamping = 5f;
        private const float MaximumCarriedLeanAngle = 12f;
        private const float MaximumStepHeight = 0.38f;
        private const float StepProbeDistance = 0.42f;
        private const float StepClearance = 0.08f;
        private const float StepLiftAcceleration = 22f;
        private const float MaximumStepUpSpeed = 2.4f;
        private const float FreeMaximumSpeed = 22f;
        private const float MaximumImpactReactionSpeed = 16f;
        private const float VisualPositionFrequency = 7f;
        private const float VisualRotationFrequency = 5f;
        private const bool ShowForceGizmos = false;
        private const float DebugForceScale = 0.002f;
        private const float DefaultMaxCarryDistance = 1f;
        private static readonly float[] s_defaultMoveSpeeds = { 2.5f, 3.5f, 4.5f, 5.5f };

        private readonly SyncVar<int> m_frontLeftOccupant = new(-1);
        private readonly SyncVar<int> m_frontRightOccupant = new(-1);
        private readonly SyncVar<int> m_rearLeftOccupant = new(-1);
        private readonly SyncVar<int> m_rearRightOccupant = new(-1);
        private readonly SyncVar<int> m_movingCarrierCount = new();
        private readonly SyncVar<float> m_cooperationEfficiency = new(1f);
        private readonly SyncVar<int> m_modelVariantIndex = new(-1);
        private readonly SyncVar<NetworkObject> m_loadedTruck = new();
        private readonly SyncVar<NetworkObject> m_mountedHoverboard = new();
        private float m_hoverboardTransition = 1f;
        private Vector3 m_hoverboardStartPosition;
        private Quaternion m_hoverboardStartRotation;
        private bool m_hoverboardReleasePending;
        private readonly SyncVar<Vector3> m_sledMountPosition = new();
        private readonly SyncVar<NetworkObject> m_mountedSled = new();
        private SledController m_appliedSled;
        private readonly SyncVar<int> m_loadedCargoSlot = new(-1);
        private readonly SyncVar<bool> m_depotTransportActive = new();
        private readonly SyncVar<bool> m_dragDustGrounded = new();
        private DragDustVfx m_dragDust;
        private readonly ICouchCarrierServer[] m_serverOccupants = new ICouchCarrierServer[MaximumCarryPoints];
        private readonly Vector3[] m_debugHorizontalForces = new Vector3[MaximumCarryPoints];
        private readonly Vector3[] m_debugLiftForces = new Vector3[MaximumCarryPoints];
        private readonly Vector3[] m_debugMovementIntents = new Vector3[MaximumCarryPoints];
        private Vector3 m_groundNormal = Vector3.up;
        private float m_lastGroundContactTime = float.NegativeInfinity;
        private float m_currentMaximumMovementSpeed;
        private int m_previousCarrierCount;
        private GameObject m_modelInstance;
        private int m_appliedModelVariantIndex = -1;
        private Collider[] m_colliders;
        private BoxCollider m_visualCollider;
        private Bounds m_originalVisualColliderBounds;
        private Bounds m_originalCargoBounds;
        private Vector3[] m_originalCarryPointPositions;
        private readonly RaycastHit[] m_stepHits = new RaycastHit[12];
        private readonly RaycastHit[] m_sledRecoveryHits = new RaycastHit[32];
        private readonly Collider[] m_sledRecoveryOverlaps = new Collider[32];
        private float m_nextSledGroundRecovery;
        private readonly List<Collider> m_ignoredCharacterContacts = new();
        private Coroutine m_cargoTransition;
        private Bounds m_cargoBounds;
        private readonly System.Collections.Generic.List<Collider> m_cargoIgnoredColliders = new();
        private PhysicsMaterial m_runtimePhysicsMaterial;
        private Vector3 m_smoothedCarryVelocity;
        private Vector3 m_visualScale = Vector3.one;
        private Vector3 m_visualScaleVelocity;
        private Vector3 m_visualEuler;
        private Vector3 m_visualEulerVelocity;
        private Vector3 m_visualImpulseEuler;
        private Vector3 m_lastVisualPosition;
        private Vector3 m_visualWorldVelocity;
        private bool m_visualPositionInitialized;
        private bool m_wasCarried;
        private bool m_visualWasCarried;
        private Quaternion m_modelBaseRotation;
        private Vector3 m_modelBaseScale = Vector3.one;

        public Rigidbody CouchRigidbody => m_rigidbody;
        private float m_grappleFlickSpeedLimitUntil;
        private float m_grappleFlickSpeedLimit;

        internal bool CanBatLaunch => !IsSled && !IsLoaded && IsPickupAvailable && !CatapultInFlight &&
            m_rigidbody != null && !m_rigidbody.isKinematic;

        [Server]
        internal bool TryBatLaunchServer(Vector3 impulse, Vector3 spin)
        {
            if (!CanBatLaunch) return false;
            // Grips would immediately clamp the launch to walking speed.
            ReleaseAllOccupantsServer();
            UpdateCarriedPhysicsState(false);
            ApplyLaunchImpulse(impulse, spin, FreeMaximumSpeed);
            return true;
        }

        [Server]
        internal void ApplyGrappleFlickServer(Vector3 impulse, Vector3 spin, float maximumSpeed, float duration)
        {
            if (IsLoaded || !IsPickupAvailable || m_rigidbody == null || m_rigidbody.isKinematic) return;
            m_grappleFlickSpeedLimit = Mathf.Max(FreeMaximumSpeed, maximumSpeed);
            m_grappleFlickSpeedLimitUntil = Time.time + duration;
            ApplyLaunchImpulse(impulse, spin, maximumSpeed);
        }

        private void ApplyLaunchImpulse(Vector3 impulse, Vector3 spin, float maximumSpeed)
        {
            m_rigidbody.linearVelocity = Vector3.ClampMagnitude(m_rigidbody.linearVelocity + impulse, maximumSpeed);
            m_rigidbody.AddTorque(spin, ForceMode.VelocityChange);
            if (!IsSled) LaunchSurfersObserversRpc(m_rigidbody.linearVelocity, 0d);
            m_rigidbody.WakeUp();
        }
        public float Weight => CouchWeight;
        internal float ExhaustedSpeedMultiplier => m_settings != null
            ? m_settings.ExhaustedSpeedMultiplier
            : 0.25f;
        public float MaxCarryDistance => m_settings != null
            ? m_settings.MaxCarryDistance
            : DefaultMaxCarryDistance;
        public int ActiveCarrierCount => CountActiveCarriers();
        public bool HasRecentGroundContact => IsServerInitialized
            ? Time.fixedTime - m_lastGroundContactTime <= Time.fixedDeltaTime * 1.5f
            : m_dragDustGrounded.Value;
        public int MovingCarrierCount => m_movingCarrierCount.Value;
        public float CurrentCooperationEfficiency => m_cooperationEfficiency.Value;
        public Vector3 CurrentVelocity => IsServerInitialized && m_rigidbody != null
            ? m_rigidbody.linearVelocity
            : m_visualWorldVelocity;
        public int ModelVariantIndex => m_modelVariantIndex.Value;
        public bool IsSled => m_sledSettings != null;
        public float MovementSpeedMultiplier => m_sledSettings != null ? m_sledSettings.MovementSpeedMultiplier : 1f;
        public float StaminaDrainMultiplier => m_sledSettings != null ? m_sledSettings.StaminaDrainMultiplier : 1f;
        internal SledController MountedSled => m_mountedSled.Value != null ? m_mountedSled.Value.GetComponent<SledController>() : null;
        internal Vector3 SledMountPosition => m_sledMountPosition.Value;
        public bool IsLoaded => m_loadedTruck.Value != null || m_mountedSled.Value != null || m_mountedHoverboard.Value != null;
        internal NetworkObject MountedHoverboardObject => m_mountedHoverboard.Value;
        public NetworkObject LoadedTruckObject => m_loadedTruck.Value;
        public int LoadedCargoSlot => m_loadedCargoSlot.Value;
        public bool IsPickupAvailable => !m_depotTransportActive.Value && m_cargoTransition == null && m_mountedSled.Value == null && m_mountedHoverboard.Value == null;
        internal bool IsCargoTransitioning => m_cargoTransition != null || m_mountedHoverboard.Value != null && m_hoverboardTransition < 1f;
        internal Bounds CargoBounds => m_cargoBounds;
        // Delivery completion still requires a player carrier; thieves contribute to
        // physics but cannot accidentally complete the job for the party.
        internal int ServerCarrierCount => IsServerInitialized
            ? (MountedSled != null ? MountedSled.CarryController.ServerCarrierCount : CountPlayerCarriers()) : 0;

        internal int ValidServerCarrierCount
        {
            get
            {
                if (!IsServerInitialized) return 0;
                int count = 0;
                for (int index = 0; index < MaximumCarryPoints; index++)
                {
                    ICouchCarrierServer carrier = m_serverOccupants[index];
                    if (carrier != null && carrier.IsCarrierAvailable) count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            m_rigidbody ??= GetComponent<Rigidbody>();
            m_colliders = GetComponentsInChildren<Collider>(true);
            // Capture geometry before cargo disables the colliders (disabled bounds are empty).
            bool foundCargoBounds = false;
            foreach (Collider collider in m_colliders)
            {
                if (!collider.enabled || collider.isTrigger) continue;
                BoxCollider box = collider as BoxCollider;
                Bounds geometry = box != null ? new Bounds(box.center, box.size) : collider.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = geometry.center + Vector3.Scale(geometry.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    Vector3 local = transform.InverseTransformPoint(box != null ? box.transform.TransformPoint(point) : point);
                    if (!foundCargoBounds) { m_cargoBounds = new Bounds(local, Vector3.zero); foundCargoBounds = true; }
                    else m_cargoBounds.Encapsulate(local);
                }
            }
            if (!foundCargoBounds) m_cargoBounds = new Bounds(Vector3.up * .45f, new Vector3(2.1f, .9f, .9f));
            m_originalCargoBounds = m_cargoBounds;
            m_visualCollider = GetComponent<BoxCollider>();
            if (m_visualCollider != null)
                m_originalVisualColliderBounds = new Bounds(m_visualCollider.center, m_visualCollider.size);
            if (m_modelRoot != null)
            {
                m_modelBaseRotation = m_modelRoot.localRotation;
                m_modelBaseScale = m_modelRoot.localScale;
                m_visualScale = m_modelBaseScale;
            }
            m_modelVariantIndex.OnChange += OnModelVariantChanged;
            m_loadedTruck.OnChange += OnLoadedTruckChanged;
            m_mountedHoverboard.OnChange += OnHoverboardChanged;
            m_mountedSled.OnChange += OnMountedSledChanged;
            m_sledMountPosition.OnChange += OnSledMountPositionChanged;
            ApplyWeightAndStability();
            ApplyRuntimePhysicsConfiguration();
            ConfigureColliderMaterials();
            if (m_settings == null)
            {
                Debug.LogError("CouchCarryController requires one CouchCarrySettings asset.", this);
            }
            // No peer simulates before FishNet assigns authority. The server switches
            // this body back to dynamic in OnStartServer.
            m_rigidbody.isKinematic = true;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_rigidbody.isKinematic = false;
            ReleaseAllOccupantsServer();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyModelVariant(m_modelVariantIndex.Value);
            ApplyLoadedStateImmediately();
            // Initial state for a late observer is already fully attached.
            if (m_mountedHoverboard.Value != null) m_hoverboardTransition = 1f;
            if (!IsServerInitialized)
            {
                m_rigidbody.isKinematic = true;
            }
            if (m_dragDustPrefab != null && m_dragDust == null)
                m_dragDust = Instantiate(m_dragDustPrefab, transform, false);
        }

        public override void OnStopClient()
        {
            m_impactShape.Stop();
            if (m_dragDust != null) m_dragDust.ResetEffect();
            base.OnStopClient();
        }

        public override void OnStopServer()
        {
            if (m_loadedTruck.Value != null && m_loadedTruck.Value.TryGetComponent(out TruckController truck))
                truck.ForgetCouchServer(this);
            if (m_mountedHoverboard.Value != null && m_mountedHoverboard.Value.TryGetComponent(out MagneticHoverboardController board))
                board.ForgetCouchServer(this);
            UnmountFromSledServer();
            ReleaseAllOccupantsServer();
            ClearCharacterContacts();
            base.OnStopServer();
        }

        internal bool TryGetDeliveryVehicle(out Transform vehicle)
        {
            vehicle = null;
            if (m_loadedTruck.Value != null)
            {
                if (!m_loadedTruck.Value.TryGetComponent(out TruckController truck) || truck.IsGetawayTruck) return false;
                vehicle = truck.transform;
            }
            else if (MountedSled != null) vehicle = MountedSled.transform;
            else if (m_mountedHoverboard.Value != null &&
                m_mountedHoverboard.Value.TryGetComponent(out MagneticHoverboardController board)) vehicle = board.transform;
            return vehicle != null;
        }

        internal Transform CreateDeliveryVisual()
        {
            if (m_modelInstance == null) return null;
            var visual = Instantiate(m_modelInstance, m_modelInstance.transform.position, m_modelInstance.transform.rotation);
            visual.transform.localScale = m_modelInstance.transform.lossyScale;
            foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var body in visual.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            return visual.transform;
        }

        private void OnDestroy()
        {
            m_impactShape.Stop();
            ClearCharacterContacts();
            m_modelVariantIndex.OnChange -= OnModelVariantChanged;
            m_loadedTruck.OnChange -= OnLoadedTruckChanged;
            m_mountedHoverboard.OnChange -= OnHoverboardChanged;
            m_mountedSled.OnChange -= OnMountedSledChanged;
            m_sledMountPosition.OnChange -= OnSledMountPositionChanged;
            if (m_appliedSled != null) m_appliedSled.ForgetMountedCouch(this);
            if (m_runtimePhysicsMaterial != null)
            {
                Destroy(m_runtimePhysicsMaterial);
            }
        }

        /// <summary>Selects the visual and its optional grab positions. Carry points and physics stay on the shared root.</summary>
        [Server]
        public void SelectRandomModelVariantServer(bool easyDelivery = false)
        {
            SelectDeliveryModelVariantServer(easyDelivery ? DeliveryTier.Easy : DeliveryTier.Hard);
        }

        [Server]
        public void SelectDeliveryModelVariantServer(DeliveryTier tier)
        {
            if (!IsServerInitialized) return;

            GetModelVariantRange(tier, out int first, out int count);
            if (count == 0) return;
            m_modelVariantIndex.Value = first + Random.Range(0, count);
            ApplyModelVariant(m_modelVariantIndex.Value);
        }

        private void GetModelVariantRange(DeliveryTier tier, out int first, out int count)
        {
            int legacyCount = m_modelPrefabs != null ? m_modelPrefabs.Length : 0;
            int easyCount = m_easyDeliveryVisuals != null ? m_easyDeliveryVisuals.CouchVisualCount : 0;
            int mediumCount = m_mediumDeliveryVisuals != null ? m_mediumDeliveryVisuals.CouchVisualCount : 0;
            first = 0;
            count = legacyCount;
            if (tier == DeliveryTier.Easy && easyCount > 0)
            {
                first = legacyCount;
                count = easyCount;
            }
            else if (tier == DeliveryTier.Medium && mediumCount > 0)
            {
                first = legacyCount + easyCount;
                count = mediumCount;
            }
            else if (tier == DeliveryTier.Hard && m_hardDeliveryVisuals != null && m_hardDeliveryVisuals.CouchVisualCount > 0)
            {
                first = legacyCount + easyCount + mediumCount;
                count = m_hardDeliveryVisuals.CouchVisualCount;
            }
        }

        private void OnModelVariantChanged(int previousIndex, int nextIndex, bool asServer)
        {
            ApplyModelVariant(nextIndex);
        }

        private void ApplyModelVariant(int selectedIndex)
        {
            GameObject prefab = ResolveModelVariant(selectedIndex);
            if (prefab == null ||
                (m_appliedModelVariantIndex == selectedIndex && m_modelInstance != null))
            {
                return;
            }

            if (m_modelInstance != null)
            {
                Destroy(m_modelInstance);
            }

            Transform modelRoot = m_modelRoot != null ? m_modelRoot : transform;
            m_modelInstance = Instantiate(prefab, modelRoot, false);
            m_modelInstance.name = prefab.name;
            var profile = prefab.GetComponent<CouchVisualBounds>();
            ApplyGrabPointOverrides(profile);
            if (m_visualCollider != null)
            {
                Bounds bounds = profile != null ? profile.CollisionBounds : m_originalVisualColliderBounds;
                m_visualCollider.center = bounds.center;
                m_visualCollider.size = bounds.size;
                m_cargoBounds = profile != null ? bounds : m_originalCargoBounds;
            }
            m_appliedModelVariantIndex = selectedIndex;
        }

        private void ApplyGrabPointOverrides(CouchVisualBounds profile)
        {
            if (m_carryPoints == null) return;
            // Capture authored defaults once, before the first model applies overrides.
            // Store parent-local positions so custom CarryPoints transforms are preserved.
            if (m_originalCarryPointPositions == null)
            {
                m_originalCarryPointPositions = new Vector3[m_carryPoints.Length];
                for (int i = 0; i < m_carryPoints.Length; i++)
                    if (m_carryPoints[i] != null)
                        m_originalCarryPointPositions[i] = m_carryPoints[i].transform.localPosition;
            }

            for (int i = 0; i < m_carryPoints.Length; i++)
            {
                var point = m_carryPoints[i];
                if (point == null) continue;
                if (profile != null && profile.TryGetGrabPosition(point.PointIndex, out Vector3 position))
                    point.transform.position = transform.TransformPoint(position);
                else
                    point.transform.localPosition = m_originalCarryPointPositions[i];
            }
        }

        private GameObject ResolveModelVariant(int index)
        {
            int legacyCount = m_modelPrefabs != null ? m_modelPrefabs.Length : 0;
            if (index < 0) return null;
            if (index < legacyCount) return m_modelPrefabs[index];
            index -= legacyCount;
            int easyCount = m_easyDeliveryVisuals != null ? m_easyDeliveryVisuals.CouchVisualCount : 0;
            if (index < easyCount) return m_easyDeliveryVisuals.GetCouchVisual(index);
            index -= easyCount;
            int mediumCount = m_mediumDeliveryVisuals != null ? m_mediumDeliveryVisuals.CouchVisualCount : 0;
            if (index < mediumCount) return m_mediumDeliveryVisuals.GetCouchVisual(index);
            return m_hardDeliveryVisuals != null ? m_hardDeliveryVisuals.GetCouchVisual(index - mediumCount) : null;
        }

        private void FixedUpdate()
        {
            if (IsServerInitialized && (IsLoaded || !IsPickupAvailable || CatapultInFlight ||
                BalloonLiftEffect.IsLifted(this))) StopSpin();
            UpdateHoverboardTransportServer();
            UpdateTrolleyTransportServer();
            if (BalloonLiftEffect.IsLifted(this)) return;
            if (IsServerInitialized && m_dragDustPrefab != null)
                m_dragDustGrounded.Value = IsPickupAvailable && !IsLoaded && !m_rigidbody.isKinematic &&
                    Time.fixedTime - m_lastGroundContactTime <= Time.fixedDeltaTime * 1.5f;

            // Host/client initialization may reconfigure the Rigidbody after spawn.
            // The conveyor retains pose ownership until the server releases pickup.
            if (IsServerInitialized && m_depotTransportActive.Value)
            {
                if (m_rigidbody != null)
                {
                    m_rigidbody.isKinematic = true;
                    m_rigidbody.interpolation = RigidbodyInterpolation.None;
                }
                return;
            }
            if (IsServerInitialized) UpdateCargoCollisionRecovery();
            if (IsServerInitialized) RestoreCharacterContacts();
            if (IsServerInitialized) UpdateAutomaticLoadingServer();
            if (!IsServerInitialized || IsLoaded || m_cargoTransition != null || m_rigidbody == null || m_rigidbody.isKinematic)
            {
                return;
            }

            if (UpdateCatapultFlightServer()) return;
            m_jetpackLifted.Value = false;
            foreach (var occupant in m_serverOccupants)
                if (occupant is PlayerCouchCarrier player && player.TryGetComponent(out PlayerWeaponController pack) && pack.JetpackActive)
                    m_jetpackLifted.Value = true;
            int carrierCount = CountServerCarriers();
            UpdateCarriedPhysicsState(carrierCount > 0);
            Vector3 combinedMovementIntent = CalculateCombinedMovementIntent(
                out float totalIntentMagnitude,
                out int movingCarrierCount,
                out int sprintingCarrierCount);
            RecoverSledGround(combinedMovementIntent);
            m_movingCarrierCount.Value = movingCarrierCount;
            float cooperationEfficiency = CalculateCooperationEfficiency(
                movingCarrierCount,
                combinedMovementIntent,
                totalIntentMagnitude);
            m_cooperationEfficiency.Value = cooperationEfficiency;
            float totalCarrierEfficiency = CalculateTotalCarrierEfficiency(carrierCount);
            float perCarrierEfficiency = carrierCount > 0 ? totalCarrierEfficiency / carrierCount : 0f;
            float cooperationForceScale = Mathf.Lerp(
                MinimumConflictEfficiency,
                1f,
                cooperationEfficiency);
            float configuredSpeed = carrierCount > 0 ? GetConfiguredMoveSpeed(carrierCount) * GetCarrierBoostMultiplier() : 0f;
            // Average the bonus across all attached carriers; it never stacks per player.
            if (m_settings != null)
                configuredSpeed *= m_settings.GetSprintSpeedMultiplier(sprintingCarrierCount, carrierCount);
            UpdateCarryTricks(carrierCount, movingCarrierCount, sprintingCarrierCount,
                combinedMovementIntent, totalIntentMagnitude, configuredSpeed);
            float weightForce = CouchWeight * Mathf.Abs(Physics.gravity.y);
            // Static support remains below gravity so the couch cannot float without
            // a positive grip-height error contributing spring lift.
            float totalSupportFraction = Mathf.Min(0.9f, totalCarrierEfficiency);
            float supportPerCarrier = carrierCount > 0
                ? weightForce * totalSupportFraction / carrierCount
                : 0f;

            float downhillResistance = 0f;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                ClearDebugForces(index);
                ICouchCarrierServer carrier = m_serverOccupants[index];
                CouchCarryPoint carryPoint = GetPoint(index);
                if (carrier == null)
                {
                    if (IsPointOccupied(index))
                    {
                        SetOccupantObjectId(index, -1);
                    }

                    continue;
                }

                if (!carrier.IsCarrierAvailable || carryPoint == null)
                {
                    ReleasePointServer(index, carrier);
                    continue;
                }

                Vector3 pointPosition = carryPoint.transform.position;
                Vector3 targetPosition = carrier.CalculateDesiredCarryPosition(m_rigidbody.worldCenterOfMass);
                Vector3 pointVelocity = m_rigidbody.GetPointVelocity(pointPosition);
                Vector3 movementIntent = carrier.GetServerMovementIntent();

                float staminaSpeed = GetCarrierStaminaSpeedMultiplier(carrier);
                // Exhausted grips cannot pin the couch uphill. Healthy grips retain
                // their full share of braking even with an exhausted teammate.
                float gripDownhillResistance = staminaSpeed < 1f ? 0f : 1f;
                downhillResistance += gripDownhillResistance;
                Vector3 horizontalError = Vector3.ProjectOnPlane(targetPosition - pointPosition, Vector3.up);
                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(pointVelocity, Vector3.up);
                Vector3 horizontalForce = CalculateHorizontalCarryForce(
                    horizontalError,
                    horizontalVelocity,
                    movementIntent,
                    configuredSpeed * staminaSpeed,
                    perCarrierEfficiency * staminaSpeed,
                    cooperationForceScale);
                horizontalForce = IsSpinning ? Vector3.zero : PreserveDownhillMotion(horizontalForce, gripDownhillResistance);

                float heightError = targetPosition.y - pointPosition.y;
                float liftForce = CalculateGripLift(IsSled, supportPerCarrier, heightError, pointVelocity.y);
                if (!IsSled && m_jetpackLifted.Value)
                {
                    float limit = carrier is PlayerCouchCarrier player && player.TryGetComponent(out PlayerWeaponController pack) &&
                        pack.JetpackActive ? pack.JetpackDefinition.CarryLiftForce : MaximumLiftForce;
                    liftForce = CalculateJetpackGripLift(supportPerCarrier, heightError, pointVelocity.y, limit);
                }
                Vector3 verticalForce = Vector3.up * liftForce;

                // Translation and rotation are applied explicitly. This preserves the
                // physical torque of an off-centre grip while ensuring that the same
                // world-space movement intent always contributes the same translation,
                // regardless of which corner is occupied or how the couch is rotated.
                m_rigidbody.AddForce(horizontalForce, ForceMode.Force);
                m_rigidbody.AddTorque(CalculateHorizontalCarryTorque(
                    m_rigidbody.worldCenterOfMass,
                    pointPosition,
                    horizontalForce), ForceMode.Force);
                m_rigidbody.AddForceAtPosition(verticalForce, pointPosition, ForceMode.Force);

                m_debugHorizontalForces[index] = horizontalForce;
                m_debugLiftForces[index] = verticalForce;
                m_debugMovementIntents[index] = movementIntent;
            }

            if (m_previousCarrierCount == 0 && carrierCount > 0)
            {
                // Acceleration still starts from the current Rigidbody velocity; only
                // initialise the cap so attaching never snaps an already-moving couch.
                m_currentMaximumMovementSpeed = configuredSpeed;
            }

            m_currentMaximumMovementSpeed = Mathf.MoveTowards(
                m_currentMaximumMovementSpeed,
                configuredSpeed,
                SpeedLimitTransitionRate * Time.fixedDeltaTime);
            m_previousCarrierCount = carrierCount;

            Vector3 averageIntent = movingCarrierCount > 0
                ? combinedMovementIntent / movingCarrierCount
                : Vector3.zero;
            Vector3 targetCarryVelocity = CalculateDesiredCarryVelocity(
                combinedMovementIntent,
                movingCarrierCount,
                m_currentMaximumMovementSpeed);
            float velocityResponse = targetCarryVelocity.sqrMagnitude > 0.01f ? 7f : 3.5f;
            m_smoothedCarryVelocity = Vector3.Lerp(
                m_smoothedCarryVelocity,
                targetCarryVelocity,
                1f - Mathf.Exp(-velocityResponse * Time.fixedDeltaTime));
            Vector3 desiredVelocity = m_smoothedCarryVelocity;
            Vector3 horizontalCouchVelocity = Vector3.ProjectOnPlane(
                m_rigidbody.linearVelocity,
                Vector3.up);
            float accelerationLimit = SelectAccelerationLimit(horizontalCouchVelocity, desiredVelocity);
            Vector3 velocityChange = Vector3.MoveTowards(
                horizontalCouchVelocity,
                desiredVelocity,
                accelerationLimit * Time.fixedDeltaTime) - horizontalCouchVelocity;
            Vector3 movementAcceleration = velocityChange / Time.fixedDeltaTime;
            if (carrierCount > 0)
            {
                movementAcceleration = PreserveDownhillMotion(
                    movementAcceleration, downhillResistance / carrierCount);
                m_rigidbody.AddForce(movementAcceleration, ForceMode.Acceleration);
                ApplyStepAssistance(averageIntent);
                ApplyCarriedUprightTorque();
            }

            ApplySlopeForces();

            LimitHorizontalVelocity(carrierCount > 0 ? m_currentMaximumMovementSpeed : 0f);
            LimitExtremeFreeMotion(carrierCount == 0);
        }

        private void LateUpdate()
        {
            if (RenderHoverboardTransport()) return;
            if(RenderTrolleyTransport()) return;
            if (IsClientInitialized && m_dragDust != null)
                m_dragDust.Tick(transform, m_cargoBounds, m_dragDustContactPoints,
                    m_dragDustGrounded.Value && IsPickupAvailable && !IsLoaded,
                    IsServerInitialized, CurrentVelocity, Time.deltaTime);

            if (m_cargoTransition == null && m_loadedTruck.Value != null &&
                m_loadedTruck.Value.TryGetComponent(out TruckController truck) && truck.IsHoverTruck)
            {
                Transform point = truck.GetCargoPoint(m_loadedCargoSlot.Value);
                if (point != null)
                {
                    if (transform.parent != point) ApplyLoadedStateImmediately();
                    transform.localPosition = Vector3.zero;
                    if (truck.Settings.AutoPositionLoadedCouches) transform.localRotation = Quaternion.identity;
                    // Keep the kinematic body's cached world pose aligned with its moving
                    // parent so a physics update cannot introduce drift under suspension.
                    if (m_rigidbody != null && m_rigidbody.isKinematic)
                    {
                        m_rigidbody.position = transform.position;
                        m_rigidbody.rotation = transform.rotation;
                    }
                    return;
                }
            }
            if (!m_hoverboardReleasePending && m_mountedHoverboard.Value != null &&
                m_mountedHoverboard.Value.TryGetComponent(out MagneticHoverboardController board) && board.CouchAnchor != null)
            {
                if (transform.parent != board.CouchAnchor) ApplyLoadedStateImmediately();
                m_hoverboardTransition = Mathf.MoveTowards(m_hoverboardTransition, 1f, board.Settings.AttachmentTransitionSpeed * Time.deltaTime);
                float t = Mathf.SmoothStep(0f, 1f, m_hoverboardTransition);
                transform.localPosition = Vector3.Lerp(m_hoverboardStartPosition, Vector3.zero, t);
                transform.localRotation = Quaternion.Slerp(m_hoverboardStartRotation, Quaternion.identity, t);
                return;
            }
            if (m_modelRoot == null || IsLoaded || m_cargoTransition != null)
            {
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            bool visuallyCarried = ActiveCarrierCount > 0;
            if (visuallyCarried != m_visualWasCarried)
            {
                m_visualWasCarried = visuallyCarried;
                m_visualImpulseEuler += new Vector3(
                    visuallyCarried ? -4f : 5f,
                    0f,
                    Random.Range(-4f, 4f));
            }
            if (!m_visualPositionInitialized)
            {
                m_lastVisualPosition = transform.position;
                m_visualPositionInitialized = true;
            }

            Vector3 measuredVelocity = (transform.position - m_lastVisualPosition) / dt;
            m_lastVisualPosition = transform.position;
            Vector3 acceleration = (measuredVelocity - m_visualWorldVelocity) / dt;
            m_visualWorldVelocity = Vector3.Lerp(m_visualWorldVelocity, measuredVelocity,
                1f - Mathf.Exp(-8f * dt));

            Vector3 localVelocity = transform.InverseTransformDirection(m_visualWorldVelocity);
            Vector3 localAcceleration = transform.InverseTransformDirection(acceleration);
            if (visuallyCarried && !IsSled && !UI.GameSettings.ReducedMotion)
            {
                // Compress the upholstery on sudden braking without moving the riding surface.
                float braking = -Vector3.Dot(localVelocity.normalized, localAcceleration);
                float squash = Mathf.Clamp01(braking / 65f) * Mathf.Clamp01(localVelocity.magnitude / 2f);
                m_visualScaleVelocity += Vector3.Scale(m_modelBaseScale,
                    new Vector3(.5f, -1f, .5f)) * (squash * 35f * dt);
            }
            Vector3 targetEuler = new Vector3(
                Mathf.Clamp(-localVelocity.z * 1.1f - localAcceleration.z * 0.08f, -8f, 8f),
                0f,
                Mathf.Clamp(localVelocity.x * 1.25f + localAcceleration.x * 0.09f, -10f, 10f));
            targetEuler += m_visualImpulseEuler;
            m_visualImpulseEuler = Vector3.MoveTowards(m_visualImpulseEuler, Vector3.zero, 45f * dt);
            m_visualEuler = Vector3.SmoothDamp(
                m_visualEuler, targetEuler, ref m_visualEulerVelocity,
                1f / VisualRotationFrequency, Mathf.Infinity, dt);
            m_visualScale = Vector3.SmoothDamp(
                m_visualScale, m_modelBaseScale, ref m_visualScaleVelocity,
                1f / VisualPositionFrequency, Mathf.Infinity, dt);
            m_modelRoot.localRotation = m_modelBaseRotation * Quaternion.Euler(m_visualEuler);
            m_modelRoot.localScale = m_visualScale;
        }

        public float CalculateCarrierMovementSpeedMultiplier()
        {
            float carrierProgress = Mathf.InverseLerp(1f, MaximumCarryPoints, ActiveCarrierCount);
            return Mathf.Lerp(0.65f, 0.95f, carrierProgress) * MovementSpeedMultiplier;
        }

        public CouchCarryPoint GetPoint(int pointIndex)
        {
            return IsValidPointIndex(pointIndex) && m_carryPoints != null && pointIndex < m_carryPoints.Length
                ? m_carryPoints[pointIndex]
                : null;
        }

        /// <summary>
        /// Prevents an attached carrier from being displaced by the couch it is
        /// controlling. Other players and world objects continue to collide normally.
        /// </summary>
        internal void SetCarrierCollisionIgnored(Collider carrierCollider, bool ignored)
        {
            if (IsSled && TryGetComponent(out SledController sled)) sled.SetCargoCarrierCollisionIgnored(carrierCollider, ignored);
            if (carrierCollider == null || m_colliders == null)
            {
                return;
            }

            for (int index = 0; index < m_colliders.Length; index++)
            {
                Collider couchCollider = m_colliders[index];
                if (couchCollider != null && couchCollider != carrierCollider)
                {
                    Physics.IgnoreCollision(carrierCollider, couchCollider, ignored);
                }
            }
        }

        public bool IsPointOccupied(int pointIndex)
        {
            return GetOccupantObjectId(pointIndex) >= 0;
        }

        public int GetOccupantObjectId(int pointIndex)
        {
            return pointIndex switch
            {
                0 => m_frontLeftOccupant.Value,
                1 => m_frontRightOccupant.Value,
                2 => m_rearLeftOccupant.Value,
                3 => m_rearRightOccupant.Value,
                _ => -1
            };
        }

        internal bool TryGrabPointServer(PlayerCouchCarrier carrier, int pointIndex)
        {
            return TryGrabPointServer((ICouchCarrierServer)carrier, pointIndex);
        }

        internal bool TryGrabPointServer(ICouchCarrierServer carrier, int pointIndex)
        {
            if (BalloonLiftEffect.IsLifted(this)) return false;
            if (carrier is CouchGuys.Gameplay.Enemies.ThiefNavigator &&
                CouchGuys.Gameplay.Depot.DepotSafeZone.Contains(transform.position)) return false;
            if (!IsServerInitialized || !IsPickupAvailable || m_loadedTruck.Value != null || carrier == null || !carrier.IsCarrierAvailable ||
                !IsValidPointIndex(pointIndex) || GetPoint(pointIndex) == null || IsPointOccupied(pointIndex))
            {
                return false;
            }

            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (m_serverOccupants[index] == carrier)
                {
                    return false;
                }
            }

            UnmountFromSledServer();
            m_serverOccupants[pointIndex] = carrier;
            SetOccupantObjectId(pointIndex, carrier.CarrierNetworkObject.ObjectId);
            carrier.SetCarriedCouchServer(this, pointIndex);
            PlayGrabSoundObserversRpc(carrier.CarrierNetworkObject.transform.position, Random.Range(0, int.MaxValue));
            return true;
        }

        // Unbuffered event: owners and nearby observers hear it once; late joiners do not replay old grabs.
        [ObserversRpc]
        private void PlayGrabSoundObserversRpc(Vector3 emitterPosition, int seed)
        {
            WeaponAudioEmitter.PlayCarryGrab(emitterPosition, seed);
        }

        /// <summary>Temporarily hands authoritative motion to the depot conveyor.</summary>
        [Server]
        public void SetDepotTransportActiveServer(bool active)
        {
            if (!IsServerInitialized || m_rigidbody == null) return;
            if (active) ReleaseAllOccupantsServer();
            m_depotTransportActive.Value = active;
            if (!m_rigidbody.isKinematic)
            {
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }
            m_rigidbody.isKinematic = active;
            m_rigidbody.interpolation = active
                ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            if (!active)
            {
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>Hand off the belt's velocity to normal server physics at the discharge lip.</summary>
        [Server]
        public void ReleaseDepotTransportServer(Vector3 exitVelocity)
        {
            if (!IsServerInitialized || m_rigidbody == null) return;
            SetDepotTransportActiveServer(false);
            m_rigidbody.linearVelocity = exitVelocity;
            m_rigidbody.WakeUp();
        }

        internal PlayerCouchCarrier GetFirstHumanCarrierServer(PlayerCouchCarrier excludedCarrier)
        {
            if (!IsServerInitialized)
            {
                return null;
            }

            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                PlayerCouchCarrier carrier = m_serverOccupants[index] as PlayerCouchCarrier;
                if (carrier != null && carrier != excludedCarrier && carrier.Owner.IsValid)
                {
                    return carrier;
                }
            }

            return null;
        }

        internal PlayerCouchCarrier GetPlayerCarrierServer(int preferredPointIndex)
        {
            if (!IsServerInitialized) return null;
            int start = Mathf.Clamp(preferredPointIndex, 0, MaximumCarryPoints - 1);
            for (int offset = 0; offset < MaximumCarryPoints; offset++)
            {
                int index = (start + offset) % MaximumCarryPoints;
                if (m_serverOccupants[index] is PlayerCouchCarrier carrier &&
                    ((ICouchCarrierServer)carrier).IsCarrierAvailable)
                {
                    return carrier;
                }
            }
            return null;
        }

        internal void ReleasePointServer(int pointIndex, PlayerCouchCarrier expectedCarrier)
        {
            ReleasePointServer(pointIndex, (ICouchCarrierServer)expectedCarrier);
        }

        internal void ReleasePointServer(int pointIndex, ICouchCarrierServer expectedCarrier)
        {
            if (!IsServerInitialized || !IsValidPointIndex(pointIndex))
            {
                return;
            }

            ICouchCarrierServer occupant = m_serverOccupants[pointIndex];
            if (occupant == null || (expectedCarrier != null && occupant != expectedCarrier))
            {
                return;
            }

            StopSpin();
            m_serverOccupants[pointIndex] = null;
            SetOccupantObjectId(pointIndex, -1);
            occupant.ClearCarriedCouchServer(this, pointIndex);
        }

        internal bool IsCarrierColliderServer(Collider hit)
        {
            foreach (var carrier in m_serverOccupants)
                if (carrier != null && carrier.CarrierNetworkObject != null &&
                    hit.transform.IsChildOf(carrier.CarrierNetworkObject.transform)) return true;
            return false;
        }

        private void UpdateAutomaticLoadingServer()
        {
            if (!IsSpawned || IsSled || IsLoaded || !IsPickupAvailable || IsCargoTransitioning ||
                !HasHumanCarrierServer() || Time.time < m_autoLoadingBlockedUntil)
            {
                m_autoLoadingTarget = null;
                return;
            }
            if (Time.time < m_nextAutoLoadingScan) return;
            m_nextAutoLoadingScan = Time.time + .1f;

            NetworkBehaviour target = null;
            foreach (var truck in TruckController.ActiveTrucks)
                if (truck.TryAutoLoadCouchServer(this, false)) { target = truck; break; }
            if (target == null)
                foreach (var sled in SledController.ActiveSleds)
                    if (sled.TryAutoLoadCouchServer(this, false)) { target = sled; break; }
            if (target == null)
                foreach (var board in MagneticHoverboardController.ActiveBoards)
                    if (board.TryAutoLoadCouchServer(this, false)) { target = board; break; }

            if (target != m_autoLoadingTarget)
            {
                m_autoLoadingTarget = target;
                m_autoLoadingReadyTime = Time.time + m_autoLoadingDelay;
            }
            if (target == null || Time.time < m_autoLoadingReadyTime) return;
            // Revalidate capacity and range at commit time. Only the server changes
            // attachment and releases grips, using the existing replicated state.
            switch (target)
            {
                case TruckController truck: truck.TryAutoLoadCouchServer(this, true); break;
                case SledController sled: sled.TryAutoLoadCouchServer(this, true); break;
                case MagneticHoverboardController board: board.TryAutoLoadCouchServer(this, true); break;
            }
            m_autoLoadingTarget = null;
        }

        internal void ReleaseAllOccupantsServer()
        {
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                ICouchCarrierServer occupant = m_serverOccupants[index];
                m_serverOccupants[index] = null;
                SetOccupantObjectId(index, -1);
                if (occupant != null)
                {
                    occupant.ClearCarriedCouchServer(this, index);
                }
            }
        }

        [Server]
        internal bool LoadIntoTruckServer(TruckController truck, int cargoSlot, float duration)
        {
            if (!IsServerInitialized || IsLoaded || !IsPickupAvailable || truck == null || truck.GetCargoPoint(cargoSlot) == null)
                return false;

            ReleaseAllOccupantsServer();
            // Start the transition before publishing the loaded SyncVars. On a host the
            // SyncVar callback runs immediately; seeing an active transition keeps it
            // from snapping the couch to the cargo point before the animation can play.
            AnimateLoadObserversRpc(truck.NetworkObject, cargoSlot, Mathf.Max(0.05f, duration));
            m_loadedCargoSlot.Value = cargoSlot;
            m_loadedTruck.Value = truck.NetworkObject;
            return true;
        }

        [Server]
        internal void UnloadFromTruckServer(Vector3 position, Quaternion rotation, float duration)
        {
            if (!IsServerInitialized || !IsLoaded) return;
            m_autoLoadingBlockedUntil = Time.time + duration + m_autoLoadingCooldown;
            AnimateUnloadObserversRpc(position, rotation, Mathf.Max(0.05f, duration));
            m_loadedTruck.Value = null;
            m_loadedCargoSlot.Value = -1;
        }

        [ObserversRpc(RunLocally = true)]
        private void AnimateLoadObserversRpc(NetworkObject truckObject, int cargoSlot, float duration)
        {
            if (truckObject == null || !truckObject.TryGetComponent(out TruckController truck)) return;
            Transform point = truck.GetCargoPoint(cargoSlot);
            if (point == null) return;
            BeginCargoTransition(AnimateIntoCargo(point, duration, truck.Settings.AutoPositionLoadedCouches,
                truck.IsHoverTruck ? truck.HoverSettings : null));
        }

        [ObserversRpc(RunLocally = true)]
        private void AnimateUnloadObserversRpc(Vector3 position, Quaternion rotation, float duration)
        {
            BeginCargoTransition(AnimateOutOfCargo(position, rotation, duration));
        }

        private void BeginCargoTransition(IEnumerator transition)
        {
            if (m_cargoTransition != null) StopCoroutine(m_cargoTransition);
            m_cargoTransition = StartCoroutine(transition);
        }

        private IEnumerator AnimateIntoCargo(Transform cargoPoint, float duration, bool autoPosition, HoverTruckSettings hover)
        {
            if (hover != null) CouchGuys.Feedback.InteractionAudioVoice.PlayClip(hover.LoadPull, transform.position, transform);
            SetCargoPhysics(true);
            transform.SetParent(null, true);
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float elapsed = 0f;
            while (elapsed < duration && cargoPoint != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, cargoPoint.position, t) +
                        Vector3.up * (hover != null ? 4f * t * (1f - t) * hover.LoadArcHeight : 0f),
                    autoPosition ? Quaternion.Slerp(startRotation, cargoPoint.rotation, t) : startRotation);
                yield return null;
            }
            if (cargoPoint != null) AttachToCargoPoint(cargoPoint, autoPosition);
            if (hover != null && cargoPoint != null)
                CouchGuys.Feedback.InteractionAudioVoice.PlayClip(hover.LoadLock, cargoPoint.position);
            m_cargoTransition = null;
        }

        private IEnumerator AnimateOutOfCargo(Vector3 position, Quaternion rotation, float duration)
        {
            TruckController sourceTruck = m_loadedTruck.Value != null
                ? m_loadedTruck.Value.GetComponent<TruckController>() : null;
            SetCargoPhysics(true);
            transform.SetParent(null, true);
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, position, t),
                    Quaternion.Slerp(startRotation, rotation, t));
                yield return null;
            }
            // Players/vehicles can move into the destination during the animation.
            // Only the server chooses the final pose and restores simulation.
            if (IsServerInitialized)
            {
                // Destruction already chose a safe pose before launching the wreck.
                if (sourceTruck != null && !sourceTruck.IsDestroyed)
                    sourceTruck.GetCouchUnloadPose(this, 0, out position, out rotation);
                FinishCargoUnloadObserversRpc(position, rotation);
            }
            m_cargoTransition = null;
        }

        [ObserversRpc(RunLocally = true)]
        private void FinishCargoUnloadObserversRpc(Vector3 position, Quaternion rotation)
        {
            // A slow client may still be interpolating when the server finishes.
            if (!IsServerInitialized && m_cargoTransition != null)
            {
                StopCoroutine(m_cargoTransition);
                m_cargoTransition = null;
            }
            transform.SetPositionAndRotation(position, rotation);
            if (IsServerInitialized)
            {
                PrepareUnloadCollisionRecovery();
            }
            SetCargoPhysics(false);
            foreach (Collider hit in m_cargoIgnoredColliders) SetCargoCollisionIgnored(hit, true);
            if (IsServerInitialized) GetComponent<NetworkTransform>()?.Teleport();
        }

        private void PrepareUnloadCollisionRecovery()
        {
            Physics.SyncTransforms();
            // Only initially overlapping obstacles stay ghosted until carried clear.
            Bounds bounds = CargoBounds;
            Collider support = null;
            float nearestSupport = float.PositiveInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(transform.TransformPoint(bounds.center), -transform.up,
                bounds.extents.y * Mathf.Abs(transform.lossyScale.y) + .2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.normal.y < .65f || hit.distance >= nearestSupport) continue;
                support = hit.collider;
                nearestSupport = hit.distance;
            }
            foreach (Collider hit in Physics.OverlapBox(transform.TransformPoint(bounds.center),
                Vector3.Scale(bounds.extents, transform.lossyScale) + Vector3.one * .01f,
                transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit == support || hit.transform.IsChildOf(transform) || m_cargoIgnoredColliders.Contains(hit)) continue;
                m_cargoIgnoredColliders.Add(hit);
            }
        }

        private void SetCargoCollisionIgnored(Collider other, bool ignored)
        {
            if (other == null) return;
            foreach (Collider own in m_colliders)
                if (own != null && own.enabled) Physics.IgnoreCollision(own, other, ignored);
        }

        private void UpdateCargoCollisionRecovery()
        {
            if (m_cargoIgnoredColliders.Count == 0 || IsLoaded || m_cargoTransition != null) return;
            Bounds bounds = CargoBounds;
            Collider[] overlaps = Physics.OverlapBox(transform.TransformPoint(bounds.center),
                Vector3.Scale(bounds.extents, transform.lossyScale) + Vector3.one * .08f,
                transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int index = m_cargoIgnoredColliders.Count - 1; index >= 0; index--)
            {
                Collider hit = m_cargoIgnoredColliders[index];
                if (hit != null && System.Array.IndexOf(overlaps, hit) >= 0) continue;
                SetCargoCollisionIgnored(hit, false);
                m_cargoIgnoredColliders.RemoveAt(index);
            }
        }

        private void OnLoadedTruckChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            if (m_cargoTransition == null) ApplyLoadedStateImmediately();
        }

        private bool m_sledReleasePending;

        private void OnMountedSledChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            m_sledReleasePending = false;
            OnLoadedTruckChanged(previous, next, asServer);
        }

        private void ApplyLoadedStateImmediately()
        {
            if (!m_hoverboardReleasePending && m_mountedHoverboard.Value != null &&
                m_mountedHoverboard.Value.TryGetComponent(out MagneticHoverboardController board) && board.CouchAnchor != null)
            {
                SetCargoPhysics(true);
                if (transform.parent != board.CouchAnchor)
                {
                    transform.SetParent(board.CouchAnchor, true);
                    m_hoverboardStartPosition = transform.localPosition;
                    m_hoverboardStartRotation = transform.localRotation;
                }
                if (m_hoverboardTransition >= 1f) transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                return;
            }
            SledController nextSled = m_sledReleasePending ? null : MountedSled;
            if (m_appliedSled != null && m_appliedSled != nextSled) m_appliedSled.ForgetMountedCouch(this);
            m_appliedSled = nextSled;
            if (!m_sledReleasePending && m_mountedSled.Value != null && m_mountedSled.Value.TryGetComponent(out SledController sled) &&
                sled.CouchAnchor != null)
            {
                SetCargoPhysics(true);
                transform.SetParent(sled.CouchAnchor, false);
                transform.localRotation = Quaternion.identity;
                transform.localPosition = m_sledMountPosition.Value;
                sled.RegisterMountedCouch(this);
                return;
            }
            NetworkObject truckObject = m_loadedTruck.Value;
            if (truckObject != null && truckObject.TryGetComponent(out TruckController truck))
            {
                Transform point = truck.GetCargoPoint(m_loadedCargoSlot.Value);
                if (point != null)
                {
                    SetCargoPhysics(true);
                    AttachToCargoPoint(point, truck.Settings.AutoPositionLoadedCouches);
                    return;
                }
            }
            transform.SetParent(null, true);
            SetCargoPhysics(false);
        }

        [Server]
        internal bool MountOnSledServer(SledController sled, Vector3 localPosition)
        {
            if (!IsServerInitialized || IsSled || IsLoaded || !IsPickupAvailable ||
                sled == null || sled.CouchAnchor == null || !sled.HasCargoSpace) return false;
            ReleaseAllOccupantsServer();
            m_sledMountPosition.Value = localPosition;
            m_mountedSled.Value = sled.NetworkObject;
            ApplyLoadedStateImmediately();
            return true;
        }

        [Server]
        internal bool MountOnHoverboardServer(MagneticHoverboardController board, PlayerCouchCarrier loader = null)
        {
            if (!IsServerInitialized || !IsSpawned || IsSled || IsLoaded || !IsPickupAvailable ||
                board == null || !board.AllowsCouchMounting || board.Couch != null || board.CouchAnchor == null) return false;
            ReleaseAllOccupantsServer();
            m_hoverboardReleasePending = false;
            m_hoverboardTransition = 0f;
            m_mountedHoverboard.Value = board.NetworkObject;
            ApplyLoadedStateImmediately();
            return true;
        }

        private void OnHoverboardChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            m_hoverboardReleasePending = false;
            if (next != null) m_hoverboardTransition = 0f;
            // A delayed mount SyncVar must not interrupt the getaway loading animation.
            if (m_cargoTransition == null) ApplyLoadedStateImmediately();
        }

        [Server]
        internal void ReleaseHoverboardServer(Vector3 position, Quaternion rotation)
        {
            if (!IsServerInitialized || m_mountedHoverboard.Value == null) return;
            m_autoLoadingBlockedUntil = Time.time + m_autoLoadingCooldown;
            MagneticHoverboardController board = m_mountedHoverboard.Value.GetComponent<MagneticHoverboardController>();
            m_mountedHoverboard.Value = null;
            m_hoverboardTransition = 1f;
            ApplyLoadedStateImmediately();
            TeleportServer(position, rotation);
            ReleaseHoverboardObserversRpc(position, rotation);
            if (board != null) board.ForgetCouchServer(this);
        }

        [ObserversRpc(RunLocally = true)]
        private void ReleaseHoverboardObserversRpc(Vector3 position, Quaternion rotation)
        {
            m_hoverboardReleasePending = true;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            SetCargoPhysics(false);
        }

        [Server]
        internal void UnmountFromSledServer()
        {
            if (!IsServerInitialized || m_mountedSled.Value == null) return;
            m_autoLoadingBlockedUntil = Time.time + m_autoLoadingCooldown;
            SledController sled = m_mountedSled.Value.GetComponent<SledController>();
            m_mountedSled.Value = null;
            ApplyLoadedStateImmediately();
            if (sled != null)
            {
                m_rigidbody.linearVelocity = sled.SledRigidbody.GetPointVelocity(transform.position);
            }
            GetComponent<NetworkTransform>()?.Teleport();
        }

        [Server]
        internal void UnloadFromSledServer(Vector3 position, Quaternion rotation)
        {
            if (!IsServerInitialized || MountedSled == null) return;
            UnmountFromSledServer();
            TeleportServer(position, rotation);
            ApplySledUnloadPoseObserversRpc(position, rotation);
        }

        [ObserversRpc(RunLocally = true)]
        private void ApplySledUnloadPoseObserversRpc(Vector3 position, Quaternion rotation)
        {
            // The final world pose must be applied after detaching, even if transform
            // samples arrive before the attachment SyncVar on a remote peer.
            m_sledReleasePending = m_mountedSled.Value != null;
            if (m_appliedSled != null) m_appliedSled.ForgetMountedCouch(this);
            m_appliedSled = null;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            SetCargoPhysics(false);
        }

        private void OnSledMountPositionChanged(Vector3 previous, Vector3 next, bool asServer)
        {
            if (m_mountedSled.Value != null) ApplyLoadedStateImmediately();
        }

        [Server]
        internal void SetSledMountPositionServer(Vector3 position)
        {
            m_sledMountPosition.Value = position;
            ApplyLoadedStateImmediately();
        }

        private void AttachToCargoPoint(Transform point, bool autoPosition)
        {
            Quaternion retainedRotation = transform.rotation;
            transform.SetParent(point, true);
            transform.position = point.position;
            transform.rotation = autoPosition ? point.rotation : retainedRotation;
        }

        private void SetCargoPhysics(bool loaded)
        {
            // Cargo owns the local pose; old world-space network samples must not
            // be interpolated as local coordinates under the cargo point.
            NetworkTransform networkTransform = GetComponent<NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.SetSynchronizePosition(!loaded);
                networkTransform.SetSynchronizeRotation(!loaded);
            }
            if (m_rigidbody != null)
            {
                if (!m_rigidbody.isKinematic)
                {
                    m_rigidbody.linearVelocity = Vector3.zero;
                    m_rigidbody.angularVelocity = Vector3.zero;
                }
                m_rigidbody.isKinematic = loaded || m_depotTransportActive.Value || !IsServerInitialized;
                m_rigidbody.interpolation = loaded || m_depotTransportActive.Value || !IsServerInitialized
                    ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            }
            if (loaded && m_modelRoot != null)
            {
                m_impactShape.Stop();
                m_visualEuler = Vector3.zero;
                m_visualEulerVelocity = Vector3.zero;
                m_visualScale = m_modelBaseScale;
                m_visualScaleVelocity = Vector3.zero;
                m_visualImpulseEuler = Vector3.zero;
                m_modelRoot.localRotation = m_modelBaseRotation;
                m_modelRoot.localScale = m_modelBaseScale;
            }
            m_visualPositionInitialized = false;
            m_visualWorldVelocity = Vector3.zero;
            if (m_colliders == null) return;
            for (int index = 0; index < m_colliders.Length; index++)
                if (m_colliders[index] != null) m_colliders[index].enabled = !loaded || m_mountedSled.Value != null;
        }

        internal void TeleportServer(Vector3 position, Quaternion rotation)
        {
            if (!IsServerInitialized || m_rigidbody == null)
            {
                return;
            }

            m_rigidbody.position = position;
            m_rigidbody.rotation = rotation;
            m_rigidbody.linearVelocity = Vector3.zero;
            m_rigidbody.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
            GetComponent<NetworkTransform>()?.Teleport();
        }

        internal PlayerCouchCarrier GetServerCarrier(int pointIndex)
        {
            return IsServerInitialized && IsValidPointIndex(pointIndex)
                ? m_serverOccupants[pointIndex] as PlayerCouchCarrier
                : null;
        }

        internal bool HasHumanCarrierServer()
        {
            if (!IsServerInitialized) return false;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (m_serverOccupants[index] is PlayerCouchCarrier) return true;
            }
            return false;
        }

        internal int ThiefCarrierCountServer()
        {
            if (!IsServerInitialized) return 0;
            int count = 0;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (m_serverOccupants[index] is CouchGuys.Gameplay.Enemies.ThiefNavigator)
                {
                    count++;
                }
            }
            return count;
        }

        private void SetOccupantObjectId(int pointIndex, int objectId)
        {
            switch (pointIndex)
            {
                case 0:
                    m_frontLeftOccupant.Value = objectId;
                    break;
                case 1:
                    m_frontRightOccupant.Value = objectId;
                    break;
                case 2:
                    m_rearLeftOccupant.Value = objectId;
                    break;
                case 3:
                    m_rearRightOccupant.Value = objectId;
                    break;
            }
        }

        private static bool IsValidPointIndex(int pointIndex)
        {
            return pointIndex >= 0 && pointIndex < MaximumCarryPoints;
        }

        private int CountActiveCarriers()
        {
            int count = 0;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (IsPointOccupied(index))
                {
                    count++;
                }
            }

            return count;
        }

        private int CountServerCarriers()
        {
            int count = 0;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (m_serverOccupants[index] != null)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountPlayerCarriers()
        {
            int count = 0;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                if (m_serverOccupants[index] is PlayerCouchCarrier or WheelieController) count++;
            }
            return count;
        }

        private float CalculateTotalCarrierEfficiency(int carrierCount)
        {
            if (carrierCount <= 0)
            {
                return 0f;
            }

            float carrierProgress = Mathf.InverseLerp(
                1f,
                MaximumCarryPoints,
                Mathf.Clamp(carrierCount, 1, MaximumCarryPoints));
            float curvedProgress = Mathf.Pow(carrierProgress, CarrierCountCurveExponent);
            return Mathf.Lerp(
                SingleCarrierEfficiency,
                MaximumCarrierEfficiency,
                curvedProgress);
        }

        private Vector3 CalculateCombinedMovementIntent(
            out float totalIntentMagnitude,
            out int movingCarrierCount,
            out int sprintingCarrierCount)
        {
            Vector3 combinedIntent = Vector3.zero;
            totalIntentMagnitude = 0f;
            movingCarrierCount = 0;
            sprintingCarrierCount = 0;
            for (int index = 0; index < MaximumCarryPoints; index++)
            {
                ICouchCarrierServer carrier = m_serverOccupants[index];
                if (carrier == null)
                {
                    continue;
                }

                Vector3 intent = carrier.GetServerMovementIntent();
                // Count raw input so each stamina contribution is scaled once,
                // including when the configured multiplier is zero.
                if (intent.sqrMagnitude > 0.01f)
                {
                    movingCarrierCount++;
                    // Reuse the existing server sprint intent and stamina validation.
                    if (carrier is PlayerCouchCarrier player &&
                        player.TryGetComponent(out PlayerStamina stamina) && stamina.IsSprintingServer)
                        sprintingCarrierCount++;
                }
                intent *= GetCarrierStaminaSpeedMultiplier(carrier);
                combinedIntent += intent;
                totalIntentMagnitude += intent.magnitude;
            }

            return combinedIntent;
        }

        private float GetCarrierStaminaSpeedMultiplier(ICouchCarrierServer carrier)
        {
            return carrier is PlayerCouchCarrier player
                ? player.GetCouchStaminaSpeedMultiplier(this)
                : 1f;
        }

        private Vector3 PreserveDownhillMotion(Vector3 force, float resistance)
        {
            if (resistance >= 1f ||
                Time.fixedTime - m_lastGroundContactTime > Time.fixedDeltaTime * 1.5f ||
                Vector3.Angle(m_groundNormal, Vector3.up) <= MinimumSlopeAngle)
                return force;

            Vector3 downhill = Vector3.ProjectOnPlane(
                Vector3.ProjectOnPlane(Physics.gravity, m_groundNormal), Vector3.up).normalized;
            float opposingForce = Mathf.Min(0f, Vector3.Dot(force, downhill));
            return force - downhill * opposingForce * (1f - Mathf.Clamp01(resistance));
        }

        private static float CalculateCooperationEfficiency(
            int movingCarrierCount,
            Vector3 combinedMovementIntent,
            float totalIntentMagnitude)
        {
            return movingCarrierCount <= 1 || totalIntentMagnitude <= 0.001f
                ? 1f
                : Mathf.Clamp01(combinedMovementIntent.magnitude / totalIntentMagnitude);
        }

        private static Vector3 CalculateDesiredCarryVelocity(
            Vector3 combinedMovementIntent,
            int movingCarrierCount,
            float maximumSpeed)
        {
            if (movingCarrierCount <= 0 || maximumSpeed <= 0f)
            {
                return Vector3.zero;
            }

            Vector3 averageIntent = combinedMovementIntent / movingCarrierCount;
            return Vector3.ClampMagnitude(
                Vector3.ProjectOnPlane(averageIntent, Vector3.up),
                1f) * maximumSpeed;
        }

        private static Vector3 CalculateHorizontalCarryForce(
            Vector3 horizontalGripError,
            Vector3 horizontalPointVelocity,
            Vector3 movementIntent,
            float configuredSpeed,
            float carrierEfficiency,
            float cooperationForceScale)
        {
            Vector3 targetPointVelocity = Vector3.ClampMagnitude(
                Vector3.ProjectOnPlane(movementIntent, Vector3.up),
                1f) * Mathf.Max(0f, configuredSpeed);
            Vector3 relativePointVelocity =
                Vector3.ProjectOnPlane(horizontalPointVelocity, Vector3.up) - targetPointVelocity;
            Vector3 force =
                (Vector3.ProjectOnPlane(horizontalGripError, Vector3.up) * CarryForce -
                 relativePointVelocity * CarryDamping) *
                Mathf.Max(0f, carrierEfficiency) * Mathf.Clamp01(cooperationForceScale);
            return Vector3.ClampMagnitude(force, MaximumHorizontalForce);
        }

        private static Vector3 CalculateHorizontalCarryTorque(
            Vector3 centreOfMass,
            Vector3 carryPoint,
            Vector3 horizontalForce)
        {
            Vector3 lever = (carryPoint - centreOfMass) * RotationInfluence;
            return Vector3.Cross(
                lever,
                Vector3.ProjectOnPlane(horizontalForce, Vector3.up));
        }

        // Shared cargo uses the average attached carrier bonus, like sprint cooperation.
        private float GetCarrierBoostMultiplier()
        {
            float total = 0f; int count = 0;
            foreach (var carrier in m_serverOccupants)
            {
                if (carrier == null) continue;
                total += carrier is PlayerCouchCarrier player && player.TryGetComponent(out PlayerSpeedBoost boost) ? boost.SpeedMultiplier : 1f;
                count++;
            }
            return count > 0 ? total / count : 1f;
        }

        private float GetConfiguredMoveSpeed(int carrierCount)
        {
            int clampedCount = Mathf.Clamp(carrierCount, 1, MaximumCarryPoints);
            float speed = (m_settings != null
                ? m_settings.GetMoveSpeed(clampedCount)
                : s_defaultMoveSpeeds[clampedCount - 1]) * MovementSpeedMultiplier;
            // Update both the grip force target and the shared velocity cap. Raising
            // only the player's speed leaves them pulling against the ground-speed cap.
            if (!IsSled)
                foreach (var carrier in m_serverOccupants)
                    if (carrier is PlayerCouchCarrier player && carrier.IsCarrierAvailable &&
                        player.TryGetComponent(out PlayerWeaponController pack) && pack.JetpackActive && pack.CanFlyWithJetpack)
                        speed = Mathf.Max(speed, pack.JetpackHorizontalSpeed);
            return speed;
        }

        internal float GetConfiguredCarrierMoveSpeedServer()
        {
            int carrierCount = IsServerInitialized
                ? CountServerCarriers()
                : ActiveCarrierCount;
            return carrierCount > 0 ? GetConfiguredMoveSpeed(carrierCount) * GetCarrierBoostMultiplier() : 0f;
        }

        private static float SelectAccelerationLimit(Vector3 currentVelocity, Vector3 desiredVelocity)
        {
            if (desiredVelocity.sqrMagnitude < 0.01f)
            {
                return MaximumBrakingAcceleration;
            }

            bool reversing = currentVelocity.sqrMagnitude > 0.25f &&
                Vector3.Dot(currentVelocity.normalized, desiredVelocity.normalized) < -0.2f;
            return reversing ? MaximumReverseAcceleration : MaximumMovementAcceleration;
        }

        private void UpdateCarriedPhysicsState(bool carried)
        {
            if (carried == m_wasCarried)
            {
                return;
            }

            m_wasCarried = carried;
            m_rigidbody.linearDamping = carried ? 0.65f : 0.28f;
            m_rigidbody.angularDamping = carried ? 2.2f : 0.8f;
            // Visual pickup/drop reactions are driven from synchronized occupancy in
            // LateUpdate so every peer sees the same state transition.
            if (!carried)
            {
                m_smoothedCarryVelocity = Vector3.ProjectOnPlane(m_rigidbody.linearVelocity, Vector3.up);
            }
        }

        private void ApplyCarriedUprightTorque()
        {
            Vector3 currentUp = m_rigidbody.rotation * Vector3.up;
            float tilt = Vector3.Angle(currentUp, Vector3.up);
            if (tilt <= MaximumCarriedLeanAngle)
            {
                return;
            }

            Vector3 correctionAxis = Vector3.Cross(currentUp, Vector3.up);
            Vector3 localAngularVelocity = Vector3.ProjectOnPlane(m_rigidbody.angularVelocity, Vector3.up);
            float excessTilt = Mathf.InverseLerp(MaximumCarriedLeanAngle, 50f, tilt);
            m_rigidbody.AddTorque(
                correctionAxis * (CarriedUprightStrength * excessTilt) -
                localAngularVelocity * CarriedUprightDamping,
                ForceMode.Acceleration);
        }

        // The wide, upright sled can straddle terrain seams that a single central
        // step ray misses. Correct terrain penetration on the server, even after
        // carriers release it; never let a local client independently move the body.
        private void RecoverSledGround(Vector3 movementIntent)
        {
            if (!IsSled || Time.fixedTime < m_nextSledGroundRecovery) return;
            m_nextSledGroundRecovery = Time.fixedTime + m_sledSettings.GroundRecoveryInterval;
            if (!TryGetSledGroundCorrection(movementIntent, out Vector3 correction)) return;
            Vector3 position = m_rigidbody.position + correction;
            m_rigidbody.position = position;
            transform.position = position;
            Vector3 velocity = m_rigidbody.linearVelocity;
            velocity.y = Mathf.Max(0f, velocity.y);
            m_rigidbody.linearVelocity = velocity;
            m_rigidbody.WakeUp();
        }

        private bool TryGetSledGroundCorrection(Vector3 movementIntent, out Vector3 correction)
        {
            correction = Vector3.zero;
            if (!IsSled || !TryGetColliderBounds(out Bounds hull)) return false;
            float reach = m_sledSettings.GroundRecoveryHeight;
            float lift = 0f;
            // Probe the centre, edges and corners in sled space rather than its
            // rotated world AABB. Leading probes also anticipate low curbs.
            Vector3 advance = Vector3.ProjectOnPlane(movementIntent, Vector3.up);
            advance = advance.sqrMagnitude > .04f ? advance.normalized * StepProbeDistance : Vector3.zero;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    Vector3 local = m_cargoBounds.center + new Vector3(
                        x * m_cargoBounds.extents.x * .95f, 0f, z * m_cargoBounds.extents.z * .95f);
                    Vector3 sample = transform.TransformPoint(local);
                    bool leading = Vector3.Dot(sample - hull.center, advance) > 0f;
                    for (int probe = 0; probe < (leading ? 2 : 1); probe++)
                    {
                        Vector3 point = sample + (probe == 1 ? advance : Vector3.zero);
                        Vector3 origin = new(point.x, hull.min.y + reach + .05f, point.z);
                        int count = Physics.RaycastNonAlloc(origin, Vector3.down, m_sledRecoveryHits,
                            reach + .1f, ~0, QueryTriggerInteraction.Ignore);
                        if (count == m_sledRecoveryHits.Length) return false;
                        for (int i = 0; i < count; i++)
                        {
                            var hit = m_sledRecoveryHits[i];
                            if (!TruckController.IsGroundSurface(hit.collider) ||
                                hit.collider.transform.IsChildOf(transform) || hit.normal.y < .65f) continue;
                            float rise = hit.point.y + .025f - hull.min.y;
                            // Ahead probes may step up a curb, but cannot climb a tall ledge.
                            if (probe == 1 && rise > MaximumStepHeight) continue;
                            if (rise > .04f && rise <= reach) lift = Mathf.Max(lift, rise);
                        }
                    }
                }
            if (lift <= 0f) return false;

            // Include mounted cargo when checking headroom. Do not recover through
            // ceilings, buildings, other vehicles, or players standing above the sled.
            Bounds assembly = hull;
            if (TryGetComponent(out SledController sled)) sled.EncapsulateCargoBounds(ref assembly);
            int sweeps = Physics.BoxCastNonAlloc(assembly.center, assembly.extents * .98f,
                Vector3.up, m_sledRecoveryHits, Quaternion.identity, lift, ~0, QueryTriggerInteraction.Ignore);
            if (sweeps == m_sledRecoveryHits.Length) return false;
            for (int i = 0; i < sweeps; i++)
                if (!IgnoreSledRecoveryObstacle(m_sledRecoveryHits[i].collider)) return false;
            int overlaps = Physics.OverlapBoxNonAlloc(assembly.center + Vector3.up * lift,
                assembly.extents * .98f, m_sledRecoveryOverlaps, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            if (overlaps == m_sledRecoveryOverlaps.Length) return false;
            for (int i = 0; i < overlaps; i++)
                if (!IgnoreSledRecoveryObstacle(m_sledRecoveryOverlaps[i])) return false;
            correction = Vector3.up * lift;
            return true;
        }

        private bool IgnoreSledRecoveryObstacle(Collider hit) => hit == null ||
            hit.transform.IsChildOf(transform) || TruckController.IsGroundSurface(hit) || IsCarrierColliderServer(hit);

        private void ApplyStepAssistance(Vector3 movementIntent)
        {
            Vector3 direction = Vector3.ProjectOnPlane(movementIntent, Vector3.up);
            if (direction.sqrMagnitude < 0.04f || m_rigidbody.linearVelocity.y > MaximumStepUpSpeed)
            {
                return;
            }

            direction.Normalize();
            if (!TryGetColliderBounds(out Bounds bounds))
            {
                return;
            }

            float lowerProbeHeight = bounds.min.y + 0.06f;
            float horizontalExtent = Mathf.Abs(direction.x) * bounds.extents.x +
                                     Mathf.Abs(direction.z) * bounds.extents.z;
            Vector3 lowerOrigin = new(bounds.center.x, lowerProbeHeight, bounds.center.z);
            lowerOrigin += direction * (horizontalExtent + 0.02f);
            if (!TryGetExternalRayHit(lowerOrigin, direction, StepProbeDistance, out RaycastHit lowerHit) ||
                lowerHit.normal.y > 0.35f)
            {
                return;
            }

            Vector3 upperOrigin = lowerOrigin + Vector3.up * (MaximumStepHeight + StepClearance);
            if (TryGetExternalRayHit(upperOrigin, direction, StepProbeDistance, out _))
            {
                return;
            }

            Vector3 ledgeProbe = lowerHit.point + direction * 0.08f +
                                 Vector3.up * (MaximumStepHeight + StepClearance);
            if (!TryGetExternalRayHit(ledgeProbe, Vector3.down,
                    MaximumStepHeight + StepClearance, out RaycastHit topHit))
            {
                return;
            }

            float stepHeight = topHit.point.y - bounds.min.y;
            if (stepHeight < -0.02f || stepHeight > MaximumStepHeight)
            {
                return;
            }

            float liftScale = Mathf.InverseLerp(MaximumStepHeight, 0f, stepHeight) * 0.35f + 0.65f;
            m_rigidbody.AddForce(Vector3.up * (StepLiftAcceleration * liftScale), ForceMode.Acceleration);
        }

        private bool TryGetExternalRayHit(
            Vector3 origin,
            Vector3 direction,
            float distance,
            out RaycastHit nearestHit)
        {
            int count = Physics.RaycastNonAlloc(
                origin, direction, m_stepHits, distance, ~0, QueryTriggerInteraction.Ignore);
            float nearestDistance = float.PositiveInfinity;
            nearestHit = default;
            bool found = false;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = m_stepHits[index];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) ||
                    hit.distance >= nearestDistance)
                {
                    continue;
                }

                nearestDistance = hit.distance;
                nearestHit = hit;
                found = true;
            }
            return found;
        }

        private bool TryGetColliderBounds(out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            if (m_colliders == null)
            {
                return false;
            }

            for (int index = 0; index < m_colliders.Length; index++)
            {
                Collider collider = m_colliders[index];
                if (collider == null || !collider.enabled || collider.isTrigger)
                {
                    continue;
                }

                if (!found)
                {
                    bounds = collider.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(collider.bounds);
                }
            }
            return found;
        }

        private void ApplySlopeForces()
        {
            // OnCollisionStay is populated by the preceding physics step. This keeps
            // the authoritative simulation contact-driven without ground raycasts.
            if (Time.fixedTime - m_lastGroundContactTime > Time.fixedDeltaTime * 1.5f)
            {
                return;
            }

            float slopeAngle = Vector3.Angle(m_groundNormal, Vector3.up);
            float slopeProgress = Mathf.InverseLerp(
                MinimumSlopeAngle,
                MaximumSlopeAngle,
                slopeAngle);
            if (slopeProgress <= 0f)
            {
                return;
            }

            Vector3 gravityAlongSlope = Vector3.ProjectOnPlane(Physics.gravity, m_groundNormal);
            if (gravityAlongSlope.sqrMagnitude < 0.0001f)
            {
                return;
            }

            // Release the handles to coast. Riders and mounted cargo follow the same body.
            if (IsSled && !m_wasCarried)
                m_rigidbody.AddForce(m_sledSettings.DownhillAssist(slopeAngle, gravityAlongSlope,
                    m_rigidbody.linearVelocity), ForceMode.Acceleration);

            // Add the normal couch weight contribution on top of Unity gravity.
            m_rigidbody.AddForce(
                gravityAlongSlope * (m_rigidbody.mass * SlopeGravityInfluence * slopeProgress),
                ForceMode.Force);

            Vector3 slopeVelocity = Vector3.ProjectOnPlane(m_rigidbody.linearVelocity, m_groundNormal);
            if (slopeVelocity.sqrMagnitude > 0.0001f && SlopeRollingResistance > 0f)
            {
                float normalForce = m_rigidbody.mass * Mathf.Abs(Physics.gravity.y) *
                                    Mathf.Clamp01(m_groundNormal.y);
                m_rigidbody.AddForce(
                    -slopeVelocity.normalized * normalForce * SlopeRollingResistance,
                    ForceMode.Force);
            }
        }

        internal static float CalculateJetpackGripLift(float support, float heightError, float velocity, float limit) =>
            Mathf.Clamp(support + heightError * LiftForce - velocity * LiftDamping, -limit, limit);

        private static float CalculateGripLift(bool sled, float support, float heightError, float verticalVelocity)
        {
            // An airborne sled above the carrier's hands must fall under gravity,
            // rather than receive support and upward damping from every grip.
            if (sled && heightError <= 0f) return 0f;
            return Mathf.Clamp(support + Mathf.Max(0f, heightError) * LiftForce -
                verticalVelocity * LiftDamping, 0f, MaximumLiftForce);
        }

        private void IgnoreBlockingCharacter(Collision collision)
        {
            if (!IsServerInitialized || collision.collider == null) return;

            // The getaway route passes through thieves. A stationary escort can pin
            // the load against its capsule even when both carriers steer forward.
            if (collision.collider.TryGetComponent<CouchGuys.Gameplay.Enemies.ThiefNavigator>(out _) &&
                ThiefCarrierCountServer() > 0)
            {
                IgnoreCharacterCollider(collision.collider);
                return;
            }

            if (!IsSled ||
                (collision.collider.GetComponentInParent<CouchGuys.Gameplay.Enemies.ThiefHealth>() == null &&
                 collision.collider.GetComponentInParent<PlayerHealth>() == null)) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                // Normal points upward on the sled when a character is underneath.
                // Side impacts and characters standing on top retain normal physics.
                if (collision.GetContact(i).normal.y <= .35f) continue;
                IgnoreCharacterCollider(collision.collider);
                return;
            }
        }

        private void IgnoreCharacterCollider(Collider other)
        {
            if (other == null) return;
            if (!m_ignoredCharacterContacts.Contains(other)) m_ignoredCharacterContacts.Add(other);
            SetCarrierCollisionIgnored(other, true);
        }

        private void ClearCharacterContacts()
        {
            foreach (var other in m_ignoredCharacterContacts)
                if (other != null) SetCarrierCollisionIgnored(other, false);
            m_ignoredCharacterContacts.Clear();
        }

        private void RestoreCharacterContacts()
        {
            if (m_ignoredCharacterContacts.Count == 0 || !TryGetColliderBounds(out Bounds hull)) return;
            if (TryGetComponent(out SledController sled)) sled.EncapsulateCargoBounds(ref hull);
            hull.Expand(.1f);
            for (int i = m_ignoredCharacterContacts.Count - 1; i >= 0; i--)
            {
                var other = m_ignoredCharacterContacts[i];
                if (other != null && other.enabled && hull.Intersects(other.bounds)) continue;
                // A real handle occupant still needs its usual collision exclusion.
                if (other != null && !IsCarrierColliderServer(other)) SetCarrierCollisionIgnored(other, false);
                m_ignoredCharacterContacts.RemoveAt(i);
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            IgnoreBlockingCharacter(collision);
            if (MountedSled != null) MountedSled.TryMountCollisionServer(collision);
            Vector3 bestGroundNormal = m_groundNormal;
            bool foundGround = false;
            for (int index = 0; index < collision.contactCount; index++)
            {
                Vector3 normal = collision.GetContact(index).normal;
                if (normal.y > 0.05f && (!foundGround || normal.y > bestGroundNormal.y))
                {
                    bestGroundNormal = normal;
                    foundGround = true;
                }
            }

            if (foundGround)
            {
                m_groundNormal = bestGroundNormal;
                m_lastGroundContactTime = Time.fixedTime;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            IgnoreBlockingCharacter(collision);
            if (!IsServerInitialized || m_rigidbody == null || m_rigidbody.isKinematic ||
                collision.contactCount == 0)
            {
                return;
            }

            float impactSpeed = Mathf.Min(collision.relativeVelocity.magnitude, MaximumImpactReactionSpeed);
            if (impactSpeed < 2.25f)
            {
                return;
            }

            ContactPoint contact = collision.GetContact(0);
            // Let the collision solver dissipate impact energy. Adding spin here
            // can keep feeding energy into successive landings.
            PlayImpactReactionObserversRpc(impactSpeed, contact.normal);
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayImpactReactionObserversRpc(float speed, Vector3 normal)
        {
            float amount = Mathf.InverseLerp(2.25f, MaximumImpactReactionSpeed, speed);
            if (!IsLoaded && !IsSled && Time.time >= m_nextSquash)
            {
                m_impactShape.Play(m_modelRoot, normal, -m_impactSquash * Mathf.Lerp(.32f, 1f, amount), .32f);
                m_nextSquash = Time.time + .18f;
            }
            CouchGuys.Feedback.PlayerGameFeel.CouchImpact(transform.position, amount);
            GetComponent<CouchGuys.Feedback.InteractionAudioPresenter>()?.CouchImpact(amount);
            Vector3 localNormal = transform.InverseTransformDirection(normal);
            m_visualImpulseEuler += new Vector3(
                -localNormal.z * Mathf.Lerp(2f, 10f, amount),
                0f,
                localNormal.x * Mathf.Lerp(2f, 12f, amount));
        }

        private void ConfigureColliderMaterials()
        {
            m_runtimePhysicsMaterial = new PhysicsMaterial($"{name} Cartoon Couch Physics")
            {
                dynamicFriction = 0.18f,
                staticFriction = 0.22f,
                bounciness = IsSled ? 0f : 0.16f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };

            if (m_colliders == null)
            {
                return;
            }

            for (int index = 0; index < m_colliders.Length; index++)
            {
                if (m_colliders[index] != null && !m_colliders[index].isTrigger)
                {
                    m_colliders[index].sharedMaterial = m_runtimePhysicsMaterial;
                }
            }
        }

        private void ApplyWeightAndStability()
        {
            if (m_rigidbody == null)
            {
                return;
            }

            m_rigidbody.mass = CouchWeight;
            m_rigidbody.maxAngularVelocity = MaximumAngularVelocity;
            // Sleds may turn but must never tip, including when unoccupied.
            // Ordinary couches retain their physical lean and tumble.
            RigidbodyConstraints tiltConstraints = RigidbodyConstraints.FreezeRotationX |
                                                   RigidbodyConstraints.FreezeRotationZ;
            if (IsSled)
                m_rigidbody.constraints |= tiltConstraints;
            else
                m_rigidbody.constraints &= ~tiltConstraints;
        }

        private void ApplyRuntimePhysicsConfiguration()
        {
            if (m_rigidbody == null)
            {
                return;
            }

            // These native Rigidbody properties are unsafe to mutate from OnValidate
            // while Unity is integrating a prefab during asset import. Configure them
            // only after the live component has reached Awake.
            m_rigidbody.linearDamping = 0.28f;
            m_rigidbody.angularDamping = 0.8f;
            m_rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            m_rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void LimitHorizontalVelocity(float maximumSpeed)
        {
            if (maximumSpeed <= 0f)
            {
                return;
            }

            Vector3 velocity = m_rigidbody.linearVelocity;
            Vector3 horizontalVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (horizontalVelocity.sqrMagnitude <= maximumSpeed * maximumSpeed)
            {
                return;
            }

            Vector3 verticalVelocity = velocity - horizontalVelocity;
            m_rigidbody.linearVelocity = Vector3.ClampMagnitude(horizontalVelocity, maximumSpeed) +
                                         verticalVelocity;
        }

        private void LimitExtremeFreeMotion(bool isFree)
        {
            if (!isFree)
            {
                return;
            }

            m_rigidbody.linearVelocity = Vector3.ClampMagnitude(
                m_rigidbody.linearVelocity, Time.time < m_grappleFlickSpeedLimitUntil
                    ? m_grappleFlickSpeedLimit : FreeMaximumSpeed);
            m_rigidbody.angularVelocity = Vector3.ClampMagnitude(
                m_rigidbody.angularVelocity, MaximumAngularVelocity);
        }

        private void ClearDebugForces(int pointIndex)
        {
            m_debugHorizontalForces[pointIndex] = Vector3.zero;
            m_debugLiftForces[pointIndex] = Vector3.zero;
            m_debugMovementIntents[pointIndex] = Vector3.zero;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (m_carryPoints == null)
            {
                return;
            }

            foreach (CouchCarryPoint point in m_carryPoints)
            {
                if (point == null)
                {
                    continue;
                }

                Gizmos.color = point.IsAvailable ? Color.green : Color.red;
                Gizmos.DrawSphere(point.transform.position, 0.08f);
                Gizmos.DrawLine(transform.position + Vector3.up * 0.4f, point.transform.position);

                if (!ShowForceGizmos || point.PointIndex < 0 || point.PointIndex >= MaximumCarryPoints)
                {
                    continue;
                }

                int index = point.PointIndex;
                Gizmos.color = new Color(1f, 0.25f, 0.15f);
                Gizmos.DrawRay(point.transform.position, m_debugHorizontalForces[index] * DebugForceScale);
                Gizmos.color = Color.cyan;
                Gizmos.DrawRay(point.transform.position, m_debugLiftForces[index] * DebugForceScale);
                Gizmos.color = Color.yellow;
                Gizmos.DrawRay(point.transform.position, m_debugMovementIntents[index] * 0.75f);
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            ApplyWeightAndStability();
        }
#endif
    }
}
