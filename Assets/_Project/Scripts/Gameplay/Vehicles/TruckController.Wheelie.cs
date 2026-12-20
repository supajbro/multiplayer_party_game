using System.Collections.Generic;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class TruckController
    {
        private GetawayRoadRouter m_teammateRoads;
        private DeliveryManager m_teammateDeliveries;
        private DeliveryDestination m_teammateDestination;
        private List<Vector3> m_teammateRoute;
        private int m_teammateWaypoint;
        private float m_nextTeammateRoute;

        internal int FindWheelieSeat()
        {
            if (IsDestroyed || IsGetawayTruck) return -1;
            for (int seat = 0; seat < MaximumSeats; seat++)
                if (GetOccupant(seat) == null && GetSeatAnchor(seat) != null && GetDoorPoint(seat) != null) return seat;
            return -1;
        }

        internal bool TryEnterWheelieServer(WheelieController wheelie, int seat)
        {
            if (!IsServerInitialized || wheelie == null || wheelie.CurrentTruck != null ||
                wheelie.CarriedCouch != null || IsDestroyed || IsGetawayTruck || m_settings == null ||
                seat < 0 || seat >= MaximumSeats || GetOccupant(seat) != null ||
                GetSeatAnchor(seat) == null || GetDoorPoint(seat) == null ||
                GetSeatIndex(wheelie.NetworkObject) >= 0 || wheelie.gameObject.scene != gameObject.scene ||
                Vector3.Distance(wheelie.transform.position, GetDoorPoint(seat).position) > wheelie.Settings.TruckBoardRange)
                return false;
            // Only a teammate of someone actually in this truck may join it.
            if (wheelie.AssignedPlayer == null || GetSeatIndex(wheelie.AssignedPlayer) < 0) return false;
            if (m_rearDoorsOpen.Value && !m_settings.AllowDrivingWithDoorsOpen) SetRearDoorsServer(false);
            SetOccupant(seat, wheelie.NetworkObject);
            if (seat == 0)
            {
                m_driveInput = Vector2.zero;
                m_teammateRoute = null;
                m_teammateDestination = null;
                m_nextTeammateRoute = 0f;
            }
            return true;
        }

        internal void LeaveWheelieServer(WheelieController wheelie)
        {
            if (wheelie == null) return;
            int seat = GetSeatIndex(wheelie.NetworkObject);
            if (seat < 0) return;
            SetOccupant(seat, null);
            if (seat == 0)
            {
                m_driveInput = Vector2.zero;
                m_teammateRoute = null;
                m_teammateDestination = null;
            }
        }

        internal DeliveryDestination FindClosestLoadedDelivery(DeliveryManager manager)
        {
            if (manager == null) return null;
            DeliveryDestination best = null;
            float closest = float.PositiveInfinity;
            foreach (DeliveryInstance job in manager.Deliveries)
            {
                if (job.Status == DeliveryState.Completed || job.Status == DeliveryState.Failed ||
                    job.Couch == null || !job.Couch.TryGetComponent(out CouchCarryController couch) ||
                    couch.LoadedTruckObject != NetworkObject) continue;
                DeliveryDestination destination = manager.GetDestination(job.DestinationIndex);
                if (destination == null || !destination.CanReceiveDelivery) continue;
                float distance = (destination.DropPosition.position - transform.position).sqrMagnitude;
                if (distance < closest) { best = destination; closest = distance; }
            }
            return best;
        }

        internal void TickWheelieDrivingServer(WheelieController wheelie, bool drive)
        {
            if (!IsServerInitialized || wheelie == null || Driver != wheelie.NetworkObject || IsDestroyed) return;
            TickDeliveryDriving(wheelie.Settings, drive, false);
        }

        internal void TickSupportDrivingServer(PlayerTruckInteractor driver, WheelieSettings settings)
        {
            if (!IsServerInitialized || Driver != driver.NetworkObject || IsDestroyed) return;
            TickDeliveryDriving(settings, true, true);
        }

        private void TickDeliveryDriving(WheelieSettings settings, bool drive, bool useActiveDestination)
        {
            m_teammateDeliveries ??= FindFirstObjectByType<DeliveryManager>();
            // Recheck cargo every tick: unloading, failed jobs and a human taking the
            // driver's seat must stop autonomy immediately.
            DeliveryDestination destination = drive ? FindClosestLoadedDelivery(m_teammateDeliveries) : null;
            if (destination == null && useActiveDestination && m_teammateDeliveries != null)
                destination = m_teammateDeliveries.ActiveDestination;
            if (destination == null || destination.DropPosition == null) { SetWheelieInput(Vector2.zero, 0f); return; }
            if (destination != m_teammateDestination || m_teammateRoute == null)
            {
                if (Time.time < m_nextTeammateRoute) { SetWheelieInput(Vector2.zero, 0f); return; }
                m_nextTeammateRoute = Time.time + settings.DrivingRouteRefresh;
                m_teammateDestination = destination;
                m_teammateRoute = null;
                var generator = m_teammateDeliveries.GetComponent<NeighbourhoodGenerator>();
                if (generator == null) { SetWheelieInput(Vector2.zero, 0f); return; }
                m_teammateRoads = new GetawayRoadRouter();
                m_teammateRoads.Build(generator);
                m_teammateRoads.ConfigureVehicleClearance(transform, new Vector3(1.7f, .65f, 1.5f), 1.3f);
                var road = m_teammateRoads.Nearest(destination.DropPosition.position);
                if (road == null || !m_teammateRoads.TryForwardRoute(transform.position, transform.forward,
                    road.Coordinate, out m_teammateRoute))
                { SetWheelieInput(Vector2.zero, 0f); return; }
                m_teammateWaypoint = m_teammateRoute.Count > 1 ? 1 : 0;
            }

            while (m_teammateWaypoint < m_teammateRoute.Count &&
                GetawayRouteFollower.ReachedWaypoint(m_teammateRoute, m_teammateWaypoint, transform.position,
                    settings.DrivingWaypointRadius, settings.DrivingWaypointRadius)) m_teammateWaypoint++;
            // Park on the road beside the destination, ready for the player to unload.
            if (m_teammateWaypoint >= m_teammateRoute.Count) { SetWheelieInput(Vector2.zero, 0f); return; }
            Vector3 target = GetawayRouteFollower.SteeringTarget(m_teammateRoute, m_teammateWaypoint,
                transform.position, settings.DrivingLookAhead);
            Vector3 direction = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            float angle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
            float steer = Mathf.Clamp(angle / 40f, -1f, 1f);
            float remaining = Vector3.ProjectOnPlane(m_teammateRoute[^1] - transform.position, Vector3.up).magnitude;
            float desired = Mathf.Min(settings.DeliveryDrivingSpeed / 3.6f,
                Mathf.Sqrt(2f * Mathf.Max(1f, m_settings.BrakingForce) * Mathf.Max(0f, remaining - settings.DrivingWaypointRadius)));
            desired *= Mathf.Lerp(1f, .28f, Mathf.Clamp01(Mathf.Abs(angle) / 90f));
            // A short swept chassis query stops for traffic, players and scenery.
            float stopping = SpeedKph / 3.6f;
            stopping = stopping * stopping / (2f * Mathf.Max(1f, m_settings.BrakingForce)) + 1f;
            if (!WheelieRoadAheadClear(Mathf.Min(12f, stopping))) desired = 0f;
            if (Mathf.Abs(angle) > 105f)
            {
                // Back up slowly to recover alignment after a collision or overshot turn.
                if (WheelieRoadAheadClear(2f, true))
                    SetWheelieInput(new Vector2(-Mathf.Sign(angle), -1f), -1.5f);
                else SetWheelieInput(Vector2.zero, 0f);
            }
            else SetWheelieInput(new Vector2(steer, 1f), desired);
        }

        private bool WheelieRoadAheadClear(float distance, bool reverse = false)
        {
            Vector3 direction = reverse ? -transform.forward : transform.forward;
            Vector3 centre = m_chassisCollider != null ? m_chassisCollider.bounds.center : transform.position + Vector3.up;
            float halfLength = m_chassisCollider != null ? m_chassisCollider.size.z * transform.lossyScale.z * .5f : 4.5f;
            centre += direction * (halfLength - .1f);
            foreach (RaycastHit hit in Physics.BoxCastAll(centre, new Vector3(1.65f, .6f, .1f), direction,
                transform.rotation, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || IsGroundSurface(hit.collider)) continue;
                if (hit.collider.TryGetComponent(out FishNet.Object.NetworkObject occupant) && GetSeatIndex(occupant) >= 0) continue;
                if (hit.collider.GetComponentInParent<CouchCarryController>() is { } cargo && cargo.LoadedTruckObject == NetworkObject) continue;
                return false;
            }
            return true;
        }

        private void SetWheelieInput(Vector2 input, float desiredSpeed)
        {
            float speed = Vector3.Dot(m_rigidbody.linearVelocity, transform.forward);
            float error = desiredSpeed - speed;
            input.y = Mathf.Abs(error) < .15f ? 0f : Mathf.Clamp(error, -1f, 1f);
            m_driveInput = input;
            m_lastInputTime = Time.time;
        }
    }
}
