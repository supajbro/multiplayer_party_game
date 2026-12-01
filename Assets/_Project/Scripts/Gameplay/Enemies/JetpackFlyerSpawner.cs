using System.Collections.Generic;
using CouchGuys.ProceduralGeneration;
using FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Enemies
{
    [DisallowMultipleComponent]
    public sealed class JetpackFlyerSpawner : MonoBehaviour
    {
        [SerializeField] private JetpackFlyerSettings m_settings;
        private NeighbourhoodGenerator m_generator;
        private readonly List<JetpackFlyerController> m_active = new();
        private float m_nextSpawn;
        private bool m_ready;
        private void Awake()
        {
            m_generator = GetComponent<NeighbourhoodGenerator>();
            m_settings ??= Resources.Load<JetpackFlyerSettings>(JetpackFlyerSettings.ResourcesPath);
        }
        private void OnEnable()
        {
            if (m_generator == null) return;
            m_generator.RegionClearing += ClearRegion;
            m_generator.RegionGenerated += ResetRegion;
        }
        private void OnDisable()
        {
            if (m_generator != null)
            {
                m_generator.RegionClearing -= ClearRegion;
                m_generator.RegionGenerated -= ResetRegion;
            }
            ClearRegion(m_generator);
        }
        private void ResetRegion(NeighbourhoodGenerator generator) { ClearRegion(generator); }
        private void Update()
        {
            if (!InstanceFinder.IsServerStarted) { m_ready = false; return; }
            if (m_settings == null || !m_settings.Enabled || m_generator == null ||
                !m_generator.IsGenerationReady || m_generator.CurrentRegionId != m_settings.RegionId)
            {
                if (m_ready) ClearRegion(m_generator);
                return;
            }
            if (!m_ready) { m_ready = true; m_nextSpawn = Time.time + m_settings.InitialDelay; }
            if (Time.time < m_nextSpawn) return;
            m_nextSpawn = Time.time + m_settings.SpawnInterval;
            m_active.RemoveAll(npc => npc == null || !npc.IsSpawned);
            int flying = 0;
            foreach (var npc in m_active) if (npc.IsFlying) flying++;
            if (flying >= m_settings.MaximumFlying || m_active.Count >= m_settings.MaximumBodies ||
                Random.value >= m_settings.SpawnChance) return;
            TrySpawnServer();
        }
        public JetpackFlyerController TrySpawnServer()
        {
            if (!InstanceFinder.IsServerStarted || m_settings == null || !m_settings.Enabled ||
                m_settings.Prefab == null || m_generator == null || !m_generator.IsGenerationReady ||
                m_generator.CurrentRegionId != m_settings.RegionId) return null;
            Bounds bounds = m_generator.PlayableWorldBounds;
            if (bounds.size.x < 2f || bounds.size.z < 2f) return null;
            for (int i = 0; i < m_settings.SpawnAttempts; i++)
            {
                if (!TrySampleAirPosition(bounds, m_settings, out Vector3 point) ||
                    Physics.CheckSphere(point + Vector3.up, m_settings.ClearanceRadius,
                        m_settings.EnvironmentMask, QueryTriggerInteraction.Ignore)) continue;
                var instance = Instantiate(m_settings.Prefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                SceneManager.MoveGameObjectToScene(instance.gameObject, gameObject.scene);
                var controller = instance.GetComponent<JetpackFlyerController>();
                controller.ConfigureServer(m_settings, bounds);
                InstanceFinder.ServerManager.Spawn(instance);
                m_active.Add(controller);
                return controller;
            }
            return null;
        }
        internal static bool TrySampleAirPosition(Bounds bounds, JetpackFlyerSettings settings, out Vector3 point)
        {
            float insetX = Mathf.Min(settings.BoundaryInset, bounds.extents.x * .4f);
            float insetZ = Mathf.Min(settings.BoundaryInset, bounds.extents.z * .4f);
            point = new Vector3(Random.Range(bounds.min.x + insetX, bounds.max.x - insetX),
                bounds.max.y + settings.GroundProbeHeight, Random.Range(bounds.min.z + insetZ, bounds.max.z - insetZ));
            if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, settings.GroundProbeDistance,
                settings.EnvironmentMask, QueryTriggerInteraction.Ignore)) return false;
            point.y = hit.point.y + settings.Altitude;
            return true;
        }
        private void ClearRegion(NeighbourhoodGenerator generator)
        {
            foreach (var npc in m_active)
                if (npc != null && npc.IsSpawned && InstanceFinder.IsServerStarted)
                    InstanceFinder.ServerManager.Despawn(npc.NetworkObject);
            m_active.Clear();m_ready = false;
        }
    }
}
