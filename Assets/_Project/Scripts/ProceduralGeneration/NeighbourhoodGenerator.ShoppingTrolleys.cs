using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        [Header("Shopping Trolleys")]
        [Tooltip("Optional override. Uses Resources/ShoppingTrolleySpawnSettings when empty.")]
        [SerializeField] private ShoppingTrolleySpawnSettings m_shoppingTrolleySettings;
        // Deliberately not reset by Clear(): clearing or regenerating terrain is not a new session.
        private bool m_shoppingTrolleysSpawnedThisSession;
        private static object s_shoppingTrolleySession = new object();
        private object m_shoppingTrolleySession;
        private readonly List<Transform> m_spawnedShoppingTrolleys = new List<Transform>();
        public IReadOnlyList<Transform> SpawnedShoppingTrolleys => m_spawnedShoppingTrolleys;

        // The project disables domain and scene reload for Play Mode. Renew the token so a new
        // Play session can place its initial batch even when this generator instance survives.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShoppingTrolleySession() => s_shoppingTrolleySession = new object();

        private void SpawnSessionShoppingTrolleys()
        {
            if (!ReferenceEquals(m_shoppingTrolleySession, s_shoppingTrolleySession))
            {
                m_shoppingTrolleySession = s_shoppingTrolleySession;
                m_shoppingTrolleysSpawnedThisSession = false;
            }
            if (m_shoppingTrolleysSpawnedThisSession || CurrentRegionId != "suburbs" ||
                !LastValidationSucceeded) return;
            m_shoppingTrolleysSpawnedThisSession = true;
            // Multiplayer props are spawned exactly once by the server; clients receive saved network prefabs.
            if(Application.isPlaying && FishNet.Managing.NetworkManager.Instances.Count>0 && !FishNet.InstanceFinder.IsServerStarted)return;
            ShoppingTrolleySpawnSettings settings = m_shoppingTrolleySettings != null
                ? m_shoppingTrolleySettings
                : Resources.Load<ShoppingTrolleySpawnSettings>("ShoppingTrolleySpawnSettings");
            if (settings == null || settings.SpawnCount == 0) return;
            if (settings.Prefab == null)
            {
                Debug.LogWarning("Shopping trolley spawning has no prefab assigned.", this);
                return;
            }

            // Dedicated random stream: static environment placement is identical on peers sharing a map seed.
            var random = new System.Random(DeriveSeed(CurrentSeed, 0x37A51C29));
            var occupied = new List<OrientedFootprint>();
            Bounds localBounds = CalculateTrolleyPrefabBounds(settings.Prefab);
            var wheelContacts = new List<Vector3>();
            foreach (Transform part in settings.Prefab.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Wheel_", System.StringComparison.Ordinal))
                    wheelContacts.Add(settings.Prefab.transform.InverseTransformPoint(part.position));
            // Include off-centre art and every possible yaw in the clearance envelope.
            float radius = new Vector2(Mathf.Max(Mathf.Abs(localBounds.min.x), Mathf.Abs(localBounds.max.x)),
                Mathf.Max(Mathf.Abs(localBounds.min.z), Mathf.Abs(localBounds.max.z))).magnitude;
            radius = Mathf.Max(.25f, radius);
            Rect area = CalculatePlayableLocalBounds();
            if (area.width <= radius * 2f || area.height <= radius * 2f) return;
            Transform trolleyRoot = new GameObject("ShoppingTrolleys").transform;
            trolleyRoot.SetParent(m_propsRoot, false);
            Physics.SyncTransforms();
            int attempts = settings.SpawnCount * settings.AttemptsPerTrolley;
            for (int attempt = 0; attempt < attempts && occupied.Count < settings.SpawnCount; attempt++)
            {
                Vector3 local = new Vector3(
                    Mathf.Lerp(area.xMin + radius, area.xMax - radius, (float)random.NextDouble()), 0f,
                    Mathf.Lerp(area.yMin + radius, area.yMax - radius, (float)random.NextDouble()));
                Vector3 position = MapLocalToWorld(local);
                Quaternion rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var candidate = new OrientedFootprint(new Vector2(position.x, position.z),
                    Vector2.right, Vector2.up, Vector2.one * radius);
                if (!IsTrolleySiteClear(candidate, settings, occupied) ||
                    !TryGroundTrolley(position, rotation, localBounds, wheelContacts, settings, out position)) continue;
                GameObject instance = Instantiate(settings.Prefab, position, rotation, trolleyRoot);
                instance.name = $"ShoppingTrolley_{occupied.Count:00}";
                if(Application.isPlaying && FishNet.InstanceFinder.IsServerStarted && instance.TryGetComponent(out FishNet.Object.NetworkObject networkTrolley))
                    FishNet.InstanceFinder.ServerManager.Spawn(networkTrolley);
                occupied.Add(candidate);
                m_spawnedShoppingTrolleys.Add(instance.transform);
                GeneratedPropCount++;
            }
            if (occupied.Count < settings.SpawnCount)
                Debug.LogWarning($"Placed {occupied.Count}/{settings.SpawnCount} shopping trolleys. " +
                    "No additional sites met the configured clearances; no replacement attempts are scheduled.", this);
        }

        private bool IsTrolleySiteClear(OrientedFootprint candidate, ShoppingTrolleySpawnSettings settings,
            List<OrientedFootprint> occupied)
        {
            if (!CanPlaceRenderedFootprint(candidate) || !CanPlaceEnvironmentFootprint(candidate)) return false;
            foreach (OrientedFootprint house in m_placedHouseFootprints)
                if (FootprintsOverlap(candidate, house, settings.HouseClearance)) return false;
            // Use the pillow's full reserved footprint, rather than its centre or trigger volume.
            foreach (GeneratedParkRecord park in m_generatedParks)
            {
                if (park.Root == null || !park.Root.TryGetComponent<JumpingPillow>(out _)) continue;
                var metadata = park.Root.GetComponent<EnvironmentPlacementMetadata>();
                Vector2 size = metadata != null ? metadata.Footprint : new Vector2(12.312f, 9.234f);
                var pillow = new OrientedFootprint(new Vector2(park.Centre.x, park.Centre.z),
                    Vector2.right, Vector2.up, size * .5f + Vector2.one);
                if (FootprintsOverlap(candidate, pillow, settings.JumpingPillowClearance)) return false;
            }
            foreach (FountainSite fountain in m_fountainSites)
                if (FootprintsOverlap(candidate, fountain.Pad, settings.FountainClearance) ||
                    FootprintsOverlap(candidate, fountain.Approach, settings.FountainClearance)) return false;
            foreach (GridCoordinate road in m_roadCells)
                if (FootprintsOverlap(candidate, CreateCellFootprint(road,
                    m_sidewalkWidth + settings.RoadClearance), 0f)) return false;
            foreach (OrientedFootprint other in occupied)
                if (FootprintsOverlap(candidate, other, settings.TrolleySpacing)) return false;
            return true;
        }

        private bool TryGroundTrolley(Vector3 position, Quaternion rotation, Bounds bounds,
            List<Vector3> wheelContacts, ShoppingTrolleySpawnSettings settings, out Vector3 grounded)
        {
            grounded = position;
            float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            // Sample the footprint grid AND each actual axle position against the terrain mesh.
            for (int i = 0; i < 9 + wheelContacts.Count; i++)
            {
                Vector3 offset = i < 9 ? new Vector3(
                    Mathf.Lerp(bounds.min.x, bounds.max.x, (i % 3) * .5f), 0f,
                    Mathf.Lerp(bounds.min.z, bounds.max.z, (i / 3) * .5f)) : wheelContacts[i - 9];
                offset.y = 0f;
                Vector3 point = position + rotation * offset;
                if (!TrySampleGeneratedTerrain(point, out RaycastHit hit) || hit.normal.y < .985f) return false;
                minimum = Mathf.Min(minimum, hit.point.y);
                maximum = Mathf.Max(maximum, hit.point.y);
            }
            if (maximum - minimum > settings.MaximumGroundVariation) return false;
            grounded.y = maximum - bounds.min.y + .005f;
            return true;
        }

        private static Bounds CalculateTrolleyPrefabBounds(GameObject prefab)
        {
            bool first = true;
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 matrix = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int z = -1; z <= 1; z += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                {
                    Vector3 point = matrix.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3(x,y,z)));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }
    }
}
