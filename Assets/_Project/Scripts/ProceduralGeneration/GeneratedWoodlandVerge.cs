using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Instance saved Blender art; never creates meshes or per-blade GameObjects.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class GeneratedWoodlandVerge : MonoBehaviour
    {
        [SerializeField] private GameObject[] m_grassPrefabs;
        [SerializeField] private GameObject[] m_rockPrefabs;
        [SerializeField] private GameObject m_shrubPrefab;
        private sealed class Art
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Matrix4x4 LocalMatrix;
            public readonly Dictionary<Vector2Int, List<Matrix4x4>> Chunks = new Dictionary<Vector2Int, List<Matrix4x4>>();
        }
        private sealed class Batch
        {
            public Art Art;
            public Matrix4x4[] Matrices;
            public Bounds Bounds;
        }
        private readonly List<Art> m_art = new List<Art>();
        private readonly List<Batch> m_batches = new List<Batch>();
        private readonly List<Vector3> m_grassPositions = new List<Vector3>();
        private readonly Plane[] m_planes = new Plane[6];
        private float m_drawDistance;
        public int GrassCount { get; private set; }
        public int ShrubCount { get; private set; }
        public int RockCount { get; private set; }
        public int TriangleCount { get; private set; }
        public int LastSubmittedBatchCount { get; private set; }
        public int BatchCount => m_batches.Count;
        public IReadOnlyList<Vector3> GrassPositions => m_grassPositions;
        public WoodlandVergeMask Mask { get; private set; }

        public void Initialise(NeighbourhoodGenerator generator, WoodlandVergeSettings settings,
            WoodlandVergeMask mask, Matrix4x4 mapToWorld, Func<Vector3, float, bool> isClear)
        {
            Mask = mask;
            m_drawDistance = settings.DrawDistance;
            if (m_grassPrefabs == null || m_grassPrefabs.Length != 3 || m_rockPrefabs == null || m_rockPrefabs.Length == 0 || m_shrubPrefab == null)
                throw new InvalidOperationException("Woodland verge requires saved grass, rock and shrub prefabs.");
            var grasses = new List<Art>();
            foreach (var prefab in m_grassPrefabs) grasses.Add(AddArt(prefab, true));
            var rocks = new List<Art>();
            foreach (var prefab in m_rockPrefabs) rocks.Add(AddArt(prefab, false));
            Art shrub = AddArt(m_shrubPrefab, false);
            var occupied = new HashSet<Vector2Int>();
            var random = new System.Random(unchecked(generator.CurrentSeed ^ 0x3651472));
            Rect bounds = mask.LocalScatterBounds;
            int attempts = settings.MaximumClusters * 14;
            for (int i = 0; i < attempts && GrassCount < settings.MaximumClusters; i++)
            {
                Vector3 local = new Vector3(Mathf.Lerp(bounds.xMin, bounds.xMax, (float)random.NextDouble()),
                    0f, Mathf.Lerp(bounds.yMin, bounds.yMax, (float)random.NextDouble()));
                Vector3 world = mapToWorld.MultiplyPoint3x4(local);
                float density = mask.Sample(world);
                if (density < 0.08f) continue;
                float patch = Mathf.PerlinNoise(local.x * 0.18f + generator.CurrentSeed % 997, local.z * 0.18f);
                float rearDensity = mask.IsRearWoodland(world) ? settings.RearDensityMultiplier : 1f;
                if (random.NextDouble() > density * settings.ClusterDensity * rearDensity * Mathf.Lerp(0.3f, 1.45f, patch)) continue;
                var cell = new Vector2Int(Mathf.FloorToInt(local.x / 0.7f), Mathf.FloorToInt(local.z / 0.7f));
                float clearance = Mathf.Max(1f, settings.ClusterWidth * settings.ClusterScale.y * 0.8f);
                if (!occupied.Add(cell) || !isClear(world, clearance)) continue;
                world.y = generator.SampleTerrainHeight(world);
                Vector3 normal = SurfaceNormal(generator, world);
                if (Vector3.Angle(normal, Vector3.up) > 38f) continue;
                Quaternion rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), 0.65f)
                    * Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                Vector2 range = settings.ClusterScale;
                float size = Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
                // Feather with both height and density, rather than ending at a hard line.
                Vector3 scale = new Vector3(size * settings.ClusterWidth, size * Mathf.Lerp(0.45f, 1.25f, density) *
                    Mathf.Lerp(0.75f, 1.15f, (float)random.NextDouble()), size * settings.ClusterWidth);
                Add(grasses[random.Next(grasses.Count)], world, rotation, scale);
                m_grassPositions.Add(world);
                GrassCount++;
                if (density < 0.45f || !isClear(world, 2.2f)) continue;
                double decoration = random.NextDouble();
                if (decoration < 0.005 && RockCount < settings.MaximumRocks)
                {
                    Add(rocks[random.Next(rocks.Count)], world - Vector3.up * 0.08f, rotation,
                        Vector3.one * Mathf.Lerp(0.75f, 1.4f, (float)random.NextDouble()));
                    RockCount++;
                }
                else if (decoration < 0.024 && ShrubCount < settings.MaximumShrubs)
                {
                    Add(shrub, world, rotation, Vector3.one * Mathf.Lerp(0.5f, 1.1f, (float)random.NextDouble()));
                    ShrubCount++;
                }
            }
            foreach (Art art in m_art)
            {
                int triangles = 0;
                for (int s = 0; s < art.Mesh.subMeshCount; s++) triangles += (int)art.Mesh.GetIndexCount(s) / 3;
                foreach (var chunk in art.Chunks.Values)
                {
                    for (int start = 0; start < chunk.Count; start += 1023)
                    {
                        int count = Mathf.Min(1023, chunk.Count - start);
                        var matrices = new Matrix4x4[count];
                        var batchBounds = new Bounds(chunk[start].MultiplyPoint3x4(art.Mesh.bounds.center), Vector3.zero);
                        for (int k = 0; k < count; k++)
                        {
                            Matrix4x4 matrix = matrices[k] = chunk[start + k];
                            Bounds meshBounds = art.Mesh.bounds;
                            for (int corner = 0; corner < 8; corner++)
                                batchBounds.Encapsulate(matrix.MultiplyPoint3x4(meshBounds.center + Vector3.Scale(meshBounds.extents,
                                    new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1))));
                        }
                        batchBounds.Expand(0.6f); // Wind displacement as well as static geometry.
                        m_batches.Add(new Batch { Art = art, Matrices = matrices, Bounds = batchBounds });
                        TriangleCount += triangles * count;
                    }
                }
                art.Chunks.Clear();
            }

            Art AddArt(GameObject prefab, bool grass)
            {
                var filter = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
                var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
                if (filter == null || filter.sharedMesh == null || renderer == null)
                    throw new InvalidOperationException("Invalid saved verge art: " + prefab);
                var materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    materials[m] = new Material(materials[m]) { enableInstancing = true };
                    if (!grass) continue;
                    materials[m].SetColor("_BaseColor", settings.GrassBase);
                    materials[m].SetColor("_TipColor", Color.Lerp(settings.GrassBase, settings.GrassTips,
                        grasses.Count == 0 ? 0.5f : grasses.Count == 1 ? 0.85f : 1f));
                    materials[m].SetFloat("_WindEnabled", 1f);
                    materials[m].SetFloat("_WindStrength", settings.WindStrength);
                    materials[m].SetFloat("_WindSpeed", settings.WindSpeed);
                    materials[m].SetFloat("_DrawDistance", settings.DrawDistance);
                    materials[m].SetFloat("_FadeHeight", 1.8f);
                }
                var art = new Art { Mesh = filter.sharedMesh, Materials = materials,
                    LocalMatrix = Matrix4x4.Scale(prefab.transform.localScale) *
                        prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix };
                m_art.Add(art);
                return art;
            }
            void Add(Art art, Vector3 world, Quaternion rotation, Vector3 scale)
            {
                var key = new Vector2Int(Mathf.FloorToInt(world.x / 24f), Mathf.FloorToInt(world.z / 24f));
                if (!art.Chunks.TryGetValue(key, out var matrices))
                    art.Chunks.Add(key, matrices = new List<Matrix4x4>());
                matrices.Add(Matrix4x4.TRS(world, rotation, scale) * art.LocalMatrix);
            }
        }
        private static Vector3 SurfaceNormal(NeighbourhoodGenerator generator, Vector3 world)
        {
            const float d = 0.5f;
            float x = generator.SampleTerrainHeight(world + Vector3.right * d) - generator.SampleTerrainHeight(world - Vector3.right * d);
            float z = generator.SampleTerrainHeight(world + Vector3.forward * d) - generator.SampleTerrainHeight(world - Vector3.forward * d);
            return new Vector3(-x, d * 2f, -z).normalized;
        }
        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Render;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;
        private void Render(ScriptableRenderContext context, Camera camera) => Submit(camera);
        public void Submit(Camera camera)
        {
            LastSubmittedBatchCount = 0;
            if (camera.cameraType == CameraType.Preview) return;
            GeometryUtility.CalculateFrustumPlanes(camera, m_planes);
            foreach (Batch batch in m_batches)
            {
                if (batch.Bounds.SqrDistance(camera.transform.position) > m_drawDistance * m_drawDistance ||
                    !GeometryUtility.TestPlanesAABB(m_planes, batch.Bounds)) continue;
                LastSubmittedBatchCount++;
                for (int submesh = 0; submesh < batch.Art.Mesh.subMeshCount; submesh++)
                {
                    var material = batch.Art.Materials[Mathf.Min(submesh, batch.Art.Materials.Length - 1)];
                    if (SystemInfo.supportsInstancing)
                        Graphics.DrawMeshInstanced(batch.Art.Mesh, submesh, material, batch.Matrices,
                            batch.Matrices.Length, null, ShadowCastingMode.Off, true, gameObject.layer, camera, LightProbeUsage.Off);
                    else foreach (var matrix in batch.Matrices)
                        Graphics.DrawMesh(batch.Art.Mesh, matrix, material, gameObject.layer, camera, submesh,
                            null, ShadowCastingMode.Off, true, null, LightProbeUsage.Off);
                }
            }
        }
        private void OnDestroy()
        {
            foreach (Art art in m_art)
                foreach (Material material in art.Materials)
                    if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }
    }
}
