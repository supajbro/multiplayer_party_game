using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    /// <summary>Small, shared configuration surface for generated suburban lawns.</summary>
    [CreateAssetMenu(menuName = "Couch Guys/World/Suburbs Grass Settings", fileName = "SuburbsGrassSettings")]
    public sealed class SuburbsGrassSettings : ScriptableObject
    {
        [Header("Lawn Appearance")]
        [SerializeField] private Color m_baseGrassColour = new Color32(0x55, 0xB9, 0x6A, 0xFF);
        [SerializeField] private Color m_lightStripeColour = new Color32(0x73, 0xCC, 0x79, 0xFF);
        [SerializeField] private Color m_darkStripeColour = new Color32(0x42, 0x9A, 0x55, 0xFF);
        [SerializeField, Min(0.5f)] private float m_stripeWidth = 3.5f;
        [SerializeField, Range(0f, 1f)] private float m_stripeContrast = 0.42f;
        [SerializeField, Range(0f, 1f)] private float m_grassDetailStrength = 0.32f;
        [SerializeField] private Texture2D m_surfaceDetail;
        [SerializeField, Min(0.5f)] private float m_detailTileSize = 4f;
        [SerializeField, Range(0f, 1f)] private float m_normalStrength = 0.22f;
        [SerializeField, Range(0f, 1f)] private float m_contactStrength = 0.38f;
        [SerializeField, Min(0.1f)] private float m_contactWidth = 0.65f;
        [Tooltip("One transient mask for the neighbourhood, generated once.")]
        [SerializeField, Range(256, 2048)] private int m_contactResolution = 1024;

        [Header("Wind")]
        [SerializeField] private bool m_windEnabled = true;
        [SerializeField, Range(0f, 1f)] private float m_windStrength = 0.22f;
        [SerializeField, Min(0f)] private float m_windSpeed = 0.65f;

        [Header("Grass Tufts")]
        [SerializeField] private bool m_enableGrassTufts = true;
        [Tooltip("Average clusters per square metre in open lawn. Borders share the same total budget.")]
        [SerializeField, Range(0f, 0.2f)] private float m_grassTuftDensity = 0.045f;
        [SerializeField, Min(5f)] private float m_grassTuftDrawDistance = 42f;
        [SerializeField] private GeneratedGrassTufts m_grassFieldPrefab;
        [SerializeField, Min(0)] private int m_maximumClusters = 4000;
        [SerializeField, Min(0.2f)] private float m_edgeClusterSpacing = 1.4f;
        [SerializeField] private Vector2 m_clusterScale = new Vector2(0.75f, 1.3f);
        [Header("Woodland Border")]
        [SerializeField] private WoodlandVergeSettings m_woodlandVerge;
        [Header("Suburbs outside fenced yards")]
        [SerializeField] private bool m_roughGrass;
        [SerializeField, Range(.55f, 1.5f)] private float m_roughSpacing = .72f;
        [SerializeField, Range(15f, 250f)] private float m_roughDistance = 180f;
        [SerializeField, Range(.4f, 2f)] private float m_recoverySeconds = 1.25f;
        [Tooltip("Radius in metres of the air pushed out beneath a hovering player.")]
        [SerializeField, Range(.4f, 2.5f)] private float m_hoverRadius = 1.35f;
        [SerializeField, Range(0f, 1f)] private float m_hoverStrength = .88f;
        public float HoverRadius => m_hoverRadius;
        public float HoverStrength => m_hoverStrength;
        [SerializeField] private Mesh m_meadowBlades;
        [SerializeField] private Mesh m_meadowDistance;
        [SerializeField] private Mesh m_meadowHorizon;
        [Tooltip("Sparse clumps for ranges over 85 metres. Leave empty for the original three levels.")]
        [SerializeField] private Mesh m_meadowDistant;
        public Mesh MeadowDistant => m_meadowDistant;
        [SerializeField] private Color m_rootTint = new Color(.105f, .246f, .099f);
        [SerializeField] private Color m_tipTint = new Color(.63f, .79f, .25f);
        public Mesh MeadowBlades => m_meadowBlades;
        public Mesh MeadowDistance => m_meadowDistance;
        public Mesh MeadowHorizon => m_meadowHorizon;
        public Color RootTint => m_rootTint;
        public Color TipTint => m_tipTint;
        public bool RoughGrass => m_roughGrass && m_meadowBlades != null && m_meadowDistance != null;
        public float RoughSpacing => Mathf.Clamp(m_roughSpacing, .55f, 1.5f);
        public float RoughDistance => m_roughDistance;
        public float RecoverySeconds => m_recoverySeconds;

        public WoodlandVergeSettings WoodlandVerge => m_woodlandVerge;

        public Color BaseGrassColour => m_baseGrassColour;
        public Color LightStripeColour => m_lightStripeColour;
        public Color DarkStripeColour => m_darkStripeColour;
        public float StripeWidth => m_stripeWidth;
        public float StripeContrast => m_stripeContrast;
        public float GrassDetailStrength => m_grassDetailStrength;
        public Texture2D SurfaceDetail => m_surfaceDetail;
        public float DetailTileSize => m_detailTileSize;
        public float NormalStrength => m_normalStrength;
        public float ContactStrength => m_contactStrength;
        public float ContactWidth => m_contactWidth;
        public int ContactResolution => Mathf.Clamp(m_contactResolution, 256, 2048);
        public GeneratedGrassTufts GrassFieldPrefab => m_grassFieldPrefab;
        public int MaximumClusters => m_maximumClusters;
        public float EdgeClusterSpacing => m_edgeClusterSpacing;
        public Vector2 ClusterScale => m_clusterScale;
        public bool WindEnabled => m_windEnabled;
        public float WindStrength => m_windStrength;
        public float WindSpeed => m_windSpeed;
        public bool EnableGrassTufts => m_enableGrassTufts;
        public float GrassTuftDensity => m_grassTuftDensity;
        public float GrassTuftDrawDistance => m_grassTuftDrawDistance;

        private void OnValidate()
        {
            m_detailTileSize = Mathf.Max(0.5f, m_detailTileSize);
            m_normalStrength = Mathf.Clamp01(m_normalStrength);
            m_contactStrength = Mathf.Clamp01(m_contactStrength);
            m_contactWidth = Mathf.Max(0.1f, m_contactWidth);
            m_contactResolution = Mathf.Clamp(m_contactResolution, 256, 2048);
            m_maximumClusters = Mathf.Max(0, m_maximumClusters);
            m_edgeClusterSpacing = Mathf.Max(0.2f, m_edgeClusterSpacing);
            m_clusterScale.x = Mathf.Max(0.1f, m_clusterScale.x);
            m_clusterScale.y = Mathf.Max(m_clusterScale.x, m_clusterScale.y);
            m_stripeWidth = Mathf.Max(0.5f, m_stripeWidth);
            m_stripeContrast = Mathf.Clamp01(m_stripeContrast);
            m_grassDetailStrength = Mathf.Clamp01(m_grassDetailStrength);
            m_windStrength = Mathf.Clamp01(m_windStrength);
            m_windSpeed = Mathf.Max(0f, m_windSpeed);
            m_grassTuftDensity = Mathf.Clamp(m_grassTuftDensity, 0f, 0.2f);
            m_grassTuftDrawDistance = Mathf.Max(5f, m_grassTuftDrawDistance);
        }
    }
}
