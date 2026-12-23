using CouchGuys.Gameplay.Vehicles;
using FishNet.Component.Transforming;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class PlayerTruckInteractor
    {
        private readonly SyncVar<NetworkObject> m_flameCouch = new();
        // NetworkObject references can be read before the couch's spawn on a late observer.
        private readonly SyncVar<int> m_flameCouchId = new(-1);
        private readonly SyncVar<int> m_flameSeat = new(-1);
        private readonly SyncVar<uint> m_flameHopTick = new(uint.MaxValue);
        private FlameCouchController m_appliedFlameCouch;
        private bool m_flameApplied, m_flameExitPending, m_revealAligned, m_inFlight;
        private NetworkTransform m_seatNetworkTransform;
        private float m_nextFlameHop;
        private float m_nextFlameViewReport;
        private readonly Collider[] m_flameExitHits = new Collider[32];
        public FlameCouchController CurrentFlameCouch
        {
            get
            {
                NetworkObject obj = m_flameCouch.Value;
                if (obj == null && m_flameCouchId.Value >= 0)
                {
                    if (IsServerInitialized) ServerManager.Objects.Spawned.TryGetValue(m_flameCouchId.Value, out obj);
                    if (obj == null && IsClientInitialized) ClientManager.Objects.Spawned.TryGetValue(m_flameCouchId.Value, out obj);
                }
                return obj != null && obj.TryGetComponent(out FlameCouchController value) ? value : null;
            }
        }
        public int FlameCouchSeatIndex => m_flameSeat.Value;
        public bool HasFlameCouchInteraction { get; private set; }
        public bool CanSitOnFlameCouch => CanTakeVehicleSeat;
        private bool CanTakeVehicleSeat => IsSpawned && Owner != null && Owner.IsValid && Owner.IsActive &&
            CurrentPatrol == null && CurrentFlameCouch == null && CurrentTruck == null &&
            TryGetComponent(out PlayerHealth health) && health.IsAlive && !health.IsKnockedDown && !health.IsReturningToRing &&
            !(TryGetComponent(out PlayerCouchCarrier carrier) && carrier.IsCarrying) &&
            !(TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted) &&
            (m_controller == null || !m_controller.ExternalControlPaused && !m_controller.MovementLocked);

        private void InitializeFlameCouch()
        {
            m_seatNetworkTransform = GetComponent<NetworkTransform>();
            m_flameCouch.OnChange += FlameCouchChanged;
            m_flameCouchId.OnChange += FlameCouchIdChanged;
            m_flameSeat.OnChange += FlameSeatChanged;
        }
        private void DestroyFlameCouch()
        {
            m_flameCouch.OnChange -= FlameCouchChanged;
            m_flameCouchId.OnChange -= FlameCouchIdChanged;
            m_flameSeat.OnChange -= FlameSeatChanged;
            if (m_flameApplied) ApplyFlameCouchState(null);
        }
        public override void OnStopClient()
        {
            m_rideMusic.Stop();
            ApplyPatrolState(null);
            if (m_flameApplied) ApplyFlameCouchState(null);
            base.OnStopClient();
        }
        private void FlameCouchChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            m_flameExitPending = false;
            ApplyFlameCouchState(CurrentFlameCouch);
        }
        private void FlameSeatChanged(int previous, int next, bool asServer) => ApplyFlameCouchState(CurrentFlameCouch);
        private void FlameCouchIdChanged(int previous, int next, bool asServer) => ApplyFlameCouchState(CurrentFlameCouch);

        private bool UpdateFlameCouchInteraction()
        {
            HasFlameCouchInteraction = false;
            var current = CurrentFlameCouch;
            if (current != null)
            {
                if (m_playerCamera != null && Time.unscaledTime >= m_nextFlameViewReport)
                {
                    m_nextFlameViewReport = Time.unscaledTime + .1f;
                    var eye = m_playerCamera.transform;
                    ReportFlameViewServerRpc(eye.position, eye.rotation, m_playerCamera.fieldOfView,
                        m_playerCamera.aspect, m_playerCamera.farClipPlane);
                }
                HasFlameCouchInteraction = true;
                m_nearbyTruck = null; m_holdProgress = 0f;
                m_worldInteractionPrompt = current.CanLeave ? "Press E to leave Flame Couch" :
                    current.Phase == FlameCouchRidePhase.MainRoadPause ? "Hold on!" : "Flame Couch ride";
                if (current.CanLeave && Time.time >= m_nextInteractionTime && m_input.TryConsumeInteractPress(true))
                {
                    m_nextInteractionTime = Time.time + current.Settings.InteractionCooldown;
                    RequestFlameExitServerRpc();
                }
                if (m_input.ScriptedRideJumpPressedThisFrame && Time.timeScale > 0f) RequestFlameHopServerRpc();
                return true;
            }
            if (!CanSitOnFlameCouch) return false;
            FlameCouchController nearby = null; int seat = -1; float nearest = float.PositiveInfinity;
            foreach (var couch in FlameCouchController.ActiveCouches)
            {
                if (couch == null || !couch.IsSpawned) continue;
                int candidate = couch.FindEntry(transform.position);
                if (candidate < 0) continue;
                float d = (couch.GetEntry(candidate).position - transform.position).sqrMagnitude;
                if (d < nearest) { nearest = d; nearby = couch; seat = candidate; }
            }
            if (nearby == null) return false;
            HasFlameCouchInteraction = true;
            m_nearbyTruck = null; m_holdProgress = 0f;
            m_worldInteractionPrompt = $"Press E to sit on Flame Couch (seat {seat + 1})";
            if (Time.time >= m_nextInteractionTime && m_input.TryConsumeInteractPress(true))
            {
                m_nextInteractionTime = Time.time + nearby.Settings.InteractionCooldown;
                RequestFlameSeatServerRpc(nearby.NetworkObject, seat);
            }
            return true;
        }

        [ServerRpc]
        private void ReportFlameViewServerRpc(Vector3 position, Quaternion rotation, float fieldOfView, float aspect, float farClip)
        {
            CurrentFlameCouch?.ReportAmbushViewServer(this, position, rotation, fieldOfView, aspect, farClip);
        }

        [ServerRpc]
        private void RequestFlameSeatServerRpc(NetworkObject couchObject, int seat)
        {
            if (couchObject != null && couchObject.TryGetComponent(out FlameCouchController couch)) couch.TrySitServer(this, seat);
        }
        [Server]
        public void SitOnFlameCouchServer(FlameCouchController couch, int seat)
        {
            m_flameHopTick.Value = uint.MaxValue; m_flameSeat.Value = seat;
            m_flameCouchId.Value = couch.NetworkObject.ObjectId; m_flameCouch.Value = couch.NetworkObject;
        }
        [ServerRpc]
        private void RequestFlameExitServerRpc()
        {
            var couch = CurrentFlameCouch;
            if (couch != null && couch.CanLeave) ReleaseFlameCouchServer(couch, false);
        }
        [ServerRpc]
        private void RequestFlameHopServerRpc()
        {
            var couch = CurrentFlameCouch;
            if (couch == null || couch.Settings == null || couch.IsTransferring || Time.time < m_nextFlameHop) return;
            m_nextFlameHop = Time.time + Mathf.Max(.1f, couch.Settings.HopDuration);
            m_flameHopTick.Value = TimeManager.Tick;
        }

        [Server]
        public void ReleaseFlameCouchServer(FlameCouchController couch, bool forced)
        {
            if (couch == null || CurrentFlameCouch != couch || !forced && !couch.CanLeave) return;
            if (!TryFindFlameExit(couch, out Vector3 position) && !forced)
            { ShowVehicleFeedbackServer("Flame Couch exit is blocked"); return; }
            Quaternion rotation = Quaternion.Euler(0f, couch.transform.eulerAngles.y, 0f);
            FinishFlameRideServer(couch, position, rotation);
        }

        [Server]
        public void LandFromFlameCouchServer(FlameCouchController couch, Vector3 ground, Quaternion rotation)
        {
            if (CurrentFlameCouch != couch) return;
            if (m_characterController != null)
                ground.y += m_characterController.height * .5f - m_characterController.center.y + .05f;
            FinishFlameRideServer(couch, ground, rotation);
        }

        private void FinishFlameRideServer(FlameCouchController couch, Vector3 position, Quaternion rotation)
        {
            couch.RemovePassengerServer(this);
            m_flameCouch.Value = null; m_flameCouchId.Value = -1; m_flameSeat.Value = -1; m_flameHopTick.Value = uint.MaxValue;
            m_controller?.Teleport(position, rotation);
            if (IsSpawned) ExitFlameCouchObserversRpc(position, rotation);
        }

        private bool TryFindFlameExit(FlameCouchController couch, out Vector3 position)
        {
            var entry = couch.GetEntry(m_flameSeat.Value);
            Vector3 origin = (entry != null ? entry.position : couch.transform.position) + couch.transform.forward * couch.Settings.ExitClearance;
            position = origin;
            float height = m_characterController != null ? m_characterController.height : 1.8f;
            float radius = m_characterController != null ? m_characterController.radius : .35f;
            Vector3 centreOffset = m_characterController != null ? m_characterController.center : Vector3.up * .9f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 candidate = origin + couch.transform.right * (i == 1 ? .85f : i == 2 ? -.85f : 0f) + couch.transform.forward * (i > 2 ? (i - 2) * 1.2f : 0f);
                float nearest = float.PositiveInfinity;
                // Start below ceilings; never choose the vehicle or another player's head as ground.
                foreach (var hit in Physics.RaycastAll(candidate + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(couch.transform) || hit.collider.GetComponentInParent<PlayerTruckInteractor>() != null || hit.normal.y < .5f) continue;
                    if (hit.distance < nearest) { nearest = hit.distance; candidate.y = hit.point.y + height * .5f - centreOffset.y + .05f; }
                }
                if (float.IsPositiveInfinity(nearest)) continue;
                Vector3 centre = candidate + centreOffset;
                float halfLine = Mathf.Max(0f, height * .5f - radius);
                int count = Physics.OverlapCapsuleNonAlloc(centre - Vector3.up * halfLine, centre + Vector3.up * halfLine,
                    radius, m_flameExitHits, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = count >= m_flameExitHits.Length;
                for (int h = 0; h < count; h++) if (m_flameExitHits[h] != null && !m_flameExitHits[h].transform.IsChildOf(transform)) blocked = true;
                if (!blocked) { position = candidate; return true; }
            }
            return false;
        }
        [ObserversRpc(RunLocally = true)]
        private void ExitFlameCouchObserversRpc(Vector3 position, Quaternion rotation)
        {
            m_flameExitPending = true;
            m_controller?.Teleport(position, rotation);
        }

        private bool FollowFlameCouchSeat()
        {
            var couch = CurrentFlameCouch;
            if (couch == null)
            {
                if (m_flameApplied) ApplyFlameCouchState(null);
                m_flameExitPending = false; return false;
            }
            if (m_flameExitPending) return true;
            ApplyFlameCouchState(couch);
            var seat = couch.GetSeat(m_flameSeat.Value);
            if (seat == null || couch.Settings == null) return true;
            var arrival = WaterRegionArrival.Active;
            if (couch.Phase == FlameCouchRidePhase.Launch && arrival != null)
            {
                float elapsed = couch.ArrivalSeconds;
                if (!m_revealAligned && IsOwner)
                {
                    var s = couch.Settings;
                    m_cameraController?.FollowVehicle(couch.CameraTarget, s.CameraDistance, s.CameraHeight, s.LookSensitivity,
                        s.MinimumPitch, s.MaximumPitch, s.CameraFollowSmoothing, s.CameraRotationSmoothing, s.CameraCollisionRadius,
                        alignToTarget: true, initialPitch: 19f, compensateTranslation: true);
                    m_revealAligned = true;
                }
                if (elapsed >= arrival.RevealSeconds)
                {
                    // Keep movement locked and transform replication suspended until touchdown.
                    if (!m_inFlight)
                    {
                        m_inFlight = true;
                        m_animationDriver?.SetVehicleSeated(false, false);
                        if (IsOwner) m_cameraController?.FollowPlayer();
                    }
                    Vector3 offset = Quaternion.Inverse(couch.transform.rotation) *
                        (seat.position + seat.rotation * couch.Settings.SeatedRootOffset - couch.transform.position);
                    Vector3 position = arrival.FlightPosition(m_flameSeat.Value, offset, elapsed);
                    if (m_characterController != null)
                        position.y += (m_characterController.height * .5f - m_characterController.center.y + .05f) *
                            Mathf.InverseLerp(arrival.RevealSeconds, arrival.Duration, elapsed);
                    transform.SetPositionAndRotation(position, arrival.Heading);
                    return true;
                }
            }
            float hop = 0f;
            if (!couch.IsTransferring && m_flameHopTick.Value != uint.MaxValue && TimeManager != null)
            {
                float t = (float)TimeManager.TimePassed(m_flameHopTick.Value, false) / Mathf.Max(.1f, couch.Settings.HopDuration);
                if (t >= 0f && t <= 1f) hop = 4f * couch.Settings.HopHeight * t * (1f - t);
            }
            transform.SetPositionAndRotation(seat.position + seat.rotation * couch.Settings.SeatedRootOffset + Vector3.up * hop, seat.rotation);
            return true;
        }

        private void ApplyFlameCouchState(FlameCouchController couch)
        {
            bool seated = couch != null && couch.Settings != null;
            bool controlsMatch = (m_controller == null || m_controller.ExternalControlPaused) &&
                (m_characterController == null || !m_characterController.enabled) &&
                (!IsOwner || m_input == null || m_input.ScriptedRideActive);
            if (seated && m_flameApplied && m_appliedFlameCouch == couch && controlsMatch || !seated && !m_flameApplied) return;
            m_flameApplied = seated; m_appliedFlameCouch = couch;
            m_inFlight = m_revealAligned = false;
            // Seat state supplies the pose on every peer. Independent world-space
            // packets describe an older couch pose and must not also move the rider.
            if (m_seatNetworkTransform != null)
            {
                m_seatNetworkTransform.SetSynchronizePosition(!seated);
                m_seatNetworkTransform.SetSynchronizeRotation(!seated);
            }
            m_controller?.SetExternalControlPaused(seated);
            if (m_characterController != null) m_characterController.enabled = !seated;
            m_animationDriver?.SetVehicleSeated(seated, false);
            if (m_hoverVfx != null) m_hoverVfx.enabled = !seated;
            if (!IsOwner) return;
            m_input?.SetScriptedRideActive(seated);
            if (seated)
            {
                var s = couch.Settings;
                m_cameraController?.FollowVehicle(couch.CameraTarget, s.CameraDistance, s.CameraHeight, s.LookSensitivity,
                    s.MinimumPitch, s.MaximumPitch, s.CameraFollowSmoothing, s.CameraRotationSmoothing, s.CameraCollisionRadius,
                    compensateTranslation: true);
            }
            else
            {
                m_cameraController?.FollowPlayer();
                m_nextInteractionTime = Time.time + .6f;
            }
        }
    }
}
