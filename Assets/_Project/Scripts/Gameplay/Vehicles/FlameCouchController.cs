using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Networking;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public enum FlameCouchRidePhase : byte { Boarding, OpeningGarage, LeavingDepot, MainRoadPause, Climbing, Arrived, LoadingWater, Launch, Display, Delivering }

    /// <summary>Server-owned scripted escape. Passengers never supply steering or throttle.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
    public sealed partial class FlameCouchController : NetworkBehaviour
    {
        public static readonly List<FlameCouchController> ActiveCouches = new();
        [SerializeField] private FlameCouchSettings m_settings;
        [SerializeField] private Rigidbody m_body;
        [Tooltip("Smooth the authoritative physics pose between fixed steps. Remote clients use NetworkTransform smoothing instead.")]
        [SerializeField] private bool m_interpolateOnServer = true;
        [SerializeField] private bool m_travelToWater = true;
        [SerializeField] private Transform[] m_seats = new Transform[4];
        [SerializeField] private Transform[] m_entries = new Transform[4];
        [SerializeField] private Transform m_cameraTarget;
        [SerializeField] private ParticleSystem[] m_exhaustSmoke = new ParticleSystem[4];
        [SerializeField] private VehicleAudioEmitter[] m_engineAudio = new VehicleAudioEmitter[2];
        [SerializeField] private LayerMask m_vehicleCollisionLayers = ~0;
        private readonly SyncVar<Vector3> m_rideEnd = new();
        private readonly SyncVar<float> m_smokeSpeed = new(new SyncTypeSettings(.1f));
        private readonly SyncVar<FlameCouchRidePhase> m_phase = new();
        private readonly SyncVar<NetworkObject> m_seat0 = new(), m_seat1 = new(), m_seat2 = new(), m_seat3 = new();
        private readonly Dictionary<NetworkObject, float> m_interactionTimes = new();
        private readonly HashSet<int> m_requiredOwners = new();
        private readonly HashSet<int> m_seatedOwners = new();
        private NeighbourhoodGenerator m_generator;
        private DepotController m_depot;
        private FlameCouchRoute m_route;
        private float m_distance, m_speed, m_pauseRemaining, m_nextRouteAttempt;
        private bool m_startInShowcase;
        private Vector3 m_showcaseExit, m_deliveryPosition, m_deliveryScale;
        private Quaternion m_deliveryRotation;
        private bool m_clearedShowcase, m_hasDeliveryPose;
        private DeliveryManager m_showcaseDeliveryManager;
        private Vector3 m_deliveryClearanceSize;
        public FlameCouchSettings Settings => m_settings;
        public FlameCouchRidePhase Phase => m_phase.Value;
        public bool CanBoard => Phase == FlameCouchRidePhase.Boarding || Phase == FlameCouchRidePhase.Arrived;
        public bool CanLeave => CanBoard;
        public Transform CameraTarget => m_cameraTarget != null ? m_cameraTarget : transform;
        public float Speed => m_speed;
        public float CameraSpeed => Phase == FlameCouchRidePhase.Climbing ? m_smokeSpeed.Value : 0f;
        public float DistanceToRideEnd => Vector3.Distance(transform.position, m_rideEnd.Value);
        public int OccupiedSeatCount { get { int count = 0; for (int i = 0; i < 4; i++) if (GetOccupant(i) != null) count++; return count; } }
        public Transform GetSeat(int index) => index >= 0 && m_seats != null && index < m_seats.Length ? m_seats[index] : null;
        public Transform GetEntry(int index) => index >= 0 && m_entries != null && index < m_entries.Length ? m_entries[index] : null;
        public NetworkObject GetOccupant(int index) => index >= 0 && index < 4 ? Occupant(index).Value : null;
        private SyncVar<NetworkObject> Occupant(int index) => index == 0 ? m_seat0 : index == 1 ? m_seat1 : index == 2 ? m_seat2 : m_seat3;

        internal void SetDepartureWorld(NeighbourhoodGenerator generator, DepotController depot)
        {
            m_generator = generator; m_depot = depot;
        }

        internal void PrepareShowcase(NeighbourhoodGenerator generator, DepotController depot)
        {
            SetDepartureWorld(generator, depot);
            m_startInShowcase = true;
            m_deliveryScale = transform.localScale;
            transform.localScale = depot.FlameCouchDisplay.lossyScale;
        }

        internal void DeliverFromShowcase(DeliveryManager manager, Vector3 clearanceSize)
        {
            m_showcaseDeliveryManager = manager;
            m_deliveryClearanceSize = clearanceSize;
            m_showcaseExit = transform.position + transform.forward * m_depot.FlameCouchExitDistance;
            m_clearedShowcase = m_hasDeliveryPose = false;
            m_phase.Value = FlameCouchRidePhase.Delivering;
        }

        private void UpdateShowcaseDelivery()
        {
            if (Phase != FlameCouchRidePhase.Delivering || m_depot == null ||
                m_showcaseDeliveryManager == null || !m_depot.IsFlameCouchGlassOpen) return;

            // A completed purchase reserves the couch; a blocked garage only delays delivery.
            // Keep checking both saved spaces, including after the couch has begun moving.
            if (!m_hasDeliveryPose || !m_showcaseDeliveryManager.IsVehicleSpawnPoseClear(
                    m_deliveryPosition, m_deliveryRotation, m_deliveryClearanceSize, transform))
            {
                m_hasDeliveryPose = m_showcaseDeliveryManager.TryFindShowcaseDeliveryPose(transform,
                    m_deliveryClearanceSize, out m_deliveryPosition, out m_deliveryRotation);
                if (!m_hasDeliveryPose) return;
            }

            float step = m_depot.FlameCouchDeliverySpeed * Time.fixedDeltaTime;
            if (!m_clearedShowcase)
            {
                Vector3 next = Vector3.MoveTowards(m_body.position, m_showcaseExit, step);
                if (!IsShowcaseStepClear(next, m_body.rotation, transform.localScale)) return;
                m_body.MovePosition(next);
                m_clearedShowcase = Vector3.Distance(m_body.position, m_showcaseExit) < .01f;
                return;
            }

            Vector3 position = Vector3.MoveTowards(m_body.position, m_deliveryPosition, step);
            Quaternion rotation = Quaternion.RotateTowards(m_body.rotation, m_deliveryRotation,
                m_settings.TurnDegreesPerSecond * Time.fixedDeltaTime);
            Vector3 scale = Vector3.MoveTowards(transform.localScale, m_deliveryScale, step * .2f);
            if (!IsShowcaseStepClear(position, rotation, scale)) return;

            m_body.MovePosition(position);
            m_body.MoveRotation(rotation);
            transform.localScale = scale;
            if (Vector3.Distance(m_body.position, m_deliveryPosition) < .01f &&
                Quaternion.Angle(m_body.rotation, m_deliveryRotation) < .1f &&
                Vector3.Distance(transform.localScale, m_deliveryScale) < .001f)
                m_phase.Value = FlameCouchRidePhase.Boarding;
        }

        private bool IsShowcaseStepClear(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            foreach (BoxCollider box in m_impactBoxes)
            {
                if (!box.enabled || box.isTrigger) continue;
                Vector3 half = Vector3.Scale(box.size * .5f, scale);
                Vector3 centre = position + rotation * Vector3.Scale(box.center, scale);
                int count = Physics.OverlapBoxNonAlloc(centre, half, m_vehicleOverlaps, rotation,
                    m_vehicleCollisionLayers, QueryTriggerInteraction.Ignore);
                if (count >= m_vehicleOverlaps.Length) return false;
                for (int i = 0; i < count; i++)
                {
                    Collider hit = m_vehicleOverlaps[i];
                    if (hit == null || hit.transform.IsChildOf(transform)) continue;
                    // The scripted exit passes over the display platform and authored depot floor.
                    if (hit.transform.IsChildOf(m_depot.transform) && hit.attachedRigidbody == null &&
                        hit.GetComponentInParent<PlayerCouchCarrier>() == null) continue;
                    return false;
                }
            }
            return true;
        }

        private void ApplyShowcaseCollision()
        {
            bool enabled = Phase != FlameCouchRidePhase.Display && Phase != FlameCouchRidePhase.Delivering;
            if (m_body.detectCollisions != enabled) m_body.detectCollisions = enabled;
        }

        private void Awake()
        {
            m_body ??= GetComponent<Rigidbody>(); m_body.isKinematic = true; m_body.useGravity = false;
            m_body.interpolation = RigidbodyInterpolation.None;
            m_impactBoxes = GetComponents<BoxCollider>();
            m_ambushPath = new UnityEngine.AI.NavMeshPath();
        }
        private void OnEnable() { if (!ActiveCouches.Contains(this)) ActiveCouches.Add(this); }
        private void OnDisable() => ActiveCouches.Remove(this);
        public override void OnStartServer()
        {
            base.OnStartServer(); m_body.isKinematic = true; m_body.useGravity = false; m_phase.Value = m_startInShowcase ? FlameCouchRidePhase.Display : FlameCouchRidePhase.Boarding;
            ApplyShowcaseCollision();
            m_body.interpolation = m_interpolateOnServer ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            m_distance = m_speed = m_nextRouteAttempt = 0f; m_route = null;
            m_smokeSpeed.Value = 0f;
            ResetAmbushServer();
            for (int i = 0; i < 4; i++) Occupant(i).Value = null;
        }
        public override void OnStopServer()
        {
            ClearAmbushServer();
            m_body.interpolation = RigidbodyInterpolation.None;
            for (int i = 0; i < 4; i++)
                if (GetOccupant(i) != null && GetOccupant(i).TryGetComponent(out PlayerTruckInteractor rider)) rider.ReleaseFlameCouchServer(this, true);
            m_interactionTimes.Clear(); base.OnStopServer();
        }

        public override void OnStopClient()
        {
            foreach (var audio in m_engineAudio) if (audio != null) audio.StopLocal();
            base.OnStopClient();
        }

        public int FindEntry(Vector3 position)
        {
            if (!CanBoard || m_settings == null) return -1;
            int result = -1; float closest = m_settings.InteractionRange * m_settings.InteractionRange;
            for (int i = 0; i < 4; i++)
            {
                var entry = GetEntry(i);
                if (entry == null || GetSeat(i) == null || GetOccupant(i) != null) continue;
                float d = (entry.position - position).sqrMagnitude;
                if (d <= closest) { closest = d; result = i; }
            }
            return result;
        }

        [Server]
        public bool TrySitServer(PlayerTruckInteractor player, int seat)
        {
            if (player == null || m_settings == null || !CanBoard || seat < 0 || seat >= 4 ||
                GetSeat(seat) == null || GetEntry(seat) == null || GetOccupant(seat) != null ||
                !player.CanSitOnFlameCouch || (player.transform.position - GetEntry(seat).position).sqrMagnitude > m_settings.InteractionRange * m_settings.InteractionRange) return false;
            if (m_interactionTimes.TryGetValue(player.NetworkObject, out float next) && Time.time < next) return false;
            for (int i = 0; i < 4; i++) if (GetOccupant(i) == player.NetworkObject) return false;
            m_interactionTimes[player.NetworkObject] = Time.time + m_settings.InteractionCooldown;
            Occupant(seat).Value = player.NetworkObject;
            player.SitOnFlameCouchServer(this, seat);
            return true;
        }

        [Server]
        public void RemovePassengerServer(PlayerTruckInteractor player)
        {
            if (player == null) return;
            for (int i = 0; i < 4; i++) if (GetOccupant(i) == player.NetworkObject) Occupant(i).Value = null;
        }

        public bool HasEverySessionPlayer()
        {
            m_requiredOwners.Clear(); m_seatedOwners.Clear();
            if (!IsServerInitialized || ServerManager == null) return false;
            // Include connected members still loading/spawning, rather than departing
            // during the gap before their player NetworkObject becomes available.
            foreach (var pair in ServerManager.Clients)
            {
                if (pair.Value != null && pair.Value.IsValid && pair.Value.IsActive) m_requiredOwners.Add(pair.Key);
            }
            for (int i = 0; i < 4; i++)
            {
                var occupant = GetOccupant(i);
                if (occupant != null && occupant.IsSpawned && occupant.Owner != null && occupant.Owner.IsValid && occupant.Owner.IsActive)
                    m_seatedOwners.Add(occupant.Owner.ClientId);
            }
            return m_requiredOwners.Count > 0 && m_requiredOwners.Count <= 4 && m_requiredOwners.SetEquals(m_seatedOwners);
        }

        private void FixedUpdate()
        {
            if (!IsServerInitialized || m_settings == null) return;
            ApplyShowcaseCollision();
            if (Phase == FlameCouchRidePhase.Display || Phase == FlameCouchRidePhase.Delivering)
            {
                if (!GameplaySessionController.IsServerGameOver) UpdateShowcaseDelivery();
                return;
            }
            UpdateAmbushServer();
            if (GameplaySessionController.IsServerGameOver) return;
            for (int i = 0; i < 4; i++)
            {
                var occupant = GetOccupant(i);
                if (occupant != null && (!occupant.IsSpawned || occupant.Owner == null || !occupant.Owner.IsActive))
                {
                    if (occupant.TryGetComponent(out PlayerTruckInteractor rider)) rider.ReleaseFlameCouchServer(this, true);
                    Occupant(i).Value = null;
                }
            }
            if (IsTransferring) { UpdateWaterTransferServer(); return; }
            if (Phase != FlameCouchRidePhase.Boarding && Phase != FlameCouchRidePhase.Arrived && OccupiedSeatCount == 0)
            { m_speed = 0f; m_smokeSpeed.Value = 0f; m_route = null; m_phase.Value = FlameCouchRidePhase.Boarding; return; }
            if (Phase == FlameCouchRidePhase.Boarding)
            {
                if (!HasEverySessionPlayer()) return;
                if (Time.time < m_nextRouteAttempt) return;
                m_nextRouteAttempt = Time.time + .5f;
                if (m_generator == null)
                    foreach (var candidate in FindObjectsByType<NeighbourhoodGenerator>(FindObjectsSortMode.None))
                        if (candidate.IsGenerationReady && candidate.HasSummitExit && candidate.GeneratedStartingArea != null)
                        { m_generator = candidate; break; }
                if (m_generator != null && m_generator.GeneratedStartingArea != null) m_depot = m_generator.GeneratedStartingArea.Depot;
                if (!FlameCouchRoute.TryBuild(m_generator, m_depot, transform.position, m_settings, out m_route)) return;
                m_route.Sample(m_route.Length, out var rideEnd, out _);
                m_rideEnd.Value = rideEnd;
                m_distance = m_speed = 0f; m_phase.Value = FlameCouchRidePhase.OpeningGarage;
            }
            if (Phase == FlameCouchRidePhase.OpeningGarage || Phase == FlameCouchRidePhase.LeavingDepot)
                m_depot?.HoldGarageDoorOpen();
            if (Phase == FlameCouchRidePhase.OpeningGarage)
            {
                if (!HasEverySessionPlayer()) { m_phase.Value = FlameCouchRidePhase.Boarding; m_route = null; return; }
                Quaternion departureRotation = m_route.Rotation(0f);
                m_body.MoveRotation(Quaternion.RotateTowards(m_body.rotation, departureRotation, m_settings.TurnDegreesPerSecond * Time.fixedDeltaTime));
                if (m_depot == null || !m_depot.IsVehicleGarageFullyOpen) return;
                if (Quaternion.Angle(m_body.rotation, departureRotation) > 1f) return;
                m_phase.Value = FlameCouchRidePhase.LeavingDepot;
                BeginAmbushServer();
            }
            if (Phase == FlameCouchRidePhase.MainRoadPause)
            {
                m_pauseRemaining -= Time.fixedDeltaTime;
                if (m_pauseRemaining > 0f) return;
                m_phase.Value = FlameCouchRidePhase.Climbing;
            }
            if (Phase != FlameCouchRidePhase.LeavingDepot && Phase != FlameCouchRidePhase.Climbing || m_route == null) return;
            float end = Phase == FlameCouchRidePhase.LeavingDepot ? m_route.JoinDistance : m_route.Length;
            float remaining = Mathf.Max(0f, end - m_distance);
            float topSpeed = Phase == FlameCouchRidePhase.LeavingDepot ? m_settings.DepotSpeed : m_settings.MaximumSpeed;
            float braking = Mathf.Max(.1f, m_settings.Braking);
            bool throughTunnel = m_travelToWater && Phase == FlameCouchRidePhase.Climbing;
            float target = throughTunnel ? topSpeed : Mathf.Min(Mathf.Max(.1f, topSpeed), Mathf.Sqrt(2f * braking * remaining));
            float acceleration = Phase == FlameCouchRidePhase.LeavingDepot ? m_settings.DepotAcceleration : m_settings.Acceleration;
            float oldSpeed = m_speed;
            m_speed = Mathf.MoveTowards(m_speed, target, Mathf.Max(.1f, target < m_speed ? braking : acceleration) * Time.fixedDeltaTime);
            m_distance = Mathf.Min(end, m_distance + (oldSpeed + m_speed) * .5f * Time.fixedDeltaTime);
            m_route.Sample(m_distance, out var position, out var direction);
            m_smokeSpeed.Value = m_speed;
            SweepVehiclesServer(position);
            m_body.MovePosition(position);
            if (direction.sqrMagnitude > .001f) m_body.MoveRotation(Quaternion.RotateTowards(m_body.rotation,
                m_route.Rotation(m_distance), m_settings.TurnDegreesPerSecond * Time.fixedDeltaTime));
            if (end - m_distance > .005f) return;
            m_distance = end; m_speed = 0f;
            m_smokeSpeed.Value = 0f;
            m_route.Sample(end, out position, out direction); m_body.MovePosition(position);
            if (Phase == FlameCouchRidePhase.LeavingDepot)
            {
                m_pauseRemaining = Mathf.Max(0f, m_settings.MainRoadPause);
                m_phase.Value = FlameCouchRidePhase.MainRoadPause;
            }
            else if (throughTunnel) BeginWaterTransferServer();
            else { m_phase.Value = FlameCouchRidePhase.Arrived; ClearAmbushServer(); }
        }

        private void Update()
        {
            if (!IsClientInitialized || m_settings == null) return;
            ApplyShowcaseCollision();
            float speedFraction = Mathf.Clamp01(m_smokeSpeed.Value / Mathf.Max(.1f, m_settings.MaximumSpeed));
            bool moving = m_smokeSpeed.Value > .05f &&
                (Phase == FlameCouchRidePhase.LeavingDepot || Phase == FlameCouchRidePhase.Climbing);
            foreach (var audio in m_engineAudio)
                if (audio != null) audio.UpdateEngineLoop(moving, speedFraction, Time.deltaTime);
            float rate = Phase == FlameCouchRidePhase.Display ? 0f : Mathf.Lerp(m_settings.IdleSmokeRate, m_settings.MaximumSmokeRate,
                speedFraction);
            foreach (var smoke in m_exhaustSmoke)
            {
                if (smoke == null) continue;
                var emission = smoke.emission; emission.rateOverTime = rate;
                if (rate > 0f && !smoke.isPlaying) smoke.Play(false);
                else if (rate <= 0f && smoke.isPlaying) smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
