using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Traffic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class PlayerTruckInteractor
    {
        // A late observer may receive the rider before the vehicle spawns.
        private readonly SyncVar<int> m_patrolId = new(-1);
        private bool m_patrolApplied;
        private Vector3 m_originalVisualScale;
        private float m_patrolCooldown;

        public PoliceCar CurrentPatrol
        {
            get
            {
                int id = m_patrolId.Value;
                if (id < 0) return null;
                NetworkObject obj = null;
                if (IsServerInitialized) ServerManager.Objects.Spawned.TryGetValue(id, out obj);
                if (obj == null && IsClientInitialized) ClientManager.Objects.Spawned.TryGetValue(id, out obj);
                return obj != null && obj.TryGetComponent(out PoliceCar car) ? car : null;
            }
        }

        private PoliceCar NearbyPatrol()
        {
            if (!CanTakeVehicleSeat || TryGetComponent(out PlayerCouchCarrier carrier) && carrier.HandsBusy ||
                TryGetComponent(out PlayerHoverboardInteractor board) && board.RidingBoard != null ||
                 TryGetComponent(out PlayerShoppingTrolleyInteractor trolley) &&
                (trolley.IsPushing || trolley.RidingTrolley != null)) return null;
            PoliceCar closest = null;
            float best = float.PositiveInfinity;
            foreach (var rogue in RogueCar.Instances)
            {
                if (rogue == null || !rogue.TryGetComponent(out PoliceCar car) || !car.CanEnter(transform.position)) continue;
                float distance = (car.DriverSeat.position - transform.position).sqrMagnitude;
                if (distance >= best) continue;
                closest = car;
                best = distance;
            }
            return closest;
        }

        private bool UpdatePatrol()
        {
            var car = CurrentPatrol;
            bool seated = car != null;
            if (!seated) car = NearbyPatrol();
            if (car == null) return false;
            m_holdProgress = 0;
            m_nearbyTruck = m_rearInteractionTruck = null;
            m_worldInteractionPrompt = seated ? "Press E to Exit Police Car" : "Press E to Drive Police Car";
            if (Time.time >= m_nextInteractionTime && m_input.TryConsumeInteractPress(true))
            {
                m_nextInteractionTime = Time.time + .35f;
                PatrolInteractServerRpc(car.Vehicle.NetworkObject, seated);
            }
            else if (seated && Time.unscaledTime >= m_nextInputSendTime)
            {
                m_nextInputSendTime = Time.unscaledTime + .05f;
                float move = m_input.isActiveAndEnabled ? m_input.VehicleMove.y : 0f;
                float throttle = Mathf.Abs(move) >= .001f ? Mathf.Sign(move) : 0f;
                Transform view = m_cameraController != null ? m_cameraController.transform :
                    m_playerCamera != null ? m_playerCamera.transform : car.transform;
                PatrolInputServerRpc(car.Vehicle.NetworkObject, throttle, view.eulerAngles.y,
                    m_input.isActiveAndEnabled && m_input.VehicleShootHeld && Time.timeScale > 0f);
            }
            return true;
        }

        [ServerRpc]
        private void PatrolInteractServerRpc(NetworkObject target, bool exit)
        {
            if (target == null || Time.time < m_patrolCooldown || !target.TryGetComponent(out PoliceCar car)) return;
            if (exit)
            {
                if (CurrentPatrol == car) ExitPatrolServer(car, false);
                return;
            }
            EnterPatrolServer(car);
        }

        internal void EnterPatrolServer(PoliceCar car)
        {
            if (!IsServerInitialized || car == null || CurrentPatrol != null || NearbyPatrol() != car || !car.TryClaim(this)) return;
            m_patrolCooldown = Time.time + .25f;
            m_patrolId.Value = car.Vehicle.NetworkObject.ObjectId;
        }

        [ServerRpc]
        private void PatrolInputServerRpc(NetworkObject target, float throttle, float cameraYaw, bool shooting)
        {
            if (target != null && target.ObjectId == m_patrolId.Value)
                CurrentPatrol?.SetInput(this, throttle, cameraYaw, shooting);
        }

        internal void ExitPatrolServer(PoliceCar car, bool forced)
        {
            if (car == null || m_patrolId.Value != car.Vehicle.NetworkObject.ObjectId) return;
            var root = car.transform;
            Vector3 exit = root.position + Vector3.up * 2.4f;
            bool clear = false;
            for (int i = 0; i < 4; ++i)
            {
                var axis = i < 2 ? root.right : root.forward;
                var offset = Vector3.ProjectOnPlane(axis, Vector3.up).normalized *
                    ((i & 1) == 0 ? -1 : 1) * (i < 2 ? 2f : 2.65f);
                var candidate = root.position + offset;
                if (!Physics.Raycast(candidate + Vector3.up * 1.8f, Vector3.down, out var ground,
                    4f, ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < .55f ||
                    ground.collider.transform.IsChildOf(root)) continue;
                candidate = ground.point + Vector3.up * .08f;
                float radius = m_characterController.radius;
                if (Physics.CheckCapsule(candidate + Vector3.up * radius,
                    candidate + Vector3.up * (m_characterController.height - radius), radius,
                    ~0, QueryTriggerInteraction.Ignore)) continue;
                clear = true;
                exit = candidate;
                break;
            }
            if (!clear && !forced) { ShowVehicleFeedbackServer("Door exit is blocked"); return; }
            car.Release(this);
            m_patrolId.Value = -1;
            m_patrolCooldown = Time.time + .5f;
            Quaternion rotation = Quaternion.Euler(0, root.eulerAngles.y, 0);
            m_controller.Teleport(exit, rotation);
            ApplyExitObserversRpc(exit, rotation);
        }

        private void PatrolChanged(int previous, int next, bool asServer)
        {
            if (next >= 0) m_exitPending = false;
            ApplyPatrolState(CurrentPatrol);
        }

        private bool FollowPatrol()
        {
            var car = CurrentPatrol;
            ApplyPatrolState(car);
            if (car == null) return false;
            if (!m_exitPending)
            {
                var seat = car.DriverSeat;
                transform.SetPositionAndRotation(seat.position, seat.rotation);
            }
            return true;
        }

        private void ApplyPatrolState(PoliceCar car)
        {
            bool seated = car != null;
            if (seated == m_patrolApplied) return;
            m_patrolApplied = seated;
            m_seatNetworkTransform?.SetSynchronizePosition(!seated);
            m_seatNetworkTransform?.SetSynchronizeRotation(!seated);
            if (m_visualRoot != null)
            {
                if (seated) m_originalVisualScale = m_visualRoot.localScale;
                m_visualRoot.localScale = seated ? m_originalVisualScale * car.DriverSeat.localScale.x : m_originalVisualScale;
            }
            m_controller.SetExternalControlPaused(seated);
            m_characterController.enabled = !seated;
            m_animationDriver?.SetVehicleSeated(seated, seated);
            if (m_hoverVfx != null) m_hoverVfx.enabled = !seated;
            if (!IsOwner) return;
            m_input.SetGameplaySuppressed(seated);
            if (seated)
                m_cameraController?.FollowVehicle(car.transform, 6.5f, 2.4f, .12f, -35f, 65f, 9f, 7f, .22f);
            else
            {
                m_cameraController?.FollowPlayer();
                m_nextInteractionTime = Time.time + .5f;
                m_worldInteractionPrompt = string.Empty;
            }
        }
    }
}
