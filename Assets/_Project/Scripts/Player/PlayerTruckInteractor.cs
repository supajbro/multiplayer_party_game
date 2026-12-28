using CouchGuys.CameraSystem;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Input;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Owner input and server-validated player/truck occupancy bridge.</summary>
    [RequireComponent(typeof(PlayerInputReader), typeof(ThirdPersonPlayerController), typeof(NetworkObject))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "CouchGuys.Player", sourceAssembly: "Assembly-CSharp", sourceClassName: "PlayerVanInteractor")]
    public sealed partial class PlayerTruckInteractor : NetworkBehaviour
    {
        [SerializeField] private PlayerInputReader m_input;
        [SerializeField] private ThirdPersonPlayerController m_controller;
        [SerializeField] private CharacterController m_characterController;
        [SerializeField] private Transform m_visualRoot;
        [SerializeField] private ThirdPersonCameraController m_cameraController;
        private CouchGuys.Feedback.PlayerGameFeel m_gameFeel;
        [SerializeField] private Camera m_playerCamera;

        private readonly SyncVar<NetworkObject> m_currentTruckObject = new();
        private readonly SyncVar<int> m_currentSeatIndex = new(-1);
        private TruckController m_nearbyTruck;
        private TruckController m_rearInteractionTruck;
        private float m_holdProgress;
        private float m_nextInteractionTime;
        private float m_nextInputSendTime;
        private float m_nextHornRequestTime;
        private float m_originalFieldOfView;
        private string m_worldInteractionPrompt;
        private string m_vehicleFeedback;
        private float m_vehicleFeedbackUntil;
        private CouchGuyAnimationDriver m_animationDriver;
        private RobotHoverVFX m_hoverVfx;
        private bool m_exitPending;

        public TruckController CurrentTruck => m_currentTruckObject.Value != null &&
            m_currentTruckObject.Value.TryGetComponent(out TruckController truck) ? truck : null;
        public TruckController NearbyTruck => m_nearbyTruck;
        public int CurrentSeatIndex => m_currentSeatIndex.Value;
        public bool IsDriver => CurrentTruck != null && m_currentSeatIndex.Value == 0;
        public float HoldProgress => m_holdProgress;
        public string WorldInteractionPrompt => Time.unscaledTime < m_vehicleFeedbackUntil
            ? m_vehicleFeedback : m_worldInteractionPrompt;

        private void Awake()
        {
            m_input ??= GetComponent<PlayerInputReader>();
            m_controller ??= GetComponent<ThirdPersonPlayerController>();
            m_characterController ??= GetComponent<CharacterController>();
            m_visualRoot ??= transform.Find("Visual");
            m_cameraController ??= GetComponentInChildren<ThirdPersonCameraController>(true);
            m_gameFeel = GetComponent<CouchGuys.Feedback.PlayerGameFeel>();
            m_playerCamera ??= GetComponentInChildren<Camera>(true);
            m_animationDriver = GetComponent<CouchGuyAnimationDriver>();
            m_hoverVfx = GetComponent<RobotHoverVFX>();
            if (m_playerCamera != null) m_originalFieldOfView = m_playerCamera.fieldOfView;
            m_currentTruckObject.OnChange += OnCurrentTruckChanged;
            m_currentSeatIndex.OnChange += OnCurrentSeatIndexChanged;
            InitializeFlameCouch();
            m_patrolId.OnChange += PatrolChanged;
        }

        private void OnDestroy()
        {
            m_currentTruckObject.OnChange -= OnCurrentTruckChanged;
            m_currentSeatIndex.OnChange -= OnCurrentSeatIndexChanged;
            DestroyFlameCouch();
            m_patrolId.OnChange -= PatrolChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (FollowPatrol()) return;
            ApplyVehicleState(CurrentTruck);
            ApplyFlameCouchState(CurrentFlameCouch);
        }

        public override void OnStopServer()
        {
            CurrentPatrol?.Release(this);
            m_patrolId.Value = -1;
            if (CurrentFlameCouch != null) ReleaseFlameCouchServer(CurrentFlameCouch, true);
            TruckController truck = CurrentTruck;
            if (truck != null) truck.LeaveServer(this);
            m_currentSeatIndex.Value = -1;
            m_currentTruckObject.Value = null;
            base.OnStopServer();
        }

        private readonly RideMusicPlayer m_rideMusic = new();
        internal float RideMusicLevel => m_rideMusic.Level;
        private void OnDisable() => m_rideMusic.Stop();

        private void UpdateRideMusic()
        {
            if (!IsClientInitialized || !IsOwner)
            {
                m_rideMusic.Stop();
                return;
            }

            var truck = CurrentTruck;
            var settings = truck != null && truck.IsSpawned && !truck.IsDestroyed && !m_exitPending
                ? truck.Settings : null;
            m_rideMusic.Tick(transform, settings?.RideMusicPrefab, settings?.RideMusicVolume ?? 0f,
                settings?.RideMusicFadeIn ?? 0f, settings?.RideMusicFadeOut ?? 0f);
        }

        private static string UnloadPrompt(TruckController truck, string fallback) =>
            truck.SelectedDelivery > 0 ? $"Press E to Unload Couch {truck.SelectedDelivery:00}" : $"Press E to Unload {fallback}";

        private void Update()
        {
            UpdateRideMusic();
            if (!IsOwner || m_input == null) return;
            if (CurrentPatrol != null && UpdatePatrol()) return;
            if (UpdateFlameCouchInteraction()) return;
            if (TryGetComponent(out PlayerShoppingTrolleyInteractor trolley) && trolley.HasPriorityWorldInteraction())
            { m_nearbyTruck = null; m_holdProgress = 0f; m_worldInteractionPrompt = string.Empty; return; }
            if (TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.HasPriorityWorldInteraction())
            { m_nearbyTruck = null; m_holdProgress = 0f; m_worldInteractionPrompt = string.Empty; return; }
            if (TryGetComponent(out PlayerHealth health) && (health.IsKnockedDown || health.HasReviveInteraction))
            {
                m_holdProgress = 0f;
                m_worldInteractionPrompt = string.Empty;
                return;
            }
            TruckController current = CurrentTruck;
            if (current == null && UpdatePatrol()) return;
            if (current != null)
            {
                m_nearbyTruck = null;
                if (m_currentSeatIndex.Value == 0)
                {
                    SendDrivingInput(current);
                    if (m_input.VehicleHornPressedThisFrame && Time.time >= m_nextHornRequestTime)
                    {
                        m_nextHornRequestTime = Time.time + current.HornCooldown;
                        RequestHornServerRpc();
                    }
                }
                else if (current.HasTurretSeat(m_currentSeatIndex.Value) && m_playerCamera != null && Time.unscaledTime >= m_nextInputSendTime)
                {
                    m_nextInputSendTime = Time.unscaledTime + .05f;
                    Ray aim = CouchGuys.Feedback.PlayerGameFeel.AimRay(m_playerCamera, m_gameFeel);
                    SendTurretInputServerRpc(current.GetTurretAimDirection(m_currentSeatIndex.Value, aim), m_input.VehicleShootHeld);
                }
                UpdateSeatInteraction(current.Settings.ExitHoldDuration, RequestExitServerRpc);
            }
            else
            {
                FindRearInteractionTruck();
                if (m_rearInteractionTruck != null)
                {
                    m_nearbyTruck = null;
                    m_holdProgress = 0f;
                    m_worldInteractionPrompt = GetRearPrompt(m_rearInteractionTruck);
                    if (Time.time >= m_nextInteractionTime && m_input.TryConsumeInteractPress(true))
                    {
                        m_nextInteractionTime = Time.time + m_rearInteractionTruck.Settings.InteractionCooldown;
                        RequestRearInteractionServerRpc(m_rearInteractionTruck.NetworkObject);
                    }
                }
                else
                {
                    m_worldInteractionPrompt = string.Empty;
                    FindNearbyTruck();
                }
                if (m_rearInteractionTruck == null && m_nearbyTruck != null && Time.time >= m_nextInteractionTime)
                    UpdateSeatInteraction(m_nearbyTruck.Settings.EnterHoldDuration, RequestNearbyEntry);
                else if (m_rearInteractionTruck == null) m_holdProgress = 0f;
            }
        }

        public bool HasPriorityWorldInteraction()
        {
            if (IsOwner && (CurrentPatrol != null || NearbyPatrol() != null || CurrentFlameCouch != null || HasFlameCouchInteraction)) return true;
            if (!IsOwner || CurrentTruck != null) return false;
            FindRearInteractionTruck();
            if (m_rearInteractionTruck != null) return true;
            // The carry controller runs first and would otherwise consume the helm press.
            FindNearbyTruck();
            return m_nearbyTruck != null && m_nearbyTruck.Settings.EnterHoldDuration <= 0f;
        }

        private void FindRearInteractionTruck()
        {
            m_rearInteractionTruck = null;
            float closest = float.PositiveInfinity;
            foreach (TruckController truck in TruckController.ActiveTrucks)
            {
                if (truck == null || truck.Settings == null || truck.IsDestroyed ||
                    (truck.IsOccupied && !truck.IsHoverTruck) || !truck.IsPlayerNearRear(transform)) continue;
                float distance = (truck.RearDoorInteractionPoint.position - transform.position).sqrMagnitude;
                if (distance < closest) { closest = distance; m_rearInteractionTruck = truck; }
            }
        }

        private string GetRearPrompt(TruckController truck)
        {
            if (truck.IsHoverTruck)
            {
                var carried = GetComponent<PlayerCouchCarrier>();
                return carried != null && carried.IsCarrying ? "Bring couch close to a free dock to load automatically" :
                    truck.LoadedCouchCount > 0 ? UnloadPrompt(truck, "Nearest Couch") : "Magnetic Docks Empty";
            }
            if (!truck.RearDoorsOpen) return "Press E to Open Doors";
            PlayerCouchCarrier carrier = GetComponent<PlayerCouchCarrier>();
            CouchGuys.Gameplay.Couch.CouchCarryController couch = carrier != null ? carrier.CarriedCouch : null;
            if (couch != null && truck.IsCouchInLoadingRange(couch))
                return "Hold couch near the truck to load automatically";
            if (couch == null && truck.LoadedCouchCount > 0) return UnloadPrompt(truck, "Couch");
            return "Press E to Close Doors";
        }

        private void SendDrivingInput(TruckController current)
        {
            if (Time.unscaledTime < m_nextInputSendTime) return;
            m_nextInputSendTime = Time.unscaledTime + 0.05f;
            SendDrivingInputServerRpc(current.NetworkObject, m_input.VehicleMove);
        }

        private void UpdateSeatInteraction(float duration, System.Action completed)
        {
            if (duration <= 0f)
            {
                m_holdProgress = 0f;
                if (Time.time < m_nextInteractionTime || !m_input.TryConsumeInteractPress(true)) return;
            }
            else
            {
                if (!m_input.VehicleInteractHeld) { m_holdProgress = 0f; return; }
                m_holdProgress += Time.unscaledDeltaTime;
                if (m_holdProgress < duration) return;
            }
            m_holdProgress = 0f;
            m_nextInteractionTime = Time.time + (CurrentTruck != null ? CurrentTruck.Settings.InteractionCooldown : m_nearbyTruck.Settings.InteractionCooldown);
            completed?.Invoke();
        }

        private void RequestNearbyEntry()
        {
            if (m_nearbyTruck != null) RequestEnterServerRpc(m_nearbyTruck.NetworkObject);
        }

        private void FindNearbyTruck()
        {
            m_nearbyTruck = null;
            if (TryGetComponent(out PlayerCouchCarrier carrier) && carrier.IsCarrying) return;
            float closest = float.PositiveInfinity;
            foreach (TruckController truck in TruckController.ActiveTrucks)
            {
                if (truck == null || truck.Settings == null || !truck.HasAvailableSeat) continue;
                int seat = truck.FindEntrySeat(transform.position);
                if (seat < 0) continue;
                float distance = (truck.GetEntryPoint(seat).position - transform.position).sqrMagnitude;
                if (distance < closest) { closest = distance; m_nearbyTruck = truck; }
            }
        }

        [ServerRpc]
        internal void CycleCargoServerRpc(NetworkObject vehicle)
        {
            var truck = CurrentTruck;
            if (truck != null && truck.NetworkObject == vehicle && truck.Driver == NetworkObject &&
                !truck.IsDestroyed && truck.LoadedCouchCount > 1)
                truck.RefreshCargoSelection(true);
        }

        [ServerRpc]
        private void RequestRearInteractionServerRpc(NetworkObject truckObject)
        {
            if (TryGetComponent(out PlayerHealth health) && health.IsKnockedDown) return;
            if (CurrentPatrol != null || CurrentFlameCouch != null || CurrentTruck != null || truckObject == null || !truckObject.TryGetComponent(out TruckController truck)) return;
            truck.InteractWithRearServer(this, GetComponent<PlayerCouchCarrier>());
        }

        [ServerRpc]
        private void RequestEnterServerRpc(NetworkObject truckObject) => EnterTruckServer(truckObject);

        internal bool TryEnterForAiServer(TruckController truck, int seat)
        {
            if (!IsServerInitialized || Owner.IsValid || truck.GetOccupant(seat) != null ||
                truck.FindEntrySeat(transform.position) != seat) return false;
            EnterTruckServer(truck.NetworkObject);
            return CurrentTruck == truck;
        }

        private void EnterTruckServer(NetworkObject truckObject)
        {
            if (TryGetComponent(out PlayerHoverboardInteractor hoverboard) && hoverboard.IsMounted) return;
            if (CurrentPatrol != null || CurrentFlameCouch != null || CurrentTruck != null || truckObject == null || !truckObject.TryGetComponent(out TruckController truck)) return;
            if (TryGetComponent(out PlayerHealth health) && (!health.IsAlive || health.IsKnockedDown)) return;
            if (TryGetComponent(out PlayerCouchCarrier carrier) && carrier.IsCarrying) return;
            if (!truck.TryEnterServer(this, out int seatIndex)) return;
            m_currentSeatIndex.Value = seatIndex;
            m_currentTruckObject.Value = truckObject;
        }

        [Server]
        internal void ShowVehicleFeedbackServer(string message)
        {
            if (Owner != null) ShowVehicleFeedbackTargetRpc(Owner, message);
        }

        [TargetRpc]
        private void ShowVehicleFeedbackTargetRpc(NetworkConnection connection, string message)
        {
            m_vehicleFeedback = message;
            m_vehicleFeedbackUntil = Time.unscaledTime + 1.75f;
        }

        [ServerRpc]
        private void RequestExitServerRpc() => ExitServer(CurrentTruck);

        [ServerRpc]
        private void RequestHornServerRpc()
        {
            if (m_currentSeatIndex.Value == 0) CurrentTruck?.HornServer(this);
        }

        [ServerRpc]
        private void SendTurretInputServerRpc(Vector3 direction, bool fire)
        {
            if (CurrentTruck != null && m_currentSeatIndex.Value > 0)
                CurrentTruck.SetTurretInputServer(this, direction, fire);
        }

        [ServerRpc]
        private void SendDrivingInputServerRpc(NetworkObject truckObject, Vector2 input)
        {
            if (TryGetComponent(out PlayerHealth health) && health.IsKnockedDown) return;
            if (truckObject != null && truckObject == m_currentTruckObject.Value && truckObject.TryGetComponent(out TruckController truck))
                truck.SetInputServer(this, input);
        }

        [Server]
        internal void DetachDownedServer()
        {
            if (CurrentPatrol != null) { ExitPatrolServer(CurrentPatrol, true); return; }
            TruckController truck = CurrentTruck;
            if (truck == null) return;
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            truck.LeaveServer(this);
            m_currentTruckObject.Value = null;
            m_currentSeatIndex.Value = -1;
            ApplyExitObserversRpc(position, rotation);
        }

        [Server]
        internal void ForceExitServer(TruckController truck) => ExitServer(truck, true);

        [Server]
        private void ExitServer(TruckController truck, bool forced = false)
        {
            if (truck == null || CurrentTruck != truck) return;
            if (!truck.TryGetExitPosition(NetworkObject, out Vector3 exitPosition, out Quaternion exitRotation))
            {
                if (!forced)
                {
                    ShowVehicleFeedbackServer("Door exit is blocked");
                    return;
                }
                // A destroyed/despawning truck must always release its occupants.
                // Clear the entire chassis before restoring the player's capsule.
                Vector3 direction = Vector3.ProjectOnPlane(transform.position - truck.transform.position, Vector3.up).normalized;
                if (direction.sqrMagnitude < .01f) direction = truck.transform.right;
                Bounds bounds = new Bounds(truck.transform.position, Vector3.zero);
                foreach (Collider collider in truck.GetComponentsInChildren<Collider>())
                    if (!collider.isTrigger) bounds.Encapsulate(collider.bounds);
                float radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude + 1f;
                exitPosition = bounds.center + direction * radius;
                exitRotation = Quaternion.LookRotation(direction, Vector3.up);
                if (Physics.Raycast(exitPosition + Vector3.up * (bounds.extents.y + 2f), Vector3.down,
                    out RaycastHit ground, bounds.size.y + 8f, ~0, QueryTriggerInteraction.Ignore))
                    exitPosition.y = ground.point.y + .1f;
                else exitPosition.y = bounds.max.y + 1f;
            }
            truck.LeaveServer(this);
            m_currentTruckObject.Value = null;
            m_currentSeatIndex.Value = -1;
            m_controller.Teleport(exitPosition, exitRotation);
            ApplyExitObserversRpc(exitPosition, exitRotation);
        }

        [ObserversRpc(RunLocally = true)]
        private void ApplyExitObserversRpc(Vector3 position, Quaternion rotation)
        {
            // RPCs can arrive before the occupancy SyncVars. Do not snap back into the seat meanwhile.
            m_exitPending = true;
            m_controller.Teleport(position, rotation);
        }

        private void OnCurrentTruckChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            TruckController truck = next != null && next.TryGetComponent(out TruckController value) ? value : null;
            if (truck != null) m_exitPending = false;
            ApplyVehicleState(truck);
        }

        private void OnCurrentSeatIndexChanged(int previous, int next, bool asServer)
        {
            ApplyVehicleState(CurrentTruck);
        }

        private void LateUpdate()
        {
            if (FollowPatrol() || FollowFlameCouchSeat()) return;
            TruckController truck = CurrentTruck;
            if (m_exitPending)
            {
                if (truck == null) m_exitPending = false;
                return;
            }
            if (truck == null) return;
            Transform seat = truck.GetSeatAnchor(m_currentSeatIndex.Value);
            if (seat != null)
            {
                Quaternion rotation = truck.IsHoverTruck ? seat.rotation : truck.transform.rotation;
                transform.SetPositionAndRotation(seat.position + rotation * truck.SeatedRootOffset, rotation);
            }
        }

        private void ApplyVehicleState(TruckController truck)
        {
            if (CurrentPatrol != null) return;
            if (truck == null && CurrentFlameCouch != null)
            {
                // Initial truck SyncVars must not undo a scripted seat on a late observer.
                m_flameApplied = false;
                ApplyFlameCouchState(CurrentFlameCouch);
                return;
            }
            bool seated = truck != null;
            if (m_visualRoot != null) m_visualRoot.gameObject.SetActive(true);
            m_controller?.SetExternalControlPaused(seated);
            if (m_characterController != null) m_characterController.enabled = !seated;
            m_animationDriver?.SetVehicleSeated(seated, m_currentSeatIndex.Value == 0);
            m_animationDriver?.SetTurretGrips(
                seated ? truck.GetTurretLeftGrip(m_currentSeatIndex.Value) : null,
                seated ? truck.GetTurretRightGrip(m_currentSeatIndex.Value) : null);
            if (m_hoverVfx != null) m_hoverVfx.enabled = !seated;
            if (!IsOwner) return;
            m_input?.SetGameplaySuppressed(seated);
            if (seated)
            {
                bool turretPassenger = truck.HasTurretSeat(m_currentSeatIndex.Value);
                var hover = truck.HoverSettings;
                m_cameraController?.FollowVehicle(turretPassenger ? truck.GetSeatAnchor(m_currentSeatIndex.Value) : truck.CameraTarget,
                    turretPassenger ? hover.PassengerCameraDistance : truck.Settings.CameraDistance,
                    turretPassenger ? hover.PassengerCameraHeight : truck.Settings.CameraHeight,
                    truck.Settings.CameraLookSensitivity,
                    truck.Settings.CameraMinimumPitch, truck.Settings.CameraMaximumPitch,
                    truck.Settings.CameraFollowSmoothness, truck.Settings.CameraRotationSmoothness,
                    truck.Settings.CameraCollisionRadius,
                    turretPassenger ? hover.PassengerCameraShoulderOffset : 0f,
                    turretPassenger,
                    turretPassenger ? hover.PassengerCameraPitch : 12f);
                if (m_playerCamera != null) m_playerCamera.fieldOfView = truck.Settings.CameraFieldOfView;
            }
            else
            {
                m_cameraController?.FollowPlayer();
                if (m_playerCamera != null) m_playerCamera.fieldOfView = m_originalFieldOfView;
                m_nextInteractionTime = Time.time + 0.6f;
            }
        }
    }
}
