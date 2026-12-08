using System.Collections.Generic;
using CouchGuys.Gameplay.Gnomes;
using FishNet;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        [Header("Garden Gnomes")]
        [Tooltip("Optional override. Defaults to Resources/GardenGnomeSettings; suburbs only.")]
        [SerializeField] private GardenGnomeSettings m_gardenGnomeSettings;
        private readonly List<GardenGnome> m_gardenGnomes = new List<GardenGnome>();
        public IReadOnlyList<GardenGnome> SpawnedGardenGnomes => m_gardenGnomes;

        private void SpawnGardenGnomes()
        {
            if (!Application.isPlaying || !LastValidationSucceeded || CurrentRegionId != "suburbs" ||
                m_gardenGnomes.Count > 0 ||
                GetComponent<CouchGuys.UI.MainMenuEnvironment>() != null ||
                (NetworkManager.Instances.Count > 0 && !InstanceFinder.IsServerStarted)) return;
            var settings = m_gardenGnomeSettings != null ? m_gardenGnomeSettings :
                Resources.Load<GardenGnomeSettings>(GardenGnomeSettings.ResourcesPath);
            if (settings == null || settings.Prefab == null || settings.MaximumCount == 0 || settings.HouseSpawnChance == 0f) return;
            var random = new System.Random(DeriveSeed(CurrentSeed, 0x4A13C792));
            var houses = new List<OrientedFootprint>(m_placedHouseFootprints);
            Shuffle(houses, random);
            var occupied = new List<OrientedFootprint>();
            Bounds bounds = CalculateTrolleyPrefabBounds(settings.Prefab.gameObject);
            Physics.SyncTransforms();
            foreach (OrientedFootprint house in houses)
            {
                if (random.NextDouble() >= settings.HouseSpawnChance) continue;
                int count = random.Next(1, settings.MaximumPerHouse + 1);
                for (int i = 0; i < count && m_gardenGnomes.Count < settings.MaximumCount; i++)
                for (int attempt = 0; attempt < settings.PlacementAttempts; attempt++)
                {
                    float scale = Mathf.Lerp(settings.ScaleRange.x, settings.ScaleRange.y, (float)random.NextDouble());
                    float radius = new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x)),
                        Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z))).magnitude * scale;
                    float distance = Mathf.Lerp(settings.HouseDistance.x, settings.HouseDistance.y, (float)random.NextDouble()) + radius;
                    int side = random.Next(4);
                    Vector2 along = side < 2 ? house.Forward : house.Right;
                    Vector2 away = (side < 2 ? house.Right : house.Forward) * (side % 2 == 0 ? 1f : -1f);
                    float halfAcross = side < 2 ? house.HalfSize.x : house.HalfSize.y;
                    float halfAlong = side < 2 ? house.HalfSize.y : house.HalfSize.x;
                    Vector2 point = house.Centre + away * (halfAcross + distance) + along *
                        Mathf.Lerp(-halfAlong, halfAlong, (float)random.NextDouble());
                    var site = new OrientedFootprint(point, Vector2.right, Vector2.up, Vector2.one * radius);
                    if (!CanPlaceRenderedFootprint(site) || !CanPlaceEnvironmentFootprint(site)) continue;
                    bool blocked = false;
                    foreach (var other in occupied) if (FootprintsOverlap(site, other, settings.Spacing)) { blocked = true; break; }
                    if (blocked || point.x < PlayableWorldBounds.min.x + radius || point.x > PlayableWorldBounds.max.x - radius ||
                        point.y < PlayableWorldBounds.min.z + radius || point.y > PlayableWorldBounds.max.z - radius) continue;
                    Vector3 position = new Vector3(point.x, transform.position.y, point.y);
                    if (!TryGroundGnome(position, radius, settings, out float height)) continue;
                    position.y = height - bounds.min.y * scale + .002f;
                    Vector3 size = bounds.size * scale;
                    foreach (Collider collider in Physics.OverlapBox(position + Vector3.up * size.y * .5f,
                                 new Vector3(radius, Mathf.Max(.01f, size.y*.5f-.02f), radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (collider.GetComponentInParent<GeneratedTerrainMesh>() != null || collider.bounds.max.y <= height + .025f) continue;
                        blocked = true; break;
                    }
                    if (blocked) continue;
                    var gnome = Instantiate(settings.Prefab, position, Quaternion.Euler(0f, (float)random.NextDouble()*360f, 0f));
                    gnome.transform.localScale *= scale;
                    gnome.SetGenerator(this);
                    SceneManager.MoveGameObjectToScene(gnome.gameObject, gameObject.scene);
                    if (NetworkManager.Instances.Count > 0 && InstanceFinder.IsServerStarted) InstanceFinder.ServerManager.Spawn(gnome.SpawnObject);
                    else gnome.transform.SetParent(m_propsRoot, true);
                    m_gardenGnomes.Add(gnome); occupied.Add(site); GeneratedPropCount++;
                    break;
                }
                if (m_gardenGnomes.Count >= settings.MaximumCount) break;
            }
        }

        private bool TryGroundGnome(Vector3 position, float radius, GardenGnomeSettings settings, out float height)
        {
            height = float.NegativeInfinity;
            float minimum = float.PositiveInfinity;
            for (int i = 0; i < 5; i++)
            {
                Vector3 point = position + (i == 4 ? Vector3.zero : new Vector3(i%2 == 0 ? -radius : radius, 0f, i/2 == 0 ? -radius : radius));
                if (!TrySampleGeneratedTerrain(point, out RaycastHit hit) || Vector3.Angle(hit.normal, Vector3.up) > settings.MaximumSlope) return false;
                height = Mathf.Max(height, hit.point.y); minimum = Mathf.Min(minimum, hit.point.y);
            }
            return height - minimum <= settings.MaximumGroundVariation;
        }

        private void ClearGardenGnomes()
        {
            ClearAngryGnomes();
            foreach (var gnome in m_gardenGnomes)
            {
                if (gnome == null) continue;
                if (gnome.SpawnObject != null && gnome.SpawnObject.IsSpawned)
                {
                    if (gnome.IsServerInitialized) gnome.NetworkManager.ServerManager.Despawn(gnome.NetworkObject);
                }
                else if (Application.isPlaying) Destroy(gnome.gameObject);
                else DestroyImmediate(gnome.gameObject);
            }
            m_gardenGnomes.Clear();
        }
    }
}
