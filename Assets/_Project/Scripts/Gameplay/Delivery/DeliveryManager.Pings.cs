using System.Collections.Generic;
using CouchGuys.UI;
using UnityEngine;

namespace CouchGuys.Gameplay.Delivery
{
    public sealed partial class DeliveryManager
    {
        [Header("Automatic House Pings")]
        [SerializeField] private DeliveryPingSettings m_deliveryPingSettings;
        private readonly Dictionary<int, DeliveryHouseArrow> m_housePings = new();
        private readonly HashSet<int> m_activePingDestinations = new();
        private readonly List<int> m_removedHousePings = new();
        private bool m_housePingsDirty = true;

        public DeliveryHouseArrow GetHousePing(int destinationIndex) =>
            m_housePings.TryGetValue(destinationIndex, out var ping) ? ping : null;

        private void RefreshHousePings()
        {
            if (!IsClientInitialized || !m_housePingsDirty || !m_generator.HasGeneratedNeighbourhood) return;
            m_deliveryPingSettings ??= Resources.Load<DeliveryPingSettings>("UI/DeliveryPings");
            var prefab = m_deliveryPingSettings != null ? m_deliveryPingSettings.ArrowPrefab : null;
            if (prefab == null) return;
            m_housePingsDirty = false;
            ReconcileHousePings(m_deliveries, prefab);
        }

        private void ReconcileHousePings(IReadOnlyList<DeliveryInstance> deliveries, DeliveryHouseArrow prefab)
        {
            m_activePingDestinations.Clear();
            foreach (var job in deliveries)
            {
                if (job.Status != DeliveryState.Accepted && job.Status != DeliveryState.CouchSpawned &&
                    job.Status != DeliveryState.Transport) continue;
                var destination = GetDestination(job.DestinationIndex);
                var tier = GetTierConfig(job.TierIndex);
                if (destination == null || tier == null) continue;
                if (!m_activePingDestinations.Add(job.DestinationIndex)) continue;
                if (!m_housePings.TryGetValue(job.DestinationIndex, out var arrow) || arrow == null)
                {
                    arrow = Instantiate(prefab, transform);
                    m_housePings[job.DestinationIndex] = arrow;
                }
                arrow.Bind(destination, tier.Colour);
            }
            m_removedHousePings.Clear();
            foreach (var entry in m_housePings)
            {
                if (m_activePingDestinations.Contains(entry.Key)) continue;
                if (entry.Value != null) Destroy(entry.Value.gameObject);
                m_removedHousePings.Add(entry.Key);
            }
            foreach (int index in m_removedHousePings) m_housePings.Remove(index);
        }

        private void ClearHousePings()
        {
            foreach (var arrow in m_housePings.Values)
                if (arrow != null) Destroy(arrow.gameObject);
            m_housePings.Clear();
            m_activePingDestinations.Clear();
            m_housePingsDirty = true;
        }
    }
}
