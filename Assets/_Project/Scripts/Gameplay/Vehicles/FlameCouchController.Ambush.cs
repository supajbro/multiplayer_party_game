using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class FlameCouchController
    {
        private readonly List<NetworkObject> m_ambushEnemies = new();
        private readonly Dictionary<NetworkObject, float> m_ambushBirths = new();
        private readonly Dictionary<int, AmbushView> m_ambushViews = new();
        private readonly RaycastHit[] m_spawnGroundHits = new RaycastHit[32];
        private NavMeshPath m_ambushPath;
        private bool m_ambushStarted;
        private float m_nextThiefWave, m_nextCarWave;
        private int m_ambushSpawnSequence;
        internal int AmbushEnemyCount => m_ambushEnemies.Count;
        internal int AmbushTotalSpawned { get; private set; }
        internal int AmbushFastSpawned { get; private set; }
        private struct AmbushView { internal Vector3 Position; internal Plane[] Planes; internal float Received; }

        internal void ReportAmbushViewServer(PlayerTruckInteractor passenger, Vector3 position, Quaternion rotation, float fov, float aspect, float farClip)
        {
            if (!IsServerInitialized || passenger == null || passenger.CurrentFlameCouch != this ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z) ||
                !float.IsFinite(rotation.x) || !float.IsFinite(rotation.y) || !float.IsFinite(rotation.z) || !float.IsFinite(rotation.w) ||
                !float.IsFinite(fov) || !float.IsFinite(aspect) || !float.IsFinite(farClip) ||
                (position - transform.position).sqrMagnitude > 10000f) return;
            m_ambushViews[passenger.OwnerId] = new AmbushView { Position = position,
                Planes = FlameCouchSpawnVisibility.Frustum(position, rotation.normalized, fov, aspect, farClip), Received = Time.unscaledTime };
        }

        private void ResetAmbushServer()
        {
            m_ambushEnemies.Clear(); m_ambushBirths.Clear(); m_ambushViews.Clear(); m_ambushStarted = false;
            m_nextThiefWave = m_nextCarWave = 0f; m_ambushSpawnSequence = AmbushTotalSpawned = 0;
            AmbushFastSpawned = 0;
        }

        private void BeginAmbushServer()
        {
            if (!IsServerInitialized || m_ambushStarted || !m_settings.EnableAmbush || m_route == null) return;
            m_ambushStarted = true; m_nextThiefWave = m_nextCarWave = Time.time;
        }

        private bool HiddenFromEveryPassenger(Bounds bounds)
        {
            // Include movement during camera-report and spawn-packet transit.
            bounds.Expand(2f + m_speed * .35f);
            bool hasPassenger = false;
            for (int i = 0; i < 4; i++)
            {
                var passenger = GetOccupant(i);
                if (passenger == null || passenger.Owner == null || !passenger.Owner.IsActive) continue;
                hasPassenger = true;
                if (!m_ambushViews.TryGetValue(passenger.OwnerId, out var view) || Time.unscaledTime - view.Received > .6f ||
                    FlameCouchSpawnVisibility.IsVisible(bounds, view.Position, view.Planes)) return false;
            }
            return hasPassenger;
        }

        private bool IsOffEveryRoad(Vector3 position, float radius)
        {
            Vector3 local = m_generator.WorldToMapLocal(position);
            float halfTile = m_generator.TileSize * .5f + radius + m_settings.AmbushRoadClearance;
            foreach (var road in m_generator.GeneratedRoads)
            {
                if (road == null) continue;
                Vector3 centre = m_generator.WorldToMapLocal(m_generator.GridToWorld(road.Coordinate));
                if (Mathf.Abs(local.x - centre.x) <= halfTile && Mathf.Abs(local.z - centre.z) <= halfTile) return false;
            }
            return true;
        }

        private bool TryGround(Vector3 candidate, out Vector3 ground)
        {
            ground = default;
            int count = Physics.RaycastNonAlloc(candidate + Vector3.up * 50f, Vector3.down, m_spawnGroundHits, 100f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == m_spawnGroundHits.Length) return false;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = m_spawnGroundHits[i];
                if (!FlameCouchSpawnVisibility.IsStaticWorld(hit.collider) || hit.normal.y < .7f || hit.distance >= nearest) continue;
                nearest = hit.distance; ground = hit.point;
            }
            return nearest < float.PositiveInfinity;
        }

        private bool TryFindAmbushPose(bool car, NetworkObject prefab, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            var agent = car ? null : prefab.GetComponent<NavMeshAgent>();
            if (!car && agent == null) return false;
            for (int attempt = 0; attempt < Mathf.Clamp(m_settings.AmbushSpawnAttempts, 4, 40); attempt++)
            {
                float lead = m_settings.AmbushForwardLead + m_speed * .8f;
                float along = Mathf.Clamp(m_distance + Random.Range(-lead, lead * 1.5f), m_route.JoinDistance, m_route.Length - 10f);
                m_route.Sample(along, out var candidate, out var forward);
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                float radius = car ? 3f : .6f;
                float offset = m_generator.TileSize * .5f + m_settings.AmbushRoadClearance + radius + Random.Range(1f, m_settings.AmbushSideSpread);
                candidate += right * (Random.value < .5f ? -offset : offset);
                if (!TryGround(candidate, out candidate)) continue;
                if (!car)
                {
                    var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask & DepotSafeZone.ThiefAreaMask };
                    if (!NavMesh.SamplePosition(candidate, out var nav, 2f, filter)) continue;
                    candidate = nav.position;
                    if (!NavMesh.SamplePosition(transform.position, out var destination, 10f, filter) ||
                        !NavMesh.CalculatePath(candidate, destination.position, filter, m_ambushPath) || m_ambushPath.status != NavMeshPathStatus.PathComplete) continue;
                }
                if (!IsOffEveryRoad(candidate, radius) || DepotSafeZone.Contains(candidate) ||
                    Vector3.Distance(candidate, transform.position) < m_settings.AmbushMinimumDistance) continue;
                Vector3 size = car ? new Vector3(7, 5, 10) : new Vector3(3, 5, 3);
                if (!HiddenFromEveryPassenger(new Bounds(candidate + Vector3.up * 1.5f, size))) continue;
                float clearance = car ? 1.4f : .35f;
                if (Physics.CheckCapsule(candidate + Vector3.up * (clearance + .15f), candidate + Vector3.up * (clearance + 1.6f),
                    clearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                Vector3 toward = Vector3.ProjectOnPlane(transform.position - candidate, Vector3.up);
                rotation = Quaternion.LookRotation(toward.sqrMagnitude > .01f ? toward : -forward, Vector3.up);
                if (car && Physics.CheckBox(candidate + Vector3.up * 1.6f, new Vector3(2f, 1.4f, 4.5f), rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                position = candidate + Vector3.up * (car ? .15f : 0f);
                return true;
            }
            return false;
        }

        private void SpawnAmbushEnemy(bool car)
        {
            NetworkObject prefab;
            if (car) prefab = m_settings.AmbushRogueCarPrefab;
            else
            {
                var choices = m_settings.AmbushThiefPrefabs;
                if (choices == null || choices.Length == 0) return;
                prefab = choices[m_ambushSpawnSequence++ % choices.Length];
            }
            if (prefab == null || prefab.GetComponent<FlameCouchAmbushMember>() == null ||
                (car && m_settings.AmbushRogueCarSettings == null) || !TryFindAmbushPose(car, prefab, out var position, out var rotation)) return;
            var enemy = Instantiate(prefab, position, rotation);
            enemy.GetComponent<FlameCouchAmbushMember>().PrepareEscapeSpawn();
            ServerManager.Spawn(enemy);
            if (car)
            {
                enemy.GetComponent<TrafficVehicleController>().InitialiseRogueServer(m_settings.AmbushRogueCarSettings, null, 0, NetworkObject);
                enemy.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            else
            {
                var navigator = enemy.GetComponent<ThiefNavigator>();
                navigator.ConfigureTacticalSlotServer(AmbushTotalSpawned, m_settings.AmbushThiefCount);
                navigator.SetEscapeAmbushServer(this);
            }
            m_ambushEnemies.Add(enemy); m_ambushBirths[enemy] = Time.time; AmbushTotalSpawned++;
            if (m_speed >= m_settings.MaximumSpeed * .7f) AmbushFastSpawned++;
        }

        private void UpdateAmbushServer()
        {
            if (!m_ambushStarted) return;
            if (OccupiedSeatCount == 0 || Phase == FlameCouchRidePhase.Arrived || CouchGuys.Networking.GameplaySessionController.IsServerGameOver)
            { ClearAmbushServer(); return; }
            int thieves = 0, cars = 0;
            for (int i = m_ambushEnemies.Count - 1; i >= 0; i--)
            {
                var enemy = m_ambushEnemies[i];
                if (enemy == null || !enemy.IsSpawned) { m_ambushBirths.Remove(enemy); m_ambushEnemies.RemoveAt(i); continue; }
                bool retired = Time.time - m_ambushBirths[enemy] > m_settings.AmbushEnemyLifetime ||
                    Vector3.Distance(enemy.transform.position, transform.position) > Mathf.Max(m_settings.AmbushRecycleDistance, m_settings.AmbushMinimumDistance + 30f);
                if (retired)
                {
                    var bounds = new Bounds(enemy.transform.position + Vector3.up * 1.5f, new Vector3(7, 6, 10));
                    // Retire only out of sight as well, rather than popping actors away.
                    if (HiddenFromEveryPassenger(bounds))
                    { ServerManager.Despawn(enemy, DespawnType.Destroy); m_ambushBirths.Remove(enemy); m_ambushEnemies.RemoveAt(i); continue; }
                }
                if (enemy.GetComponent<RogueCar>() != null) cars++; else thieves++;
            }
            if (Time.time >= m_nextThiefWave)
            {
                m_nextThiefWave = Time.time + Mathf.Max(.1f, m_settings.AmbushThiefInterval);
                for (int i = 0; i < Mathf.Min(Mathf.Clamp(m_settings.AmbushThievesPerWave, 1, 6), Mathf.Clamp(m_settings.AmbushThiefCount, 0, 24) - thieves); i++) SpawnAmbushEnemy(false);
            }
            if (Time.time >= m_nextCarWave)
            {
                m_nextCarWave = Time.time + Mathf.Max(.1f, m_settings.AmbushCarInterval);
                if (cars < Mathf.Clamp(m_settings.AmbushCarCount, 0, 12)) SpawnAmbushEnemy(true);
            }
        }

        private void ClearAmbushServer()
        {
            foreach (var enemy in m_ambushEnemies) if (enemy != null && enemy.IsSpawned) ServerManager.Despawn(enemy, DespawnType.Destroy);
            m_ambushEnemies.Clear(); m_ambushBirths.Clear();
            m_ambushStarted = false;
        }
    }
}
