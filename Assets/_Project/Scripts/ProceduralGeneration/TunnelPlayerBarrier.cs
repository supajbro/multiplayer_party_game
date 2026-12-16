using System.Collections.Generic;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Saved solid boundary for players/cargo; autonomous tunnel traffic passes.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TunnelPlayerBarrier : MonoBehaviour
    {
        private static readonly HashSet<TunnelPlayerBarrier> Active = new();
        [SerializeField] private BoxCollider m_barrier;
        private void OnEnable()
        {
            if (!m_barrier) m_barrier = GetComponent<BoxCollider>();
            Active.Add(this);
            foreach (var car in FindObjectsByType<TrafficVehicleController>(FindObjectsSortMode.None)) Allow(car);
            foreach (var truck in FindObjectsByType<GetawayTruckController>(FindObjectsSortMode.None)) Allow(truck);
        }
        private void OnDisable() => Active.Remove(this);
        private void Allow(Component vehicle)
        {
            foreach (var collider in vehicle.GetComponentsInChildren<Collider>(true))
                if (collider != m_barrier) Physics.IgnoreCollision(m_barrier, collider, true);
        }
        // Runs on every activation, including pooled traffic and newly joined clients.
        public static void AllowTraffic(Component vehicle)
        {
            foreach (var barrier in Active)
                if (barrier && barrier.isActiveAndEnabled) barrier.Allow(vehicle);
        }
    }
}
