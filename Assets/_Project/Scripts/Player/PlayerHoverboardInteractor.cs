using CouchGuys.CameraSystem;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Input;
using CouchGuys.Networking;
using FishNet.Component.Transforming;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    [DefaultExecutionOrder(-30)]
    [RequireComponent(typeof(NetworkObject), typeof(PlayerInputReader), typeof(CharacterController))]
    public sealed partial class PlayerHoverboardInteractor : NetworkBehaviour
    {
        [SerializeField] private PlayerInputReader m_input;
        [SerializeField] private ThirdPersonPlayerController m_controller;
        [SerializeField] private CharacterController m_capsule;
        [SerializeField] private ThirdPersonCameraController m_camera;
        [SerializeField] private NetworkTransform m_networkTransform;
        [SerializeField] private CapsuleCollider m_driverHitbox;
        private MagneticHoverboardController m_hitboxBoard;
        private readonly SyncVar<NetworkObject> m_board = new();
        private MagneticHoverboardController m_nearby;
        private float m_nextInput, m_nextInteraction, m_nextServerInteraction;
        private bool m_magnet, m_applied, m_exitPending;
        private string m_feedback;
        private float m_feedbackUntil;
        private bool m_triggerHeld;
        public event System.Action LocalBoardShotFired;
        public MagneticHoverboardController CurrentBoard => m_board.Value != null ? m_board.Value.GetComponent<MagneticHoverboardController>() : null;
        public bool IsMounted => m_board.Value != null;
        public bool CanUseMagnet => !(TryGetComponent(out PlayerShoppingTrolleyInteractor trolley) && trolley.IsPushing) && IsSpawned && !GameplaySessionController.IsServerGameOver &&
            TryGetComponent(out PlayerHealth h) && h.IsAlive && !h.IsKnockedDown && !h.HasReviveInteraction &&
            !(TryGetComponent(out PlayerTruckInteractor t) && (t.CurrentPatrol != null || t.CurrentTruck != null || t.CurrentFlameCouch != null)) && !IsMounted;
        public bool CanInteract => CanUseMagnet && !(TryGetComponent(out PlayerCouchCarrier c) && c.IsCarrying);
        public bool CanMount => CanInteract;
        public Vector3 LoadingOrigin => m_capsule != null ? transform.TransformPoint(m_capsule.center) : transform.position + Vector3.up;
        public string InteractionPrompt
        {
            get
            {
                if (Time.time < m_feedbackUntil) return m_feedback;
                if (IsMounted) return "Press E to Dismount Hoverboard";
                if (!HasPriorityWorldInteraction()) return null;
                return m_magnet ? m_nearby.Couch != null ? "Press E to Release Couch" :
                    TryGetComponent(out PlayerCouchCarrier carrier) && carrier.IsCarrying ? "Bring couch close to load automatically" : "Press E to Attach Couch" : "Press E to Drive Hoverboard";
            }
        }
        private void Awake()
        {
            m_input ??= GetComponent<PlayerInputReader>(); m_controller ??= GetComponent<ThirdPersonPlayerController>();
            m_capsule ??= GetComponent<CharacterController>(); m_networkTransform ??= GetComponent<NetworkTransform>();
            m_camera ??= GetComponentInChildren<ThirdPersonCameraController>(true);
            m_board.OnChange += OnBoardChanged;
            InitializeDeckRiding();
        }
        private void OnDestroy() { m_board.OnChange -= OnBoardChanged; DestroyDeckRiding(); }
        public override void OnStartClient() { base.OnStartClient(); ApplyState(); ApplyDeckState(); }
        public override void OnStopServer() { ReleaseServer(true); ClearDeckRideServer(); base.OnStopServer(); }
        public override void OnStopClient() { m_rideMusic.Stop(); if (m_applied) RestoreControls(); RestoreDeckState(); base.OnStopClient(); }

        // Queried by the existing truck/couch interaction pipeline before consuming E.
        public bool HasPriorityWorldInteraction()
        {
            if (IsMounted) return true;
            m_nearby = null;
            if (!IsOwner || !CanUseMagnet) return false;
            PlayerCouchCarrier carrier = GetComponent<PlayerCouchCarrier>();
            var carried = carrier != null ? carrier.CarriedCouch : null;
            float closest = float.PositiveInfinity;
            foreach (MagneticHoverboardController board in MagneticHoverboardController.ActiveBoards)
            {
                if (board == null || !board.IsSpawned || board.IsDestroyed || !board.AllowsPlayerDriving || board.Settings == null || board.Driver != null || board.Speed > board.Settings.MagnetMaximumSpeed) continue;
                bool magnet = board.IsNearMagnet(LoadingOrigin,carried) && (carried != null ?
                    board.Couch == null && carried.ActiveCarrierCount == 1 && !carried.IsSled && !carried.IsLoaded &&
                    carried.IsPickupAvailable && board.IsCouchInLoadingRange(carried) : board.Couch != null || board.FindAvailableCouch() != null);
                if (carried != null && !magnet) continue;
                float distance = Vector3.Distance(transform.position, magnet ? board.MagnetPosition : board.MountPosition);
                if ((!magnet && !board.IsInMountRange(transform.position)) || distance >= closest) continue;
                closest = distance; m_nearby = board; m_magnet = magnet;
            }
            return m_nearby != null;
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

            var board = IsMounted ? CurrentBoard : RidingBoard;
            var settings = board != null && board.IsSpawned && !board.IsDestroyed ? board.DriverSettings : null;
            m_rideMusic.Tick(transform, settings?.RideMusicPrefab, settings?.RideMusicVolume ?? 0f,
                settings?.RideMusicFadeIn ?? 0f, settings?.RideMusicFadeOut ?? 0f);
        }

        private void Update()
        {
            UpdateDeckRiding();
            UpdateRideMusic();
            if (!IsOwner || m_input == null) return;
            if (TryGetComponent(out PlayerHealth h) && (!h.IsAlive || h.IsKnockedDown)) return;
            MagneticHoverboardController current = CurrentBoard;
            bool held = current != null && current.CanShoot && m_input.isActiveAndEnabled &&
                m_input.VehicleShootHeld && Time.timeScale > 0f;
            if (current != null && (Time.unscaledTime >= m_nextInput || held != m_triggerHeld))
            {
                m_nextInput = Time.unscaledTime + .05f;
                float throttle = m_input.isActiveAndEnabled && Mathf.Abs(m_input.VehicleMove.y) >= .001f
                    ? Mathf.Sign(m_input.VehicleMove.y) : 0f;
                Vector3 look = m_camera != null ? m_camera.transform.forward : current.transform.forward;
                SendInputServerRpc(throttle, look, held);
            }
            m_triggerHeld = held;
            if (Time.time < m_nextInteraction || !m_input.VehicleInteractPressedThisFrame) return;
            if (current != null)
            {
                if (!m_input.TryConsumeInteractPress(true)) return;
                m_nextInteraction = Time.time + current.Settings.InteractionCooldown; RequestExitServerRpc();
            }
            else if (HasPriorityWorldInteraction())
            {
                if (!m_input.TryConsumeInteractPress(true)) return;
                m_nextInteraction = Time.time + m_nearby.Settings.InteractionCooldown;
                RequestInteractionServerRpc(m_nearby.NetworkObject, m_magnet);
            }
        }
        [ServerRpc] private void SendInputServerRpc(float throttle, Vector3 lookDirection, bool held)
        {
            if (!TryGetComponent(out PlayerHealth h) || !h.IsAlive || h.IsKnockedDown) return;
            var board = CurrentBoard;
            if (board == null) return;
            board.SetLookInputServer(NetworkObject, throttle, lookDirection);
            board.SetMinigunTriggerServer(NetworkObject, held);
        }

        internal void NotifyBoardShot() => LocalBoardShotFired?.Invoke();

        [ServerRpc] private void RequestInteractionServerRpc(NetworkObject boardObject, bool magnet)
        {
            if (Time.time < m_nextServerInteraction || (magnet ? !CanUseMagnet : !CanMount) || boardObject == null || !boardObject.TryGetComponent(out MagneticHoverboardController board)) return;
            m_nextServerInteraction = Time.time + board.Settings.InteractionCooldown;
            if (magnet)
            {
                if (!board.InteractMagnetServer(this, out string reason)) FeedbackTargetRpc(Owner,reason);
                else FeedbackTargetRpc(Owner,string.Empty);
            }
            else MountBoardServer(board);
        }

        private void MountBoardServer(MagneticHoverboardController board)
        {
            if (board.TryMountServer(this))
            {
                ClearDeckRideServer();
                m_board.Value = board.NetworkObject; m_exitPending = false; ApplyState();
            }
        }
        internal bool TryBoardForAiServer(MagneticHoverboardController board, bool drive)
        {
            if (!IsServerInitialized || Owner.IsValid || !CanMount || board.gameObject.scene != gameObject.scene) return false;
            if (drive)
            {
                MountBoardServer(board);
                return CurrentBoard == board;
            }
            if (!CanRideDeck || !board.AllowsDeckRiders || board.Driver == null ||
                Vector3.Distance(DeckFeet, board.RearDeckPoint) > board.Settings.MountRange) return false;
            m_deckPose.Value = new HoverboardRiderPose
            {
                Board = board.NetworkObject,
                Position = board.transform.InverseTransformPoint(board.RearDeckPoint - (DeckFeet - transform.position))
            };
            ApplyDeckState();
            return true;
        }

        internal void LeaveBoardForAiServer()
        {
            if (!IsServerInitialized || Owner.IsValid) return;
            if (IsMounted) ReleaseServer(true);
            else ClearDeckRideServer();
        }

        [ServerRpc] private void RequestExitServerRpc()
        {
            MagneticHoverboardController board=CurrentBoard;
            if (board==null || Time.time < m_nextServerInteraction) return;
            m_nextServerInteraction=Time.time+board.Settings.InteractionCooldown; ReleaseServer(false);
        }
        [Server] public void ReleaseServer(bool forced)
        {
            MagneticHoverboardController board = CurrentBoard;
            if (board == null) return;
            bool safe = board.TryGetDriverExit(m_capsule,out Vector3 position,out Quaternion rotation);
            if (!safe && !forced) { FeedbackTargetRpc(Owner,"Dismount area blocked"); return; }
            if (!safe) { position=transform.position+Vector3.up*.5f; rotation=transform.rotation; }
            board.ReleaseDriverServer(NetworkObject);
            m_board.Value=null; ApplyState();
            m_controller.Teleport(position,rotation);
            m_networkTransform.Teleport();
            ExitObserversRpc(position,rotation);
        }
        [TargetRpc] private void FeedbackTargetRpc(NetworkConnection owner,string message)
        { m_feedback=message; m_feedbackUntil=string.IsNullOrEmpty(message)?0f:Time.time+2f; }
        [ObserversRpc(RunLocally=true)] private void ExitObserversRpc(Vector3 position,Quaternion rotation)
        {
            m_exitPending=true;
            RestoreControls(); m_controller.Teleport(position,rotation);
            if (IsOwner || IsServerInitialized) m_networkTransform.Teleport();
        }
        private void OnBoardChanged(NetworkObject previous,NetworkObject next,bool asServer)
        {
            if (next!=null) m_exitPending=false;
            ApplyState();
        }
        private void ApplyState()
        {
            MagneticHoverboardController board=CurrentBoard;
            if (board == null) { if (m_applied) RestoreControls(); return; }
            m_applied=true;
            m_controller.SetExternalControlPaused(true); m_capsule.enabled=false;
            SetDriverHitbox(board);
            m_networkTransform.SetSynchronizePosition(false); m_networkTransform.SetSynchronizeRotation(false);
            GetComponent<CouchGuyAnimationDriver>()?.SetVehicleSeated(!board.DriverSettings.StandingDriver,true,board.DriverSettings.StandingDriver);
            GetComponent<CouchGuyAnimationDriver>()?.SetHoverboardGrips(board.LeftGrip,board.RightGrip);
            if (TryGetComponent(out RobotHoverVFX vfx)) vfx.enabled=false;
            if (!IsOwner) return;
            m_input.SetGameplaySuppressed(true);
            MagneticHoverboardSettings s=board.DriverSettings;
            m_camera.FollowVehicle(board.CameraTarget,s.CameraDistance,s.CameraHeight,s.CameraSensitivity,-15,60,s.CameraSmoothing,s.CameraSmoothing,.3f);
        }
        private void RestoreControls()
        {
            m_applied=false;
            SetDriverHitbox(null);
            m_controller.SetExternalControlPaused(false);
            // Downed players use the on-foot capsule for knockback too. Health locks
            // movement, but never re-enables a capsule disabled by dismounting.
            // Restore it regardless of health/board SyncVar arrival order.
            m_capsule.enabled=true;
            m_networkTransform.SetSynchronizePosition(true); m_networkTransform.SetSynchronizeRotation(true);
            GetComponent<CouchGuyAnimationDriver>()?.SetVehicleSeated(false,false);
            GetComponent<CouchGuyAnimationDriver>()?.SetHoverboardGrips(null,null);
            if (TryGetComponent(out RobotHoverVFX vfx)) vfx.enabled=true;
            if (IsOwner) { m_input.SetGameplaySuppressed(false); m_camera.FollowPlayer(); }
        }
        private void LateUpdate()
        {
            LateUpdateDeckRiding();
            MagneticHoverboardController board=CurrentBoard;
            if (m_exitPending) { if(board==null)m_exitPending=false; return; }
            if (board!=null && board.DriverAnchor!=null)
                transform.SetPositionAndRotation(board.DriverAnchor.position,board.DriverAnchor.rotation);
        }
        private void SetDriverHitbox(MagneticHoverboardController board)
        {
            if (m_driverHitbox == null || m_hitboxBoard == board) return;
            if (m_hitboxBoard != null)
                foreach (Collider collider in m_hitboxBoard.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(m_driverHitbox,collider,false);
            m_hitboxBoard=board;
            m_driverHitbox.enabled=board!=null;
            if (board!=null)
                foreach (Collider collider in board.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(m_driverHitbox,collider,true);
        }
    }
}
