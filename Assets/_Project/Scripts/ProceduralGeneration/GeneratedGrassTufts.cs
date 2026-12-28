using System.Collections.Generic;
using UnityEngine;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEngine.Rendering;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Renders saved grass art without rebuilding meshes or creating per-cluster objects.</summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [DefaultExecutionOrder(200)] // Sample the animated hover rings after RobotHoverVFX.
    public sealed class GeneratedGrassTufts : MonoBehaviour
    {
        [Tooltip("Saved cluster prefab supplies editable mesh, material and art scale.")]
        [SerializeField] private GameObject m_clusterPrefab;
        [SerializeField] private int m_tuftCount;
        [SerializeField] private int m_rejectedCandidateCount;

        public int TuftCount => m_tuftCount;
        public int RejectedCandidateCount => m_rejectedCandidateCount;
        public GameObject ClusterPrefab => m_clusterPrefab;
        private sealed class Batch { public Matrix4x4[] Matrices; public Bounds Bounds; public bool Exterior; }
        private readonly List<Batch> m_batches = new List<Batch>();
        private readonly Plane[] m_planes = new Plane[6];
        private Mesh m_mesh, m_meadow, m_distance, m_horizon;
        private Material m_material;
        private float m_drawDistance;
        private Material m_exterior, m_midMaterial, m_farMaterial;
        private readonly Matrix4x4[] m_visible = new Matrix4x4[1023];
        private Vector4 m_nearBand, m_midBand, m_farBand;
        private float m_roughDistance, m_recovery;
        // The base layer retains its original cluster budget. The near layer is culled separately.
        public int ExteriorTriangleCount => m_meadow == null ? 0 : (int)m_meadow.GetIndexCount(0) / 3 * ExteriorCount;
        public int ExteriorCount { get; private set; }
        public int BatchCount => m_batches.Count;
        public int LastSubmittedBatchCount { get; private set; }
        public int TriangleCount => m_mesh != null ? m_mesh.triangles.Length / 3 * m_tuftCount : 0;

        public void Initialise(Dictionary<Vector2Int, List<Matrix4x4>> chunks, int rejected,
            SuburbsGrassSettings settings, Dictionary<Vector2Int, List<Matrix4x4>> exterior = null)
        {
            m_rejectedCandidateCount = rejected;
            m_drawDistance = settings.GrassTuftDrawDistance;
            var filter = m_clusterPrefab != null ? m_clusterPrefab.GetComponentInChildren<MeshFilter>() : null;
            var renderer = m_clusterPrefab != null ? m_clusterPrefab.GetComponentInChildren<MeshRenderer>() : null;
            if (filter == null || renderer == null || filter.sharedMesh == null || renderer.sharedMaterial == null)
                throw new System.InvalidOperationException("Grass field requires a saved cluster mesh and material.");
            m_mesh = filter.sharedMesh;
            m_material = new Material(renderer.sharedMaterial) { enableInstancing = true };
            m_material.SetColor("_BaseColor", settings.DarkStripeColour);
            m_material.SetColor("_TipColor", settings.LightStripeColour);
            m_material.SetFloat("_WindEnabled", settings.WindEnabled ? 1 : 0);
            m_material.SetFloat("_WindStrength", settings.WindStrength);
            m_material.SetFloat("_WindSpeed", settings.WindSpeed);
            m_material.SetFloat("_DrawDistance", m_drawDistance);
            Matrix4x4 art = m_clusterPrefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            art = Matrix4x4.Scale(m_clusterPrefab.transform.localScale) * art;
            AddBatches(chunks, art, false);
            if (exterior == null) return;
            m_roughDistance = settings.RoughDistance;
            m_recovery = settings.RecoverySeconds;
            m_hoverRadius = settings.HoverRadius;
            m_hoverStrength = settings.HoverStrength;
            m_meadow = settings.MeadowBlades;
            m_distance = settings.MeadowDistance;
            m_horizon = settings.MeadowHorizon != null ? settings.MeadowHorizon : m_distance;
            m_exterior = new Material(m_material);
            m_exterior.SetFloat("_Meadow", 1);
            m_exterior.SetColor("_BaseColor", settings.RootTint);
            m_exterior.SetColor("_TipColor", settings.TipTint);
            m_exterior.SetFloat("_DrawDistance", m_roughDistance);
            m_exterior.SetFloat("_FadeHeight", 0f);
            m_exterior.SetFloat("_WindStrength", settings.WindStrength * 1.8f);
            // Each band fades in over xy and out over zw. Keep shorter custom ranges valid.
            float scale = Mathf.Min(1f, m_roughDistance / 65f);
            m_nearBand = new Vector4(-2, -1, 12 * scale, 18 * scale);
            m_midBand = new Vector4(m_nearBand.z, m_nearBand.w, 29 * scale, 41 * scale);
            m_farBand = new Vector4(m_midBand.z, m_midBand.w, m_roughDistance - 20 * scale, m_roughDistance);
            m_exterior.SetVector("_GrassBand", m_nearBand);
            m_midMaterial = new Material(m_exterior);
            m_midMaterial.SetVector("_GrassBand", m_midBand);
            m_farMaterial = new Material(m_exterior);
            m_farMaterial.SetVector("_GrassBand", m_farBand);
            AddBatches(exterior, Matrix4x4.identity, true);
        }

        private void AddBatches(Dictionary<Vector2Int, List<Matrix4x4>> chunks, Matrix4x4 art, bool exterior)
        {
            foreach (var chunk in chunks.Values)
                for (int start = 0; start < chunk.Count; start += 1023)
                {
                    var matrices = new Matrix4x4[Mathf.Min(1023, chunk.Count - start)];
                    var bounds = new Bounds(chunk[start].GetColumn(3), Vector3.one);
                    for (int i = 0; i < matrices.Length; i++)
                    {
                        matrices[i] = chunk[start + i] * art;
                        bounds.Encapsulate((Vector3)matrices[i].GetColumn(3));
                    }
                    bounds.Expand(exterior ? 3f : 2f);
                    m_batches.Add(new Batch { Matrices = matrices, Bounds = bounds, Exterior = exterior });
                    if (exterior) ExteriorCount += matrices.Length;
                    else m_tuftCount += matrices.Length;
                }
        }
        // Eight swept segments per vehicle. History is local cosmetic state only.
        private sealed class Track
        {
            public readonly Vector3[] Points = new Vector3[8];
            public int Count;
            public float LastSample;
            public float Radius;
        }
        private readonly Dictionary<Transform, Track> m_tracks = new();
        private readonly List<Transform> m_removed = new();
        // Reserve one segment per crew member in addition to the 32 vehicle segments.
        private const int CrewSize = 4;
        private readonly Vector4[] m_starts = new Vector4[32 + CrewSize], m_ends = new Vector4[32 + CrewSize];
        private readonly (PlayerHealth Player, Vector3 Ring, Vector3 Tail)[] m_hover = new (PlayerHealth, Vector3, Vector3)[CrewSize];
        private int m_hoverCount;
        private float m_hoverRadius, m_hoverStrength;
        private static readonly int HoverCount = Shader.PropertyToID("_HoverCount");
        private MaterialPropertyBlock m_wake;
        private static readonly int Starts = Shader.PropertyToID("_WakeStarts");
        private static readonly int Ends = Shader.PropertyToID("_WakeEnds");
        private static readonly int Count = Shader.PropertyToID("_WakeCount");

        private void LateUpdate()
        {
            if (!Application.isPlaying || m_exterior == null) return;
            UpdateHover();
            foreach (var board in MagneticHoverboardController.ActiveBoards)
                if (board != null && !board.IsDestroyed) Record(board.transform, 1.45f);
            foreach (var truck in TruckController.ActiveTrucks)
                if (truck != null && !truck.IsDestroyed) Record(truck.transform, 1.85f);
            foreach (var entry in m_tracks)
                if (entry.Key == null || !entry.Key.gameObject.activeInHierarchy ||
                    Time.time - entry.Value.LastSample > m_recovery) m_removed.Add(entry.Key);
            foreach (var key in m_removed) m_tracks.Remove(key);
            m_removed.Clear();
        }

        private void UpdateHover()
        {
            int previousCount = m_hoverCount;
            m_hoverCount = 0;
            if (m_hoverStrength <= 0f) return;
            var players = PlayerHealth.Instances;
            float follow = 1f - Mathf.Exp(-Time.deltaTime * 8f);
            for (int i = 0; i < players.Count && m_hoverCount < CrewSize; i++)
            {
                var player = players[i];
                if (player == null || !player.isActiveAndEnabled || !player.IsSpawned ||
                    !player.IsAlive || player.IsKnockedDown || player.IsReturningToRing ||
                    !player.TryGetComponent(out RobotHoverVFX hover) || !hover.isActiveAndEnabled ||
                    (player.TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted)) continue;

                Vector3 ring = hover.RingWorldPosition;
                var previous = m_hover[m_hoverCount];
                // Let the displaced grass catch up briefly. Never join different players or teleports.
                Vector3 tail = previousCount > m_hoverCount && previous.Player == player &&
                    (previous.Ring - ring).sqrMagnitude < 9f
                    ? Vector3.Lerp(previous.Tail, ring, follow) : ring;
                m_hover[m_hoverCount++] = (player, ring, tail);
            }
        }

        private void Record(Transform source, float radius)
        {
            if (!m_tracks.TryGetValue(source, out var track))
                m_tracks.Add(source, track = new Track { Radius = radius });
            if (track.Count > 0 && Time.time - track.LastSample < m_recovery / 8f) return;
            if (track.Count > 0 && (source.position - track.Points[0]).sqrMagnitude > 144f)
                track.Count = 0;
            track.Count = Mathf.Min(8, track.Count + 1);
            for (int i = track.Count - 1; i > 0; i--) track.Points[i] = track.Points[i - 1];
            track.Points[0] = source.position;
            track.LastSample = Time.time;
        }

        private MaterialPropertyBlock WakeFor(Bounds bounds)
        {
            int n = 0;
            for (int i = 0; i < m_hoverCount; i++)
            {
                var (_, ring, tail) = m_hover[i];
                float range = m_hoverRadius + (ring - tail).magnitude;
                if (bounds.SqrDistance(ring) > range * range) continue;
                m_starts[n] = new Vector4(tail.x, tail.y, tail.z, m_hoverRadius);
                m_ends[n++] = new Vector4(ring.x, ring.y, ring.z, m_hoverStrength);
            }
            int hoverCount = n;
            foreach (var entry in m_tracks)
            {
                if (entry.Key == null || Time.time - entry.Value.LastSample > m_recovery) continue;
                var track = entry.Value;
                Vector3 end = entry.Key.position;
                for (int i = 0; i < track.Count && n < hoverCount + 32; i++)
                {
                    Vector3 start = track.Points[i];
                    float length = (end - start).magnitude;
                    float radius = track.Radius + length * .5f;
                    if (length < 12f && bounds.SqrDistance((start + end) * .5f) < radius * radius)
                    {
                        float age = (Time.time - track.LastSample) / m_recovery + i / 8f;
                        m_starts[n] = new Vector4(start.x, start.y, start.z, track.Radius);
                        m_ends[n++] = new Vector4(end.x, end.y, end.z, age);
                    }
                    end = start;
                }
            }
            if (n == 0) return null;
            m_wake ??= new MaterialPropertyBlock();
            m_wake.SetFloat(Count, n);
            m_wake.SetFloat(HoverCount, hoverCount);
            m_wake.SetVectorArray(Starts, m_starts);
            m_wake.SetVectorArray(Ends, m_ends);
            return m_wake;
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Render;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;
        private void Render(ScriptableRenderContext context, Camera camera)
            => Submit(camera);

        /// <summary>Submits the same saved art in game cameras and non-interactive captures.</summary>
        public void Submit(Camera camera)
        {
            LastSubmittedBatchCount = 0;
            if (m_mesh == null || m_material == null || camera.cameraType == CameraType.Preview) return;
            GeometryUtility.CalculateFrustumPlanes(camera, m_planes);
            Vector3 eye = camera.transform.position;
            foreach (var batch in m_batches)
            {
                float range = batch.Exterior ? m_roughDistance : m_drawDistance;
                float distanceSq = batch.Bounds.SqrDistance(eye);
                if (distanceSq > range * range ||
                    !GeometryUtility.TestPlanesAABB(m_planes, batch.Bounds)) continue;
                LastSubmittedBatchCount++;
                if (batch.Exterior)
                {
                    Vector3 delta = batch.Bounds.center - eye;
                    float farthestSq = (new Vector3(Mathf.Abs(delta.x), Mathf.Abs(delta.y),
                        Mathf.Abs(delta.z)) + batch.Bounds.extents).sqrMagnitude;
                    var wake = WakeFor(batch.Bounds);
                    DrawBand(m_meadow, m_exterior, m_nearBand);
                    DrawBand(m_distance, m_midMaterial, m_midBand);
                    DrawBand(m_horizon, m_farMaterial, m_farBand);

                    void DrawBand(Mesh mesh, Material material, Vector4 band)
                    {
                        float start = Mathf.Max(0, band.x);
                        float minSq = start * start, maxSq = band.w * band.w;
                        if (distanceSq >= maxSq || farthestSq < minSq) return;
                        var matrices = batch.Matrices;
                        int count = matrices.Length;
                        // Only split boundary batches. Never submit the entire high-detail mesh
                        // for a remote patch just because one corner lies inside the blend.
                        if (distanceSq < minSq || farthestSq > maxSq)
                        {
                            count = 0;
                            foreach (var matrix in matrices)
                            {
                                float d = ((Vector3)matrix.GetColumn(3) - eye).sqrMagnitude;
                                if (d >= minSq && d < maxSq) m_visible[count++] = matrix;
                            }
                            matrices = m_visible;
                        }
                        if (count > 0)
                            Graphics.DrawMeshInstanced(mesh, 0, material, matrices, count, wake,
                                ShadowCastingMode.Off, true, gameObject.layer, camera, LightProbeUsage.Off);
                    }
                }
                else if (SystemInfo.supportsInstancing)
                    Graphics.DrawMeshInstanced(m_mesh, 0, m_material, batch.Matrices, batch.Matrices.Length,
                        null, ShadowCastingMode.Off, true, gameObject.layer, camera, LightProbeUsage.Off);
                else
                    foreach (var matrix in batch.Matrices)
                        Graphics.DrawMesh(m_mesh, matrix, m_material, gameObject.layer, camera, 0, null,
                            ShadowCastingMode.Off, true, null, LightProbeUsage.Off);
            }
        }
        private void OnDestroy()
        {
            Release(m_farMaterial);
            Release(m_midMaterial);
            Release(m_exterior);
            Release(m_material);

            void Release(Material material)
            {
                if (material == null) return;
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }
    }
}
