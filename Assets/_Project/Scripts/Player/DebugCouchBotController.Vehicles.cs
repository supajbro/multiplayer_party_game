using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class DebugCouchBotController
    {
        [Tooltip("Assign to enable Human Support vehicle cooperation and share delivery driving tuning.")]
        [SerializeField] private WheelieSettings m_vehicleDrivingSettings;
        private PlayerTruckInteractor m_supportTruck;
        private PlayerHoverboardInteractor m_supportBoard;
        private bool m_supportAttached;
        private DeliveryManager m_vehicleDeliveries;
        private DeliveryDestination m_vehicleDestination;
        private List<Vector3> m_vehicleRoute;
        private int m_vehicleWaypoint;
        private float m_nextVehicleRoute;

        private bool TickVehicleSupport()
        {
            if (m_leader != null && m_leader.IsSpawned && m_leader.IsAlive && !m_leader.IsAiTeammate &&
                m_leader.gameObject.scene == gameObject.scene)
            {
                if (m_leader.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null &&
                    !truck.CurrentTruck.IsDestroyed && !truck.CurrentTruck.IsGetawayTruck)
                    return SupportTruck(truck.CurrentTruck, !truck.IsDriver);

                if (m_leader.TryGetComponent(out PlayerShoppingTrolleyInteractor cart))
                {
                    if (cart.RidingTrolley != null) return SupportCart(cart.RidingTrolley, true);
                    if (cart.PushingTrolley != null) return SupportCart(cart.PushingTrolley, false);
                }

                if (m_leader.TryGetComponent(out PlayerHoverboardInteractor board))
                {
                    if (board.RidingBoard != null) return SupportBoard(board.RidingBoard, true);
                    if (board.CurrentBoard != null && board.CurrentBoard.AllowsDeckRiders)
                        return SupportBoard(board.CurrentBoard, false);
                }
            }
            if (m_supportAttached) LeaveSupportVehicle();
            return false;
        }

        private bool SupportTruck(TruckController truck, bool drive)
        {
            m_supportTruck ??= GetComponent<PlayerTruckInteractor>();
            if (m_supportAttached && m_supportTruck.CurrentTruck == truck && m_supportTruck.IsDriver == drive)
            {
                if (drive) truck.TickSupportDrivingServer(m_supportTruck, m_vehicleDrivingSettings);
                return true;
            }
            if (m_supportAttached) LeaveSupportVehicle();
            int seat = -1;
            float best = float.PositiveInfinity;
            for (int i = drive ? 0 : 1; i < (drive ? 1 : TruckController.MaximumSeats); i++)
            {
                Transform door = truck.GetDoorPoint(i);
                if (door == null || truck.GetSeatAnchor(i) == null || truck.GetOccupant(i) != null) continue;
                float distance = (door.position - transform.position).sqrMagnitude;
                if (distance >= best) continue;
                seat = i;
                best = distance;
            }
            if (seat < 0) return false;
            ApproachVehicle(truck.GetDoorPoint(seat).position);
            if (m_supportTruck.TryEnterForAiServer(truck, seat)) BeginVehicleRide(drive);
            return true;
        }

        private bool SupportCart(ShoppingTrolleyController cart, bool drive)
        {
            m_trolleyInteractor ??= GetComponent<PlayerShoppingTrolleyInteractor>();
            if (m_supportAttached && (drive ? m_trolleyInteractor.PushingTrolley : m_trolleyInteractor.RidingTrolley) == cart)
            {
                if (drive) cart.SetInput(m_networkObject, DeliveryHeading(cart.transform));
                return true;
            }
            if (m_supportAttached) LeaveSupportVehicle();
            if (drive ? cart.Driver != null : HasPassenger(cart, null)) return false;
            Vector3 target = drive ? cart.PushPoint.position : cart.transform.position;
            ApproachVehicle(target);
            if (drive && Vector3.ProjectOnPlane(target - transform.position, Vector3.up).magnitude >
                m_roleSettings.TrolleyGrabDistance) return true;
            bool boarded = drive ? m_trolleyInteractor.TryGrabTrolleyForAiServer(cart)
                                 : m_trolleyInteractor.TryRideForAiServer(cart);
            if (boarded) BeginVehicleRide(drive);
            return true;
        }

        private bool SupportBoard(MagneticHoverboardController board, bool drive)
        {
            m_supportBoard ??= GetComponent<PlayerHoverboardInteractor>();
            if (m_supportAttached && (drive ? m_supportBoard.CurrentBoard : m_supportBoard.RidingBoard) == board)
            {
                if (drive)
                {
                    Vector3 heading = DeliveryHeading(board.transform);
                    float speed = m_vehicleDrivingSettings.DeliveryDrivingSpeed / 3.6f;
                    float throttle = Mathf.Clamp01(Vector3.Dot(board.transform.forward, heading)) *
                        Mathf.Clamp01(speed / Mathf.Max(.1f, board.Settings.MaximumForwardSpeed));
                    board.SetLookInputServer(m_networkObject, throttle, heading == Vector3.zero ? board.transform.forward : heading);
                }
                return true;
            }
            if (m_supportAttached) LeaveSupportVehicle();
            if (drive ? board.Driver != null : HasPassenger(null, board)) return false;
            ApproachVehicle(drive ? board.MountPosition : board.RearDeckPoint);
            if (m_supportBoard.TryBoardForAiServer(board, drive)) BeginVehicleRide(drive);
            return true;
        }

        private static bool HasPassenger(ShoppingTrolleyController cart, MagneticHoverboardController board)
        {
            foreach (var player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsSpawned) continue;
                if (cart != null && player.TryGetComponent(out PlayerShoppingTrolleyInteractor t) && t.RidingTrolley == cart) return true;
                if (board != null && player.TryGetComponent(out PlayerHoverboardInteractor b) && b.RidingBoard == board) return true;
            }
            return false;
        }

        private void ApproachVehicle(Vector3 target)
        {
            if (State != AiState.ApproachVehicle)
            {
                if (m_reviveTarget != null) ReleaseReviveClaim();
                m_combatTarget = null;
                InterruptCarry(AiState.ApproachVehicle);
                ReleaseTargetSledPointReservation();
                m_targetSledPoint = null;
                m_targetSled = null;
                m_targetCouch = null;
            }
            if (!m_agent.enabled) ConfigureAgent();
            SetDestination(target, m_settings.ApproachSpeed, m_roleSettings.TrolleyStoppingDistance);
            UpdateFacing();
        }

        private void BeginVehicleRide(bool drive)
        {
            StopAgent();
            m_agent.enabled = false;
            m_supportAttached = true;
            State = drive ? AiState.DriveVehicle : AiState.RideVehicle;
        }

        private void LeaveSupportVehicle(bool resume = true)
        {
            if (m_supportTruck != null && m_supportTruck.CurrentTruck != null)
                m_supportTruck.ForceExitServer(m_supportTruck.CurrentTruck);
            else if (m_trolleyInteractor != null && (m_trolleyInteractor.IsPushing || m_trolleyInteractor.RidingTrolley != null))
                m_trolleyInteractor.ReleaseTrolleyForAiServer();
            else if (m_supportBoard != null) m_supportBoard.LeaveBoardForAiServer();
            m_supportAttached = false;
            m_vehicleRoute = null;
            m_nextVehicleRoute = 0f;
            State = AiState.FollowPlayer;
            if (resume) ConfigureAgent();
        }

        private Vector3 DeliveryHeading(Transform vehicle)
        {
            m_vehicleDeliveries ??= FindFirstObjectByType<DeliveryManager>();
            var destination = m_vehicleDeliveries != null ? m_vehicleDeliveries.ActiveDestination : null;
            if (destination == null || destination.DropPosition == null) return Vector3.zero;
            if (destination != m_vehicleDestination || m_vehicleRoute == null)
            {
                if (Time.time < m_nextVehicleRoute) return Vector3.zero;
                m_nextVehicleRoute = Time.time + m_vehicleDrivingSettings.DrivingRouteRefresh;
                var roads = new GetawayRoadRouter();
                if (!m_vehicleDeliveries.TryGetComponent(out NeighbourhoodGenerator generator)) return Vector3.zero;
                roads.Build(generator);
                var end = roads.Nearest(destination.DropPosition.position);
                if (end == null || !roads.TryRoute(vehicle.position, end.Coordinate, out m_vehicleRoute))
                    return Vector3.zero;
                m_vehicleDestination = destination;
                m_vehicleWaypoint = 0;
            }
            float radius = m_vehicleDrivingSettings.DrivingWaypointRadius;
            while (m_vehicleWaypoint < m_vehicleRoute.Count && GetawayRouteFollower.ReachedWaypoint(
                m_vehicleRoute, m_vehicleWaypoint, vehicle.position, radius, radius)) m_vehicleWaypoint++;
            if (m_vehicleWaypoint >= m_vehicleRoute.Count) return Vector3.zero;
            Vector3 target = GetawayRouteFollower.SteeringTarget(m_vehicleRoute, m_vehicleWaypoint,
                vehicle.position, m_vehicleDrivingSettings.DrivingLookAhead);
            return Vector3.ProjectOnPlane(target - vehicle.position, Vector3.up).normalized;
        }
    }
}
