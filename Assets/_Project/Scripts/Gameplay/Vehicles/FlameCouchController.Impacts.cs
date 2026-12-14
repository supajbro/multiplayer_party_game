using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Enemies;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class FlameCouchController
    {
        private BoxCollider[] m_impactBoxes;
        private readonly Collider[] m_vehicleOverlaps = new Collider[64];
        private readonly RaycastHit[] m_vehicleSweepHits = new RaycastHit[64];

        private bool CanDestroyObstacles => IsServerInitialized && m_speed > .05f &&
            (Phase == FlameCouchRidePhase.LeavingDepot || Phase == FlameCouchRidePhase.Climbing);

        private void OnCollisionEnter(Collision collision) => HitVehicleServer(collision.collider);
        private void OnCollisionStay(Collision collision) => HitVehicleServer(collision.collider);

        // Kinematic traffic and fast, thin obstacles can miss collision callbacks.
        // Sweep the saved hull colliders through the authoritative movement instead.
        private void SweepVehiclesServer(Vector3 destination)
        {
            if (!CanDestroyObstacles) return;
            Vector3 delta = destination - m_body.position;
            float distance = delta.magnitude;
            Quaternion rotation = m_body.rotation;
            Vector3 scale = transform.lossyScale;
            foreach (var box in m_impactBoxes)
            {
                if (!box.enabled || box.isTrigger) continue;
                Vector3 half = Vector3.Scale(box.size * .5f, scale);
                Vector3 origin = m_body.position + rotation * Vector3.Scale(box.center, scale);
                CheckVehicleOverlaps(origin, half, rotation);
                CheckVehicleOverlaps(origin + delta, half, rotation);
                if (distance < .0001f) continue;
                int count = Physics.BoxCastNonAlloc(origin, half, delta / distance, m_vehicleSweepHits,
                    rotation, distance, m_vehicleCollisionLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) HitVehicleServer(m_vehicleSweepHits[i].collider);
                if (count == m_vehicleSweepHits.Length)
                    foreach (var hit in Physics.BoxCastAll(origin, half, delta / distance, rotation,
                        distance, m_vehicleCollisionLayers, QueryTriggerInteraction.Ignore)) HitVehicleServer(hit.collider);
            }
        }

        private void CheckVehicleOverlaps(Vector3 centre, Vector3 half, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(centre, half, m_vehicleOverlaps, rotation,
                m_vehicleCollisionLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) HitVehicleServer(m_vehicleOverlaps[i]);
            if (count == m_vehicleOverlaps.Length)
                foreach (var hit in Physics.OverlapBox(centre, half, rotation,
                    m_vehicleCollisionLayers, QueryTriggerInteraction.Ignore)) HitVehicleServer(hit);
        }

        private void HitVehicleServer(Collider hit)
        {
            if (hit == null || hit.transform.IsChildOf(transform)) return;
            // Attacking rogues also explode if they ram the couch during its
            // deliberate main-road pause, when the couch itself has zero speed.
            bool rogueRamDuringPause = IsServerInitialized && Phase == FlameCouchRidePhase.MainRoadPause &&
                hit.GetComponentInParent<RogueCar>() != null;
            if (!CanDestroyObstacles && !rogueRamDuringPause) return;
            var car = hit.GetComponentInParent<TrafficVehicleController>();
            if (car != null) { if (!car.IsDestroyed) car.DestroyByFlameCouchServer(); return; }
            var truck = hit.GetComponentInParent<TruckController>();
            if (truck != null) { if (!truck.IsDestroyed) truck.DestroyByFlameCouchServer(); return; }
            var board = hit.GetComponentInParent<MagneticHoverboardController>();
            if (board != null && !board.IsDestroyed) board.DestroyByFlameCouchServer();
        }
    }
}
