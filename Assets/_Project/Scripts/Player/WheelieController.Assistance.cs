using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Vehicles;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class WheelieController : ICouchCarrierServer
    {
        private readonly SyncVar<NetworkObject> m_carryObject = new();
        private readonly SyncVar<int> m_carryPoint = new(-1);
        private readonly SyncVar<NetworkObject> m_truckObject = new();
        private readonly SyncVar<int> m_truckSeat = new(-1);
        private Vector3 m_carryIntent;
        private CouchCarryController m_ignoredCarryCollision;
        private TruckController m_yieldedTruck;
        private float m_yieldUntil, m_boardedAt;

        public CouchCarryController CarriedCouch => m_carryObject.Value != null
            ? m_carryObject.Value.GetComponent<CouchCarryController>() : null;
        public int CarriedPointIndex => m_carryPoint.Value;
        public TruckController CurrentTruck => m_truckObject.Value != null
            ? m_truckObject.Value.GetComponent<TruckController>() : null;
        public int CurrentSeatIndex => m_truckSeat.Value;

        NetworkObject ICouchCarrierServer.CarrierNetworkObject => NetworkObject;
        bool ICouchCarrierServer.IsCarrierAvailable => IsSpawned && m_health.IsAlive &&
            !m_health.IsKnockedDown && !m_health.IsReturningToRing && CurrentTruck == null && !m_movingOffNavMesh;
        Vector3 ICouchCarrierServer.GetServerMovementIntent() => m_carryIntent;
        Vector3 ICouchCarrierServer.CalculateDesiredCarryPosition(Vector3 centre)
        {
            Vector3 direction = Vector3.ProjectOnPlane(centre - transform.position, Vector3.up);
            if (direction.sqrMagnitude < .001f) direction = transform.forward;
            return transform.position + direction.normalized * PlayerCouchCarrier.CarryDistance +
                Vector3.up * PlayerCouchCarrier.CarryHeight;
        }

        void ICouchCarrierServer.SetCarriedCouchServer(CouchCarryController couch, int point)
        {
            m_clearedDepot = false;
            m_carryPoint.Value = point;
            m_carryObject.Value = couch.NetworkObject;
            m_carryIntent = Vector3.zero;
            Stop();
            m_agent.updatePosition = false;
            m_agent.speed = 0f;
        }

        void ICouchCarrierServer.ClearCarriedCouchServer(CouchCarryController couch, int point)
        {
            if (CarriedCouch != couch || CarriedPointIndex != point) return;
            m_carryObject.Value = null;
            m_carryPoint.Value = -1;
            m_carryIntent = Vector3.zero;
            m_agent.updatePosition = true;
            m_agent.speed = m_settings.MovementSpeed;
            m_nextDestination = 0f;
            UpdateCarryCollision();
        }

        private void ReleaseCarryServer()
        {
            if (CarriedCouch != null) CarriedCouch.ReleasePointServer(CarriedPointIndex, this);
        }

        private void ReleaseAssistanceServer()
        {
            ReleaseCarryServer();
            ExitTruckServer();
        }

        private bool TickAssistanceServer(NetworkObject leader)
        {
            var interactor = leader.GetComponent<PlayerTruckInteractor>();
            TruckController truck = interactor != null ? interactor.CurrentTruck : null;
            if (CurrentTruck != null)
            {
                if (CurrentTruck != truck || CurrentTruck.IsDestroyed || !m_settings.JoinLeaderTruck)
                    ExitTruckServer();
                else
                {
                    if (CurrentSeatIndex == 0)
                        CurrentTruck.TickWheelieDrivingServer(this,
                            m_settings.DriveDeliveries && Time.time >= m_boardedAt + m_settings.TruckBoardingWait);
                    return true;
                }
            }
            if (truck != null && m_settings.JoinLeaderTruck && !truck.IsDestroyed && !truck.IsGetawayTruck)
            {
                ReleaseCarryServer();
                if (m_yieldedTruck == truck && Time.time < m_yieldUntil) return false;
                if (!m_agent.enabled || !m_agent.isOnNavMesh) return false;
                int seat = truck.FindWheelieSeat();
                Transform door = truck.GetDoorPoint(seat);
                if (seat < 0 || door == null) return false;
                if (Vector3.Distance(transform.position, door.position) <= m_settings.TruckBoardRange &&
                    truck.TryEnterWheelieServer(this, seat))
                {
                    Stop();
                    m_agent.enabled = false;
                    m_truckSeat.Value = seat;
                    m_truckObject.Value = truck.NetworkObject;
                    m_boardedAt = Time.time;
                }
                else
                {
                    SetDestination(door.position, leader.transform.position);
                    m_agent.speed = m_settings.MovementSpeed;
                    if (m_agent.velocity.sqrMagnitude > .01f) TurnTowards(m_agent.velocity);
                }
                return true;
            }

            var human = leader.GetComponent<PlayerCouchCarrier>();
            CouchCarryController target = m_settings.HelpCarry && human != null ? human.CarriedCouch : null;
            if (CarriedCouch != null && (CarriedCouch != target || !CarriedCouch.IsPickupAvailable ||
                CarriedCouch.IsLoaded || !m_agent.enabled || !m_agent.isOnNavMesh)) ReleaseCarryServer();
            if (target == null || target.IsLoaded || !target.IsPickupAvailable ||
                !m_agent.enabled || !m_agent.isOnNavMesh) return false;

            if (CarriedCouch != null)
            {
                TickCarryMovement(human.GetServerMovementIntent());
                return true;
            }
            CouchCarryPoint closest = null;
            float distance = float.PositiveInfinity;
            // Sled handles sit higher than couch grips. Measure reach from the body
            // capsule rather than the navigation root at ground level.
            Vector3 grabOrigin = transform.position + Vector3.up * (m_settings.AgentHeight * .5f);
            for (int point = 0; point < CouchCarryController.MaximumCarryPoints; point++)
            {
                var candidate = target.GetPoint(point);
                if (candidate == null || !candidate.IsAvailable) continue;
                float next = Mathf.Max(0f, Vector3.Distance(candidate.transform.position, grabOrigin) - m_settings.AgentRadius);
                if (next < distance) { closest = candidate; distance = next; }
            }
            if (closest == null) return false;
            Vector3 outward = Vector3.ProjectOnPlane(closest.transform.position - target.transform.position, Vector3.up).normalized;
            Vector3 approach = closest.transform.position + outward * PlayerCouchCarrier.CarryDistance;
            approach.y = leader.transform.position.y;
            if (distance <= m_settings.CarryGrabRange &&
                target.TryGrabPointServer(this, closest.PointIndex)) TickCarryMovement(human.GetServerMovementIntent());
            else
            {
                SetDestination(approach, leader.transform.position);
                m_agent.speed = m_settings.MovementSpeed;
                TurnTowards(closest.transform.position - transform.position);
            }
            return true;
        }

        private void TickCarryMovement(Vector3 intent)
        {
            var couch = CarriedCouch;
            var point = couch.GetPoint(CarriedPointIndex);
            if (point == null) { ReleaseCarryServer(); return; }
            // Mirror the human's authoritative intent, including stopping. Walking toward
            // the leader would pull opposite sides of the furniture against one another.
            m_carryIntent = intent;
            Vector3 anchor = point.transform.position;
            Vector3 outward = Vector3.ProjectOnPlane(anchor - couch.transform.position, Vector3.up);
            float maximum = couch.MaxCarryDistance;
            float minimum = Mathf.Min(PlayerCouchCarrier.CarryDistance, maximum);
            Vector3 movement = ThirdPersonPlayerController.ApplyDirectionalResistance(m_carryIntent,
                transform.position, anchor, outward, minimum,
                Mathf.Clamp(maximum * PlayerCouchCarrier.SoftConstraintStartRatio, minimum, maximum),
                maximum, PlayerCouchCarrier.CouchPushingSpeedMultiplier, out _);
            Vector3 displacement = movement * couch.GetConfiguredCarrierMoveSpeedServer() * Time.deltaTime;
            Vector3 correction = ThirdPersonPlayerController.CalculateAttachmentCorrection(
                transform.position + displacement, anchor, outward, minimum, maximum);
            m_agent.nextPosition = transform.position;
            m_agent.Move(displacement + correction);
            transform.position = m_agent.nextPosition;
            transform.position += ThirdPersonPlayerController.CalculateAttachmentCorrection(
                transform.position, anchor, outward, minimum, maximum);
            m_agent.nextPosition = transform.position;
            TurnTowards(anchor - transform.position);
            UpdateCarryCollision();
        }

        internal void ExitTruckServer(bool yieldToPlayer = false)
        {
            TruckController truck = CurrentTruck;
            if (truck == null) return;
            if (yieldToPlayer)
            {
                m_yieldedTruck = truck;
                m_yieldUntil = Time.time + m_settings.SeatYieldCooldown;
            }
            if (!truck.TryGetExitPosition(NetworkObject, out Vector3 position, out Quaternion rotation))
            {
                Transform door = truck.GetDoorPoint(CurrentSeatIndex);
                Vector3 direction = door != null ? door.forward : truck.transform.right;
                position = (door != null ? door.position : truck.transform.position) + direction * 2f;
                rotation = Quaternion.LookRotation(direction, Vector3.up);
                if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out RaycastHit ground, 12f,
                    ~0, QueryTriggerInteraction.Ignore)) position.y = ground.point.y + .05f;
            }
            truck.LeaveWheelieServer(this);
            m_truckObject.Value = null;
            m_truckSeat.Value = -1;
            transform.SetPositionAndRotation(position, rotation);
            m_nextDestination = 0f;
            m_movingOffNavMesh = true;
            m_verticalSpeed = 0f;
            TryResumeNavigation();
        }

        private void UpdateCarryCollision()
        {
            var couch = CarriedCouch;
            if (couch == m_ignoredCarryCollision) return;
            var capsule = GetComponent<Collider>();
            m_ignoredCarryCollision?.SetCarrierCollisionIgnored(capsule, false);
            m_ignoredCarryCollision = couch;
            m_ignoredCarryCollision?.SetCarrierCollisionIgnored(capsule, true);
        }

        private void LateUpdate()
        {
            TruckController truck = CurrentTruck;
            if (TryGetComponent(out CapsuleCollider capsule)) capsule.enabled = truck == null;
            UpdateCarryCollision();
            if (truck == null) return;
            Transform seat = truck.GetSeatAnchor(CurrentSeatIndex);
            if (seat == null) return;
            Quaternion rotation = truck.IsHoverTruck ? seat.rotation : truck.transform.rotation;
            transform.SetPositionAndRotation(seat.position + rotation * truck.SeatedRootOffset, rotation);
        }
    }
}
