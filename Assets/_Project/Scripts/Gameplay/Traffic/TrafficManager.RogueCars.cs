using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class TrafficManager
    {
        private sealed class RogueDelivery
        {
            public int DeliveryId;
            public readonly List<NetworkObject> Cars = new();
            public float CheckAt;
            public float ClearSince = -1f;
        }
        private readonly Dictionary<int, RogueDelivery> m_rogueDeliveries = new();
        private readonly List<int> m_finishedRogueDeliveries = new();
        private RogueDelivery m_rogueContext;
        private readonly HashSet<Vector3> m_rogueSpawnPoints = new();
        private DeliveryManager m_rogueDelivery;
        private readonly RogueDelivery m_emptyRogueContext = new();
        private List<NetworkObject> m_rogueCars => (m_rogueContext ?? m_emptyRogueContext).Cars;
        private readonly List<NetworkObject> m_departingRogues = new();
        private Vector3[] m_rogueArrival;
        private float m_rogueCheckAt { get => m_rogueContext.CheckAt; set => m_rogueContext.CheckAt = value; }
        [SerializeField, TextArea, Tooltip("Runtime diagnostic for the independent Rogue Car spawn timer.")]
        private string m_rogueSpawnStatus = "Waiting for an active Hard delivery.";

        private DeliveryTierConfig GetActiveRogueTier()
        {
            if (m_rogueDelivery == null) m_rogueDelivery = GetComponent<DeliveryManager>();
            if (m_rogueDelivery == null) return null;
            foreach (var job in m_rogueDelivery.Deliveries)
            {
                DeliveryTierConfig tier = m_rogueDelivery.GetTierConfig(job.TierIndex);
                if (tier == null || tier.Tier != DeliveryTier.Hard || job.Status != DeliveryState.Transport || job.Couch == null) continue;
                TrackRogueDelivery(job.Id, tier.RogueCarSettings);
                return tier;
            }
            return null;
        }

        private void TrackRogueDelivery(int id, RogueCarSettings settings)
        {
            if (!m_rogueDeliveries.TryGetValue(id, out m_rogueContext))
            {
                m_rogueContext = new RogueDelivery { DeliveryId = id, CheckAt = Time.time + (settings != null ? settings.InitialSpawnDelay : 0f) };
                m_rogueDeliveries.Add(id, m_rogueContext);
            }
        }

        private void UpdateRogueSpawning()
        {
            if (!IsServerStarted()) { m_rogueDeliveries.Clear(); return; }
            UpdateDepartingRogues();
            m_rogueDelivery ??= GetComponent<DeliveryManager>();
            if (m_rogueDelivery == null) return;
            m_finishedRogueDeliveries.Clear();
            foreach (var entry in m_rogueDeliveries)
                if (!m_rogueDelivery.TryGetDelivery(entry.Key, out _)) m_finishedRogueDeliveries.Add(entry.Key);
            foreach (int id in m_finishedRogueDeliveries) RemoveDeliveryRogueCarsServer(id);
            foreach (var job in m_rogueDelivery.Deliveries)
            {
                var tier = m_rogueDelivery.GetTierConfig(job.TierIndex);
                if (tier == null || tier.Tier != DeliveryTier.Hard || job.Status != DeliveryState.Transport) continue;
                TrackRogueDelivery(job.Id, tier.RogueCarSettings);
                UpdateRogueDelivery(tier);
            }
        }

        private void UpdateRogueDelivery(DeliveryTierConfig tier)
        {
            if (!m_regionReady || tier.RogueCarSettings == null || tier.RogueCarPrefab == null)
            {
                m_rogueSpawnStatus = "Cannot spawn: missing road routes, Rogue Car Settings, or Rogue Car Prefab on the Hard tier.";
                return;
            }
            RogueCarSettings settings = tier.RogueCarSettings;
            m_rogueCars.RemoveAll(car => car == null || !car.IsSpawned);
            if (!RogueDepotClear(settings)) return;
            if (ActiveRogueCount() >= settings.MaxActiveCars)
            {
                m_rogueSpawnStatus = $"Active car limit reached ({settings.MaxActiveCars}); no lifetime delivery limit.";
                return;
            }
            if (Time.time < m_rogueCheckAt)
            {
                m_rogueSpawnStatus = $"Next check in {m_rogueCheckAt - Time.time:F0}s ({settings.SpawnChance:P0} chance).";
                return;
            }
            m_rogueCheckAt = Time.time + Mathf.Max(0.1f, settings.SpawnCheckInterval);
            if (Random.value >= Mathf.Clamp01(settings.SpawnChance))
            {
                m_rogueSpawnStatus = "Chance roll skipped this check.";
                return;
            }
            TrySpawnRogueCar(tier);
        }

        [ContextMenu("Spawn Rogue Car Now (Active Hard Delivery Only)")]
        public void SpawnRogueCarNow()
        {
            DeliveryTierConfig tier = IsServerStarted() ? GetActiveRogueTier() : null;
            if (tier == null || tier.RogueCarSettings == null || tier.RogueCarPrefab == null || !m_regionReady)
            {
                Debug.LogWarning("Rogue Car test spawn requires a running server, an active Hard delivery, generated roads, and assigned Rogue Car settings/prefab.", this);
                return;
            }
            m_rogueCars.RemoveAll(car => car == null || !car.IsSpawned);
            if (!RogueDepotClear(tier.RogueCarSettings) || ActiveRogueCount() >= tier.RogueCarSettings.MaxActiveCars)
            {
                Debug.LogWarning("Rogue Car test spawn blocked by depot protection or active car limit.", this);
                return;
            }
            // Only bypass timing and the chance roll. Hard-only, clearance and limits still apply.
            TrySpawnRogueCar(tier);
        }

        private bool TryFindRogueSpawnPose(RogueCarSettings settings, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            float bestScore = float.PositiveInfinity;
            bool found = false;
            m_rogueSpawnPoints.Clear();
            float minDistance = Mathf.Max(settings.MinimumSpawnDistance, m_settings.MinimumPlayerSpawnDistance);
            foreach (TrafficRoute route in m_laneGraph.Routes)
            for (int i = 0; i < route.Waypoints.Length - 1; i++)
            {
                Vector3 roadPoint = route.Waypoints[i];
                if (!m_rogueSpawnPoints.Add(roadPoint)) continue;
                Vector3 candidate = roadPoint + Vector3.up * 0.7f;
                Vector3 direction = Vector3.ProjectOnPlane(route.Waypoints[i + 1] - roadPoint, Vector3.up);
                if (direction.sqrMagnitude < 0.01f) continue;
                if (DepotSafeZone.ContainsExpanded(candidate, settings.DepotClearance)) continue;
                float nearestPlayer = float.PositiveInfinity;
                foreach (PlayerHealth player in PlayerHealth.Instances)
                {
                    if (player == null || !player.IsSpawned || !player.IsAlive) continue;
                    Vector3 offset = candidate - player.transform.position;
                    nearestPlayer = Mathf.Min(nearestPlayer, offset.sqrMagnitude);
                }
                if (nearestPlayer < minDistance * minDistance || float.IsPositiveInfinity(nearestPlayer)) continue;
                float score = nearestPlayer;
                if (score >= bestScore || !IsSpawnClear(roadPoint)) continue;
                if (!HiddenFromAllPlayers(candidate)) continue;
                Vector3[] arrival = RoadSegment(route, i, settings.RoadArrivalDistance);
                if (arrival.Length == 0) continue;
                Quaternion candidateRotation = Quaternion.LookRotation(direction, Vector3.up);
                if (Physics.CheckBox(candidate + Vector3.up * 0.9f, new Vector3(1f, 0.53f, 2f),
                    candidateRotation, ~0, QueryTriggerInteraction.Ignore)) continue;
                position = candidate;
                rotation = candidateRotation;
                m_rogueArrival = arrival;
                bestScore = score;
                found = true;
            }
            return found;
        }

        private void TrySpawnRogueCar(DeliveryTierConfig tier)
        {
            if (m_settings == null || !TryFindRogueSpawnPose(tier.RogueCarSettings, out Vector3 position, out Quaternion rotation))
            {
                m_rogueSpawnStatus = "No clear road spawn point outside the player safety distance.";
                Debug.LogWarning("Rogue Car spawn skipped: no clear vehicle spawn point. Will retry at the next check.", this);
                return;
            }
            NetworkObject prefab = tier.RogueCarPrefab;
            if (prefab.GetComponent<TrafficVehicleController>() == null || prefab.GetComponent<RogueCar>() == null)
            {
                m_rogueSpawnStatus = "Invalid Rogue Car Prefab: missing TrafficVehicleController or RogueCar.";
                Debug.LogError(m_rogueSpawnStatus, this);
                return;
            }
            NetworkObject instance = Instantiate(prefab, position, rotation);
            TrafficVehicleController vehicle = instance.GetComponent<TrafficVehicleController>();
            InstanceFinder.ServerManager.Spawn(instance);
            NetworkObject couch = m_rogueDelivery.TryGetDelivery(m_rogueContext.DeliveryId, out var delivery)
                ? delivery.Couch : null;
            vehicle.InitialiseRogueServer(tier.RogueCarSettings, this,
                vehicle.VisualVariantCount > 0 ? Random.Range(0, vehicle.VisualVariantCount) : 0, couch);
            m_rogueCars.Add(instance);
            instance.GetComponent<RogueCar>().BeginRoadTravel(m_rogueArrival, false);
            m_rogueSpawnStatus = $"Spawned {instance.name} at {position}.";
            Debug.Log($"Rogue Car spawned at {position} for the active Hard delivery.", instance);
        }

        public void RemoveDeliveryRogueCarsServer(int id)
        {
            if (!m_rogueDeliveries.Remove(id, out var runtime)) return;
            if (IsServerStarted())
                foreach (var car in runtime.Cars)
                    if (car != null && car.IsSpawned && !car.GetComponent<TrafficVehicleController>().IsDestroyed)
                    {
                        car.GetComponent<RogueCar>().BeginRoadTravel(DepartureRoad(car.transform), true);
                        m_departingRogues.Add(car);
                    }
        }

        private void ClearRogueCars()
        {
            if (IsServerStarted())
                foreach (var car in m_departingRogues)
                    if (car != null && car.IsSpawned) InstanceFinder.ServerManager.Despawn(car);
            m_departingRogues.Clear();
            foreach (var runtime in m_rogueDeliveries.Values)
                if (IsServerStarted())
                    foreach (var car in runtime.Cars)
                        if (car != null && car.IsSpawned) InstanceFinder.ServerManager.Despawn(car);
            m_rogueDeliveries.Clear();
            m_rogueContext = null;
        }

        private int ActiveRogueCount()
        {
            int count = 0;
            foreach (var rogue in RogueCar.Instances)
                if (rogue != null && !rogue.TryGetComponent<PoliceCar>(out _) && rogue.TryGetComponent<TrafficVehicleController>(out var vehicle) &&
                    vehicle.IsServerInitialized && vehicle.IsSpawned && !vehicle.IsDestroyed) count++;
            return count;
        }

        private bool RogueDepotClear(RogueCarSettings settings)
        {
            bool partyOutside = false;
            foreach (var player in PlayerHealth.Instances)
                if (player != null && player.IsSpawned && player.IsAlive && !player.IsAiTeammate &&
                    !DepotSafeZone.ContainsExpanded(player.transform.position, settings.DepotClearance)) partyOutside = true;
            if (!partyOutside || !m_rogueDelivery.TryGetDelivery(m_rogueContext.DeliveryId, out var job) || job.Couch == null ||
                DepotSafeZone.ContainsExpanded(job.Couch.transform.position, settings.DepotClearance))
            {
                m_rogueContext.ClearSince = -1f;
                m_rogueSpawnStatus = "Waiting for the delivery couch to clear the depot frontage.";
                return false;
            }
            if (m_rogueContext.ClearSince < 0f) m_rogueContext.ClearSince = Time.time;
            return Time.time - m_rogueContext.ClearSince >= settings.DepotExitGrace;
        }

        // Missing/stale camera reports cannot prove a hidden spawn or safe disappearance.
        private bool HiddenFromAllPlayers(Vector3 position)
        {
            var bounds = new Bounds(position + Vector3.up * 1.5f, new Vector3(7f, 6f, 11f));
            bool observer = false;
            foreach (var player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsSpawned || player.IsAiTeammate) continue;
                observer = true;
                if (!player.TryGetComponent<NetworkPlayerOwnership>(out var owner) ||
                    !owner.TryGetServerSpawnView(out var eye, out _, out var planes) ||
                    FlameCouchSpawnVisibility.IsVisible(bounds, eye, planes)) return false;
            }
            return observer;
        }

        private static Vector3[] RoadSegment(TrafficRoute route, int start, float length)
        {
            var points = new List<Vector3>();
            float travelled = 0f;
            for (int i = start + 1; i < route.Waypoints.Length; i++)
            {
                if (DepotSafeZone.Intersects(route.Waypoints[i - 1], route.Waypoints[i])) break;
                points.Add(route.Waypoints[i]);
                travelled += Vector3.Distance(route.Waypoints[i - 1], route.Waypoints[i]);
                if (travelled >= length) break;
            }
            return points.ToArray();
        }

        private Vector3[] DepartureRoad(Transform car)
        {
            Vector3[] best = null;
            float score = float.PositiveInfinity;
            foreach (var route in m_laneGraph.Routes)
                for (int i = 0; i < route.Waypoints.Length - 1; i++)
                {
                    float distance = (route.Waypoints[i] - car.position).sqrMagnitude;
                    if (distance >= score || DepotSafeZone.Intersects(car.position, route.Waypoints[i])) continue;
                    var segment = RoadSegment(route, i, 150f);
                    if (segment.Length == 0) continue;
                    var points = new List<Vector3> { route.Waypoints[i] };
                    points.AddRange(segment); best = points.ToArray(); score = distance;
                }
            return best;
        }

        private void UpdateDepartingRogues()
        {
            for (int i = m_departingRogues.Count - 1; i >= 0; i--)
            {
                var car = m_departingRogues[i];
                if (car == null || !car.IsSpawned || car.GetComponent<TrafficVehicleController>().IsDestroyed)
                { m_departingRogues.RemoveAt(i); continue; }
                if (!HiddenFromAllPlayers(car.transform.position)) continue;
                InstanceFinder.ServerManager.Despawn(car);
                m_departingRogues.RemoveAt(i);
            }
        }
    }
}
