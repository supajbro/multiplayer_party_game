using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class TrafficVehicleController
    {
        private readonly VehicleContactCache m_contacts = new();
        private readonly List<(Rigidbody body, int carRevision, int vehicleRevision)> m_registered = new();

        private sealed class PlayerRecovery
        {
            public PlayerHealth Player;
            public bool Yielded;
            public float ResumeAt = float.PositiveInfinity;
        }

        private readonly List<PlayerRecovery> m_playerRecoveries = new();

        private bool IsRecoveringFromThisCar(PlayerHealth player)
        {
            foreach (PlayerRecovery recovery in m_playerRecoveries)
                if (recovery.Player == player) return true;
            return false;
        }

        private void TrackKnockedDownPlayer(PlayerHealth player)
        {
            if (!IsOrdinaryTraffic || !player.IsKnockedDown || IsRecoveringFromThisCar(player)) return;
            m_playerRecoveries.Add(new PlayerRecovery { Player = player });
            KeepFullPhysicsForInteraction();
        }

        private bool UpdatePlayerRecoveryYield(float now)
        {
            bool yield = false;
            for (int index = m_playerRecoveries.Count - 1; index >= 0; index--)
            {
                PlayerRecovery recovery = m_playerRecoveries[index];
                if (recovery.Player == null || !recovery.Player.isActiveAndEnabled)
                {
                    m_playerRecoveries.RemoveAt(index);
                    continue;
                }

                if (recovery.Player.IsKnockedDown)
                {
                    recovery.ResumeAt = float.PositiveInfinity;
                    // Include the front half of the chassis: a hit can leave a player
                    // partly underneath it. Ignore players behind or in another lane.
                    Vector3 local = transform.InverseTransformPoint(recovery.Player.transform.position);
                    Vector3 centre = m_bodyCollider != null ? m_bodyCollider.center : Vector3.zero;
                    Vector3 size = m_bodyCollider != null ? m_bodyCollider.size : new Vector3(1.78f, 1.08f, 3.75f);
                    bool ahead = local.z >= centre.z &&
                        local.z <= centre.z + size.z * .5f + m_settings.SafeFollowingDistance &&
                        Mathf.Abs(local.x - centre.x) <= size.x * .5f + .75f &&
                        Mathf.Abs(local.y - centre.y) <= 3f;
                    recovery.Yielded |= ahead;
                    yield |= ahead;
                    continue;
                }

                if (float.IsPositiveInfinity(recovery.ResumeAt))
                    recovery.ResumeAt = recovery.Yielded ? now + m_settings.PlayerRecoveryDelay : now;
                if (now < recovery.ResumeAt) yield = true;
                else m_playerRecoveries.RemoveAt(index);
            }
            return yield;
        }

        private void BrakeForPlayerRecovery()
        {
            Vector3 normal = TryGetGroundNormal(out Vector3 groundNormal) ? groundNormal : Vector3.up;
            Vector3 velocity = Vector3.ProjectOnPlane(m_rigidbody.linearVelocity, normal);
            Vector3 stopped = Vector3.MoveTowards(velocity, Vector3.zero,
                m_settings.PlayerBrakingStrength * Time.fixedDeltaTime);
            m_rigidbody.AddForce(stopped - velocity, ForceMode.VelocityChange);
            m_wheelSteering.Value = 0f;
        }

        // Rogue cars share this controller, but retain their combat collisions.
        internal bool IsOrdinaryTraffic => m_rogueSettings == null && GetComponent<RogueCar>() == null;

        private void TickPlayerVehicleContacts()
        {
            if (!IsOrdinaryTraffic) return;
            m_contacts.Refresh(m_rigidbody, false);
            int index = 0;
            foreach (TruckController truck in TruckController.ActiveTrucks)
            {
                if (truck == null || truck.IsGetawayTruck) continue;
                CheckPlayerVehicleContact(truck.TrafficContacts, index++);
            }
            foreach (MagneticHoverboardController board in MagneticHoverboardController.ActiveBoards)
            {
                if (board != null) CheckPlayerVehicleContact(board.TrafficContacts, index++);
            }
            if (index < m_registered.Count) m_registered.RemoveRange(index, m_registered.Count - index);
        }

        private void CheckPlayerVehicleContact(VehicleContactCache other, int index)
        {
            Rigidbody vehicle = other.Body;
            if (index == m_registered.Count) m_registered.Add(default);
            var previous = m_registered[index];
            bool registered = previous.body == vehicle && previous.carRevision == m_contacts.Revision &&
                previous.vehicleRevision == other.Revision;
            m_registered[index] = (vehicle, m_contacts.Revision, other.Revision);
            if (m_contacts.Active.Count == 0 || other.Active.Count == 0) return;

            Vector3 velocity = m_isDistantSimulation ? m_distantVelocity : m_rigidbody.linearVelocity;
            // A new pairing must ignore solver collisions before its first simulation,
            // even at a distance. Recheck nearby pairs including reactivated shapes.
            if (registered)
            {
                Vector3 relative = velocity - (vehicle.isKinematic ? Vector3.zero : vehicle.linearVelocity);
                Bounds sweep = m_contacts.Bounds;
                sweep.Encapsulate(new Bounds(sweep.center + relative * Time.fixedDeltaTime, sweep.size));
                sweep.Expand(.1f);
                if (!sweep.Intersects(other.Bounds)) return;
            }
            bool touching = IgnoreAndCheckContact(m_rigidbody, vehicle, m_contacts.Active,
                other.Active, Time.fixedDeltaTime, velocity);
            if (!touching || !IsServerInitialized || IsDestroyed || m_settings == null) return;
            // The wreck/VFX still launch normally. This contact must not damage or
            // knock down seated players through the explosion's character damage.
            Component driver = vehicle.TryGetComponent(out TruckController truck) ? truck.Driver :
                vehicle.TryGetComponent(out MagneticHoverboardController board) ? board.Driver : null;
            DestroyVehicleServer(false, driver);
        }

        // Synchronous, main-thread only. No callbacks or yields while enumerating the sweep.
        private static PhysicsQueryBuffer s_contactQueries;

        internal static bool IgnoreAndCheckContact(Rigidbody traffic, Rigidbody vehicle,
            List<Collider> trafficColliders, List<Collider> vehicleColliders, float dt, Vector3 trafficVelocity)
        {
            bool touching = false;
            Vector3 travel = (trafficVelocity - (vehicle.isKinematic ? Vector3.zero : vehicle.linearVelocity)) * dt;
            foreach (Collider carCollider in trafficColliders)
            {
                if (carCollider == null || carCollider.isTrigger || !carCollider.enabled ||
                    carCollider.attachedRigidbody != traffic) continue;
                foreach (Collider vehicleCollider in vehicleColliders)
                {
                    if (vehicleCollider == null || vehicleCollider.isTrigger || !vehicleCollider.enabled ||
                        vehicleCollider.attachedRigidbody != vehicle) continue;
                    // Do this before simulation, including for wrecks. Collision
                    // callbacks run after the solver has already imparted an impulse.
                    if (!Physics.GetIgnoreCollision(carCollider, vehicleCollider))
                        Physics.IgnoreCollision(carCollider, vehicleCollider);
                    if (carCollider.bounds.Intersects(vehicleCollider.bounds) &&
                        Physics.ComputePenetration(carCollider, carCollider.transform.position,
                        carCollider.transform.rotation, vehicleCollider, vehicleCollider.transform.position,
                        vehicleCollider.transform.rotation, out _, out _)) touching = true;
                }

                if (touching || travel.sqrMagnitude < .000001f) continue;
                Bounds sweptBounds = carCollider.bounds;
                sweptBounds.Encapsulate(new Bounds(sweptBounds.center + travel, sweptBounds.size));
                bool nearby = false;
                foreach (Collider target in vehicleColliders)
                    if (target != null && target.enabled && !target.isTrigger &&
                        target.attachedRigidbody == vehicle && sweptBounds.Intersects(target.bounds))
                    { nearby = true; break; }
                if (!nearby) continue;
                // Queries still see ignored collider pairs. Relative motion also
                // catches a moving player vehicle hitting a stationary traffic car.
                System.ArraySegment<RaycastHit> hits;
                Vector3 scale = carCollider.transform.lossyScale;
                scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                if (carCollider is BoxCollider box)
                    hits = s_contactQueries.BoxCast(box.transform.TransformPoint(box.center),
                        Vector3.Scale(box.size * .5f, scale), travel.normalized,
                        box.transform.rotation, travel.magnitude, ~0, QueryTriggerInteraction.Ignore);
                else if (carCollider is SphereCollider sphere)
                    hits = s_contactQueries.SphereCast(sphere.transform.TransformPoint(sphere.center),
                        sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)),
                        travel.normalized, travel.magnitude, ~0, QueryTriggerInteraction.Ignore);
                else continue;
                foreach (RaycastHit hit in hits)
                {
                    if (hit.rigidbody == vehicle && vehicleColliders.Contains(hit.collider))
                    { touching = true; break; }
                }
            }
            return touching;
        }
    }
}
