using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [CreateAssetMenu(menuName = "Couch Guys/World/Woodland Verge Settings")]
    public sealed class WoodlandVergeSettings : ScriptableObject
    {
        [SerializeField] private GeneratedWoodlandVerge m_fieldPrefab;
        [Header("Placement")]
        [SerializeField, Min(0f)] private float m_inwardBlend = 9f;
        [SerializeField, Min(0f)] private float m_outwardBlend = 5f;
        [SerializeField, Min(1f)] private float m_edgeFeather = 6f;
        [SerializeField, Min(0f)] private float m_edgeIrregularity = 5f;
        [SerializeField, Range(0.01f, 1f)] private float m_clusterDensity = 0.38f;
        [SerializeField, Min(0)] private int m_maximumClusters = 18000;
        [SerializeField] private Vector2 m_clusterScale = new Vector2(0.65f, 1.2f);
        [SerializeField, Range(1f, 3f)] private float m_clusterWidth = 1.7f;
        [SerializeField, Range(0f, 1f)] private float m_rearDensityMultiplier = 0.18f;
        [SerializeField, Min(0)] private int m_maximumShrubs = 180;
        [SerializeField, Min(0)] private int m_maximumRocks = 60;
        [Header("Appearance")]
        [SerializeField] private Color m_groundGreen = new Color(0.28f, 0.36f, 0.11f);
        [SerializeField] private Color m_groundDry = new Color(0.43f, 0.40f, 0.17f);
        [SerializeField] private Color m_grassBase = new Color(0.25f, 0.34f, 0.08f);
        [SerializeField] private Color m_grassTips = new Color(0.68f, 0.62f, 0.28f);
        [SerializeField, Min(10f)] private float m_drawDistance = 125f;
        [SerializeField, Range(0f, 1f)] private float m_windStrength = 0.65f;
        [SerializeField, Min(0f)] private float m_windSpeed = 0.7f;
        public GeneratedWoodlandVerge FieldPrefab => m_fieldPrefab;
        public float InwardBlend => Mathf.Max(0f, m_inwardBlend);
        public float OutwardBlend => Mathf.Max(0f, m_outwardBlend);
        public float EdgeFeather => Mathf.Max(1f, m_edgeFeather);
        public float EdgeIrregularity => Mathf.Max(0f, m_edgeIrregularity);
        public float ClusterDensity => Mathf.Clamp(m_clusterDensity, 0.01f, 1f);
        public int MaximumClusters => Mathf.Max(0, m_maximumClusters);
        public Vector2 ClusterScale => new Vector2(Mathf.Max(0.1f, m_clusterScale.x), Mathf.Max(m_clusterScale.x, m_clusterScale.y));
        public int MaximumShrubs => Mathf.Max(0, m_maximumShrubs);
        public float ClusterWidth => Mathf.Clamp(m_clusterWidth, 1f, 3f);
        public float RearDensityMultiplier => Mathf.Clamp01(m_rearDensityMultiplier);
        public int MaximumRocks => Mathf.Max(0, m_maximumRocks);
        public Color GroundGreen => m_groundGreen;
        public Color GroundDry => m_groundDry;
        public Color GrassBase => m_grassBase;
        public Color GrassTips => m_grassTips;
        public float DrawDistance => Mathf.Max(10f, m_drawDistance);
        public float WindStrength => m_windStrength;
        public float WindSpeed => m_windSpeed;
    }
}
