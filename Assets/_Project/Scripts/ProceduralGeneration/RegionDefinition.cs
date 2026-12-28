using System;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [CreateAssetMenu(menuName = "Couch Guys/World/Region Definition", fileName = "Region_")]
    public sealed class RegionDefinition : ScriptableObject
    {
        [Header("Identity / Progression")]
        [SerializeField] private string m_regionId = "suburbs";
        [SerializeField] private string m_displayName = "Suburbs";
        [SerializeField, TextArea] private string m_description;
        [SerializeField, Min(0)] private int m_unlockCost;
        [SerializeField, Range(1, 10)] private int m_difficulty = 1;

        [Header("Layout")]
        [SerializeField] private RegionRoadGenerationStrategy m_roadStrategy;
        [SerializeField] private RegionGridSettings m_grid = RegionGridSettings.SuburbsDefault;
        [SerializeField] private RegionElevationSettings m_elevation = RegionElevationSettings.SuburbsDefault;
        [SerializeField] private RegionProgressionSettings m_progression = RegionProgressionSettings.SuburbsDefault;
        [SerializeField] private LandmarkRoadSettings m_landmarkRoads = LandmarkRoadSettings.SuburbsDefault;
        [SerializeField] private GeneratedTerrainSettings m_terrain = GeneratedTerrainSettings.SuburbsDefault;
        [SerializeField] private SuburbsGrassSettings m_grass;
        [SerializeField] private SuburbsSidewalkSettings m_sidewalks;
        [SerializeField] private NeighbourhoodBorderSettings m_border =
            NeighbourhoodBorderSettings.SuburbsDefault;

        [Header("World Prefabs")]
        [SerializeField] private GameObject[] m_roadPrefabs = Array.Empty<GameObject>();
        [SerializeField] private GameObject m_groundPrefab;
        [SerializeField] private GameObject m_startingAreaPrefab;
        [SerializeField] private GameObject m_deliveryNpcPrefab;
        [Tooltip("Optional large home used for one-lot blocks. Empty uses the normal house selection.")]
        [SerializeField] private GameObject m_mansionPrefab;

        [Tooltip("Equal-weight variants used only for easy house slots. Empty preserves the existing house.")]
        [SerializeField] private GameObject[] m_easyHouseVariants = Array.Empty<GameObject>();
        [SerializeField] private PicketFencePanel m_fencePanel;
        [SerializeField, Min(1f)] private float m_yardMargin = 2.4f;
        [SerializeField, Min(2f)] private float m_frontYardDepth = 7f;
        [SerializeField, Min(2f)] private float m_gateWidth = 3.4f;
        public PicketFencePanel FencePanel => m_fencePanel;
        public float YardMargin => m_yardMargin;
        public float FrontYardDepth => m_frontYardDepth;
        public float GateWidth => m_gateWidth;
        public GameObject[] EasyHouseVariants => m_easyHouseVariants;

        [Tooltip("Equal-weight variants for standard medium delivery houses. Empty preserves the existing house. Excludes easy houses and mansions.")]
        [SerializeField] private GameObject[] m_mediumHouseVariants = Array.Empty<GameObject>();
        public GameObject[] MediumHouseVariants => m_mediumHouseVariants;

        [Header("Lots")]
        [SerializeField] private WeightedLot[] m_lots = Array.Empty<WeightedLot>();
        [SerializeField, Range(0f, 1f)] private float m_lotDensity = 1f;
        [SerializeField, Min(0)] private int m_minimumLandmarks;
        [SerializeField, Min(0)] private int m_maximumLandmarks;

        [Header("House LOD")]
        [SerializeField] private HouseLodDistanceSettings m_houseLod =
            HouseLodDistanceSettings.SuburbsDefault;

        [Header("Environment")]
        [SerializeField] private RegionEnvironmentSettings m_environment =
            RegionEnvironmentSettings.SuburbsDefault;
        [SerializeField] private RegionSpawnRule[] m_props = Array.Empty<RegionSpawnRule>();
        [SerializeField] private RegionSpawnRule[] m_hazards = Array.Empty<RegionSpawnRule>();

        [Header("Navigation")]
        [SerializeField] private bool m_buildNavMesh = true;

        [Header("Roadside courier reward")]
        [SerializeField] private CouchGuys.Player.WheelieSquadReward m_courierCube;
        [SerializeField, Min(1f)] private float m_courierIntervalSeconds = 60f;
        [SerializeField, Range(0f, 1f)] private float m_courierChance = .15f;
        public CouchGuys.Player.WheelieSquadReward CourierCube => m_courierCube;
        public float CourierIntervalSeconds => Mathf.Max(1f, m_courierIntervalSeconds);
        public float CourierChance => m_courierChance;

        public string RegionId => m_regionId;
        public string DisplayName => string.IsNullOrWhiteSpace(m_displayName) ? name : m_displayName;
        public string Description => m_description;
        public int UnlockCost => m_unlockCost;
        public int Difficulty => m_difficulty;
        public RegionRoadGenerationStrategy RoadStrategy => m_roadStrategy;
        public RegionGridSettings Grid => m_grid;
        public RegionElevationSettings Elevation => m_elevation;
        public RegionProgressionSettings Progression => m_progression;
        public LandmarkRoadSettings LandmarkRoads => m_landmarkRoads;
        public GeneratedTerrainSettings Terrain => m_terrain;
        public SuburbsGrassSettings Grass => m_grass;
        public SuburbsSidewalkSettings Sidewalks => m_sidewalks;
        public NeighbourhoodBorderSettings Border => m_border;
        public GameObject[] RoadPrefabs => m_roadPrefabs;
        public GameObject GroundPrefab => m_groundPrefab;
        // Unity can retain a serialized "missing" object after an imported model changes.
        // Normalize that fake-null value so consumers never dereference it.
        public GameObject StartingAreaPrefab => m_startingAreaPrefab ? m_startingAreaPrefab : null;
        public GameObject DeliveryNpcPrefab => m_deliveryNpcPrefab;
        public GameObject MansionPrefab => m_mansionPrefab;
        public WeightedLot[] Lots => m_lots;
        public float LotDensity => m_lotDensity;
        public int MinimumLandmarks => m_minimumLandmarks;
        public int MaximumLandmarks => Mathf.Max(m_minimumLandmarks, m_maximumLandmarks);
        public HouseLodDistanceSettings HouseLod => m_houseLod;
        public RegionSpawnRule[] Props => m_props;
        public RegionEnvironmentSettings Environment => m_environment;
        public RegionSpawnRule[] Hazards => m_hazards;
        public bool BuildNavMesh => m_buildNavMesh;

#if UNITY_EDITOR
        private void OnValidate()
        {
            m_regionId = (m_regionId ?? string.Empty).Trim().ToLowerInvariant();
            m_unlockCost = Mathf.Max(0, m_unlockCost);
            m_difficulty = Mathf.Clamp(m_difficulty, 1, 10);
            m_lotDensity = Mathf.Clamp01(m_lotDensity);
            m_minimumLandmarks = Mathf.Max(0, m_minimumLandmarks);
            m_maximumLandmarks = Mathf.Max(m_minimumLandmarks, m_maximumLandmarks);
            m_houseLod.Validate();
            m_grid.Validate();
            m_elevation.Validate();
            m_progression.Validate();
            m_landmarkRoads.Validate();
            m_terrain.Validate();
            m_border.Validate();
            m_environment.Validate();
        }

        public void ConfigureEnvironment(RegionEnvironmentSettings settings)
        {
            settings.Validate();
            m_environment = settings;
        }
#endif
    }

    [Serializable]
    public struct HouseLodDistanceSettings
    {
        [Tooltip("Camera distance in metres where a house changes from LOD0 to LOD1.")]
        [Min(0.1f)] public float Lod1Distance;
        [Tooltip("Camera distance in metres where a house changes from LOD1 to LOD2.")]
        [Min(0.1f)] public float Lod2Distance;
        [Tooltip("Camera distance in metres where a house changes from LOD2 to LOD3.")]
        [Min(0.1f)] public float Lod3Distance;
        [Tooltip("Distance buffer that prevents rapid LOD switching near a threshold.")]
        [Min(0f)] public float Hysteresis;
        [Tooltip("Seconds between distance checks. Lower values react faster; higher values use less CPU.")]
        [Min(0.02f)] public float UpdateInterval;

        public static HouseLodDistanceSettings SuburbsDefault => new HouseLodDistanceSettings
        {
            Lod1Distance = 20f,
            Lod2Distance = 40f,
            Lod3Distance = 70f,
            Hysteresis = 2f,
            UpdateInterval = 0.2f
        };

        public void Validate()
        {
            HouseLodDistanceSettings defaults = SuburbsDefault;
            Lod1Distance = Lod1Distance > 0f ? Lod1Distance : defaults.Lod1Distance;
            Lod2Distance = Lod2Distance > 0f ? Lod2Distance : defaults.Lod2Distance;
            Lod3Distance = Lod3Distance > 0f ? Lod3Distance : defaults.Lod3Distance;
            UpdateInterval = UpdateInterval > 0f ? UpdateInterval : defaults.UpdateInterval;
            Lod2Distance = Mathf.Max(Lod1Distance + 0.1f, Lod2Distance);
            Lod3Distance = Mathf.Max(Lod2Distance + 0.1f, Lod3Distance);
            Hysteresis = Mathf.Clamp(Hysteresis, 0f, Lod1Distance * 0.5f);
            UpdateInterval = Mathf.Max(0.02f, UpdateInterval);
        }
    }

    [Serializable]
    public struct RegionGridSettings
    {
        [Min(1)] public int GridWidth;
        [Min(1)] public int GridHeight;
        [Min(1)] public int BlockWidth;
        [Min(1)] public int BlockHeight;
        [Min(0.1f)] public float RoadTileSize;
        [InspectorName("Minimum Houses Per Block")]
        [Tooltip("Minimum number of residential lots generated in a block. Each residential lot spawns exactly one house.")]
        [Min(0)] public int MinimumLotsPerBlock;
        [InspectorName("Maximum Houses Per Block")]
        [Tooltip("Maximum number of residential lots generated in a block. Set this to 1 for one house per suburban block.")]
        [Min(0)] public int LotsPerBlock;
        [Min(0)] public int MinimumLotSpacing;

        public static RegionGridSettings SuburbsDefault => new RegionGridSettings
        {
            GridWidth = 4,
            GridHeight = 4,
            BlockWidth = 4,
            BlockHeight = 4,
            RoadTileSize = 10f,
            MinimumLotsPerBlock = 1,
            LotsPerBlock = 1,
            MinimumLotSpacing = 1
        };

        public void Validate()
        {
            GridWidth = Mathf.Max(1, GridWidth);
            GridHeight = Mathf.Max(1, GridHeight);
            BlockWidth = Mathf.Max(1, BlockWidth);
            BlockHeight = Mathf.Max(1, BlockHeight);
            RoadTileSize = Mathf.Max(0.1f, RoadTileSize);
            LotsPerBlock = Mathf.Max(0, LotsPerBlock);
            MinimumLotsPerBlock = Mathf.Clamp(MinimumLotsPerBlock, 0, LotsPerBlock);
            MinimumLotSpacing = Mathf.Max(0, MinimumLotSpacing);
        }
    }

    [Serializable]
    public struct RegionElevationSettings
    {
        public bool Enabled;
        [Min(0.1f)] public float MinimumStep;
        [Min(0.1f)] public float MaximumStep;
        [Min(0f)] public float MaximumElevation;
        [Range(1f, 60f)] public float MaximumRoadSlope;

        public static RegionElevationSettings SuburbsDefault => new RegionElevationSettings
        {
            Enabled = true,
            MinimumStep = 2f,
            MaximumStep = 8f,
            MaximumElevation = 24f,
            MaximumRoadSlope = 45f
        };

        public void Validate()
        {
            MaximumStep = Mathf.Max(0.1f, MaximumStep);
            MinimumStep = Mathf.Clamp(MinimumStep, 0.1f, MaximumStep);
            MaximumElevation = Mathf.Max(0f, MaximumElevation);
            MaximumRoadSlope = Mathf.Clamp(MaximumRoadSlope, 1f, 60f);
        }
    }

    [Serializable]
    public struct RegionProgressionSettings
    {
        public bool Enabled;
        [Range(0.05f, 0.45f)] public float EasyEndNormalized;
        [Range(0.2f, 0.7f)] public float MediumEndNormalized;
        [Range(0.5f, 0.95f)] public float HillyEndNormalized;
        [Min(1)] public int DepotFlatRadiusTiles;

        [Header("Elevation Shape")]
        [Range(0.5f, 3f)] public float ElevationTrendExponent;
        [Min(0f)] public float ElevationNoiseAmplitude;
        [Range(0.005f, 0.5f)] public float ElevationNoiseFrequency;
        [Range(1f, 2f)] public float OuterElevationMultiplier;

        [Header("Vehicle Safety")]
        [Range(1f, 30f)] public float PrimaryRoadMaximumSlope;
        [Range(1f, 45f)] public float ResidentialRoadMaximumSlope;

        [Header("Validation")]
        [Min(1)] public int MinimumDestinationsPerZone;
        [Range(1, 5)] public int MaximumGenerationAttempts;

        public static RegionProgressionSettings SuburbsDefault => new RegionProgressionSettings
        {
            Enabled = true,
            EasyEndNormalized = 0.28f,
            MediumEndNormalized = 0.55f,
            HillyEndNormalized = 0.8f,
            DepotFlatRadiusTiles = 4,
            ElevationTrendExponent = 1.15f,
            ElevationNoiseAmplitude = 7f,
            ElevationNoiseFrequency = 0.075f,
            OuterElevationMultiplier = 1.2f,
            PrimaryRoadMaximumSlope = 10f,
            ResidentialRoadMaximumSlope = 18f,
            MinimumDestinationsPerZone = 2,
            MaximumGenerationAttempts = 3
        };

        public void Validate()
        {
            EasyEndNormalized = Mathf.Clamp(EasyEndNormalized, 0.05f, 0.45f);
            MediumEndNormalized = Mathf.Clamp(MediumEndNormalized, EasyEndNormalized + 0.05f, 0.75f);
            HillyEndNormalized = Mathf.Clamp(HillyEndNormalized, MediumEndNormalized + 0.05f, 0.95f);
            DepotFlatRadiusTiles = Mathf.Max(1, DepotFlatRadiusTiles);
            ElevationTrendExponent = Mathf.Clamp(ElevationTrendExponent, 0.5f, 3f);
            ElevationNoiseAmplitude = Mathf.Max(0f, ElevationNoiseAmplitude);
            ElevationNoiseFrequency = Mathf.Clamp(ElevationNoiseFrequency, 0.005f, 0.5f);
            OuterElevationMultiplier = Mathf.Clamp(OuterElevationMultiplier, 1f, 2f);
            PrimaryRoadMaximumSlope = Mathf.Clamp(PrimaryRoadMaximumSlope, 1f, 30f);
            ResidentialRoadMaximumSlope = Mathf.Clamp(
                ResidentialRoadMaximumSlope,
                PrimaryRoadMaximumSlope,
                45f);
            MinimumDestinationsPerZone = Mathf.Max(1, MinimumDestinationsPerZone);
            MaximumGenerationAttempts = Mathf.Clamp(MaximumGenerationAttempts, 1, 5);
        }
    }

    [Serializable]
    public struct WeightedLot
    {
        public LotDefinition Definition;
        [Min(0.01f)] public float Weight;
    }

    [Serializable]
    public struct RegionSpawnRule
    {
        public GameObject Prefab;
        [Min(0.01f)] public float Weight;
        [Min(0)] public int MinimumCount;
        [Min(0)] public int MaximumCount;
        public RegionObjectPlacement Placement;
        [Min(0f)] public float MinimumRoadOffset;
        [Min(0f)] public float MaximumRoadOffset;
    }

    public enum RegionObjectPlacement
    {
        Roadside,
        OpenLot,
        AnyGeneratedGround
    }
}
