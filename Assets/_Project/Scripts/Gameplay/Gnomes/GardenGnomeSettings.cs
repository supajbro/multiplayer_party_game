using UnityEngine;

namespace CouchGuys.Gameplay.Gnomes
{
    [CreateAssetMenu(menuName = "Couch Guys/Environment/Garden Gnome Settings")]
    public sealed class GardenGnomeSettings : ScriptableObject
    {
        public const string ResourcesPath = "GardenGnomeSettings";
        [SerializeField] private GardenGnome m_prefab;
        [SerializeField] private GardenGnomeDebris m_fracturedPrefab;
        [Header("Suburbs placement (once per generated map)")]
        [Tooltip("Chance that each house receives gnomes. Zero disables spawning.")]
        [SerializeField, Range(0f, 1f)] private float m_houseSpawnChance = .4f;
        [SerializeField, Range(0, 200)] private int m_maximumCount = 60;
        [SerializeField, Range(1, 4)] private int m_maximumPerHouse = 1;
        [Tooltip("Gap from the rendered house boundary to the gnome footprint, in metres.")]
        [SerializeField] private Vector2 m_houseDistance = new Vector2(1f, 3f);
        [SerializeField] private Vector2 m_scaleRange = new Vector2(.6f, .85f);
        [SerializeField, Min(0f)] private float m_spacing = 1.5f;
        [SerializeField, Range(1, 100)] private int m_placementAttempts = 24;
        [SerializeField, Range(0f, 35f)] private float m_maximumSlope = 12f;
        [SerializeField, Range(.01f, .3f)] private float m_maximumGroundVariation = .08f;
        [Header("Break on a single punch or damaging shot")]
        [Tooltip("Minimum vehicle or trolley contact speed in metres per second.")]
        [SerializeField, Min(.05f)] private float m_minimumImpactSpeed = .6f;
        [Header("Shatter outcome")]
        [Tooltip("Railgun drop probability: 0.05 = 5%. A successful drop replaces the angry-gnome swarm. Zero keeps the existing swarm behaviour.")]
        [SerializeField, Range(0f, 1f)] private float m_railgunDropChance = .05f;
        [Tooltip("Spawn clearance above the shattered gnome's position, so the pickup can settle on the ground.")]
        [SerializeField, Min(.1f)] private float m_railgunDropHeight = .15f;
        [Header("Cosmetic ceramic shards")]
        [SerializeField, Range(.2f, 15f)] private float m_debrisLifetime = 4.5f;
        [SerializeField, Range(0f, 10f)] private float m_burstSpeed = 2.5f;
        [SerializeField, Range(0f, 10f)] private float m_upwardSpeed = 1.5f;
        public GardenGnome Prefab => m_prefab;
        public GardenGnomeDebris FracturedPrefab => m_fracturedPrefab;
        public float HouseSpawnChance => Mathf.Clamp01(m_houseSpawnChance);
        public int MaximumCount => Mathf.Clamp(m_maximumCount, 0, 200);
        public int MaximumPerHouse => Mathf.Clamp(m_maximumPerHouse, 1, 4);
        public Vector2 HouseDistance => Ordered(m_houseDistance, .15f);
        public Vector2 ScaleRange => Ordered(m_scaleRange, .1f);
        public float Spacing => Mathf.Max(0f, m_spacing);
        public int PlacementAttempts => Mathf.Clamp(m_placementAttempts, 1, 100);
        public float MaximumSlope => Mathf.Clamp(m_maximumSlope, 0f, 35f);
        public float MaximumGroundVariation => Mathf.Clamp(m_maximumGroundVariation, .01f, .3f);
        public float MinimumImpactSpeed => Mathf.Max(.05f, m_minimumImpactSpeed);
        public float RailgunDropChance => Mathf.Clamp01(m_railgunDropChance);
        public float RailgunDropHeight => Mathf.Max(.1f, m_railgunDropHeight);
        public float DebrisLifetime => Mathf.Clamp(m_debrisLifetime, .2f, 15f);
        public float BurstSpeed => Mathf.Clamp(m_burstSpeed, 0f, 10f);
        public float UpwardSpeed => Mathf.Clamp(m_upwardSpeed, 0f, 10f);
        private static Vector2 Ordered(Vector2 value, float minimum) =>
            new Vector2(Mathf.Max(minimum, Mathf.Min(value.x, value.y)),
                Mathf.Max(minimum, Mathf.Max(value.x, value.y)));
    }
}
