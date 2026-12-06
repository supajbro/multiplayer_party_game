using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Renders saved grass art without rebuilding meshes or creating per-cluster objects.</summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class GeneratedGrassTufts : MonoBehaviour
    {
        [Tooltip("Saved cluster prefab supplies editable mesh, material and art scale.")]
        [SerializeField] private GameObject m_clusterPrefab;
        [SerializeField] private int m_tuftCount;
        [SerializeField] private int m_rejectedCandidateCount;

        public int TuftCount => m_tuftCount;
        public int RejectedCandidateCount => m_rejectedCandidateCount;
        public GameObject ClusterPrefab => m_clusterPrefab;
        private sealed class Batch { public Matrix4x4[] Matrices; public Bounds Bounds; }
        private readonly List<Batch> m_batches = new List<Batch>();
        private readonly Plane[] m_planes = new Plane[6];
        private Mesh m_mesh;
        private Material m_material;
        private float m_drawDistance;
        public int BatchCount => m_batches.Count;
        public int LastSubmittedBatchCount { get; private set; }
        public int TriangleCount => m_mesh != null ? m_mesh.triangles.Length / 3 * m_tuftCount : 0;

        public void Initialise(Dictionary<Vector2Int, List<Matrix4x4>> chunks, int rejected,
            SuburbsGrassSettings settings)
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
                    bounds.Expand(2f);
                    m_batches.Add(new Batch { Matrices = matrices, Bounds = bounds });
                    m_tuftCount += matrices.Length;
                }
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
            foreach (var batch in m_batches)
            {
                if (batch.Bounds.SqrDistance(camera.transform.position) > m_drawDistance * m_drawDistance ||
                    !GeometryUtility.TestPlanesAABB(m_planes, batch.Bounds)) continue;
                LastSubmittedBatchCount++;
                if (SystemInfo.supportsInstancing)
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
            if (Application.isPlaying) Destroy(m_material);
            else DestroyImmediate(m_material);
        }
    }
}
