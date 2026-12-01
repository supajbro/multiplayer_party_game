using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.ProceduralGeneration;
using FishNet;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Balloon
{
    [DisallowMultipleComponent]
    public sealed class BalloonBuddySpawner : MonoBehaviour
    {
        [SerializeField] private BalloonBuddySettings m_settings;
        private NeighbourhoodGenerator m_generator;
        private readonly List<NetworkObject> m_active = new();
        private float m_nextSpawnAt = float.PositiveInfinity;
        private bool m_scheduled;
        public int ActiveCount => m_active.Count;
        public float NextSpawnAt => m_nextSpawnAt;
        private bool ServerStarted => FishNet.Managing.NetworkManager.Instances.Count > 0 && InstanceFinder.IsServerStarted;

        private void Awake() => m_generator = GetComponentInParent<NeighbourhoodGenerator>();
        private void OnEnable()
        {
            if (m_generator == null) return;
            m_generator.RegionClearing += ClearRegion;
            m_generator.RegionGenerated += OnRegionGenerated;
        }
        private void OnDisable()
        {
            if (m_generator != null)
            {
                m_generator.RegionClearing -= ClearRegion;
                m_generator.RegionGenerated -= OnRegionGenerated;
            }
            ClearRegion(m_generator);
        }
        private void OnRegionGenerated(NeighbourhoodGenerator generator) => ResetSchedule();
        private void ResetSchedule() { m_scheduled = false; m_nextSpawnAt = float.PositiveInfinity; }

        private void ClearRegion(NeighbourhoodGenerator generator)
        {
            if (ServerStarted)
                foreach (NetworkObject buddy in m_active)
                    if (buddy != null && buddy.IsSpawned) InstanceFinder.ServerManager.Despawn(buddy);
            m_active.Clear();
            ResetSchedule();
        }

        private void Update()
        {
            if (!ServerStarted || m_generator == null || !m_generator.IsGenerationReady ||
                m_generator.CurrentRegionId != "suburbs" || m_settings == null ||
                !m_settings.SpawningEnabled || m_settings.CharacterPrefab == null)
            {
                ResetSchedule();
                return;
            }
            m_active.RemoveAll(n => n == null || !n.IsSpawned);
            if (!m_scheduled)
            {
                m_nextSpawnAt = Time.time + m_settings.RollInterval();
                m_scheduled = true;
            }
            if (Time.time < m_nextSpawnAt) return;
            if (m_active.Count >= Mathf.Max(1, m_settings.MaximumActive)) return;
            if (!TryFindPosition(out Vector3 position))
            {
                m_nextSpawnAt = Time.time + Mathf.Max(1f, m_settings.RetrySeconds);
                return;
            }
            NetworkObject buddy = Instantiate(m_settings.CharacterPrefab, position,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            SceneManager.MoveGameObjectToScene(buddy.gameObject, m_generator.gameObject.scene);
            InstanceFinder.ServerManager.Spawn(buddy);
            m_active.Add(buddy);
            m_nextSpawnAt = Time.time + m_settings.RollInterval();
        }

        // Uniform sampling along the perimeter, then a random inward offset.
        public static Vector3 SampleEdge(Bounds bounds, float inset, float band, float perimeterRoll, float depthRoll)
        {
            float maximumInset = Mathf.Max(0f, Mathf.Min(bounds.extents.x, bounds.extents.z) - 1f);
            float distance = Mathf.Clamp(Mathf.Max(2f, inset) + Mathf.Clamp01(depthRoll) * Mathf.Max(0f, band), 0f, maximumInset);
            float minX = bounds.min.x + distance, maxX = bounds.max.x - distance;
            float minZ = bounds.min.z + distance, maxZ = bounds.max.z - distance;
            float width = maxX - minX, depth = maxZ - minZ;
            float t = Mathf.Clamp01(perimeterRoll) * 2f * (width + depth);
            if (t < width) return new Vector3(minX + t, bounds.center.y, minZ);
            t -= width;
            if (t < depth) return new Vector3(maxX, bounds.center.y, minZ + t);
            t -= depth;
            if (t < width) return new Vector3(maxX - t, bounds.center.y, maxZ);
            t -= width;
            return new Vector3(minX, bounds.center.y, maxZ - t);
        }

        private bool TryFindPosition(out Vector3 position)
        {
            Bounds bounds = m_generator.PlayableWorldBounds;
            position = default;
            if (bounds.size.x < 6f || bounds.size.z < 6f) return false;
            var players = FindObjectsByType<NetworkPlayerOwnership>(FindObjectsSortMode.None);
            for (int attempt = 0; attempt < Mathf.Clamp(m_settings.PositionAttempts, 1, 128); attempt++)
            {
                Vector3 candidate = SampleEdge(bounds, m_settings.EdgeInset, m_settings.EdgeBandWidth,
                    Random.value, Random.value);
                if (m_generator.GetProgressionZone(candidate) == SuburbZone.Start) continue;
                float expectedHeight = m_generator.SampleTerrainHeight(candidate);
                if (!Physics.Raycast(new Vector3(candidate.x, expectedHeight + 4f, candidate.z), Vector3.down,
                        out RaycastHit ground, 8f, ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < .85f ||
                    Mathf.Abs(ground.point.y - expectedHeight) > .5f) continue;
                candidate = ground.point + Vector3.up * .025f;
                // Full dancing silhouette fits within this vertical capsule.
                if (Physics.CheckCapsule(candidate + Vector3.up * 1.10f,
                        candidate + Vector3.up * 1.65f, 1.05f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool nearPlayer = false;
                foreach (var player in players)
                {
                    if (player.IsServerInitialized && (player.transform.position - candidate).sqrMagnitude <
                        m_settings.MinimumPlayerDistance * m_settings.MinimumPlayerDistance) { nearPlayer = true; break; }
                }
                if (nearPlayer) continue;
                position = candidate;
                return true;
            }
            return false;
        }
    }
}
