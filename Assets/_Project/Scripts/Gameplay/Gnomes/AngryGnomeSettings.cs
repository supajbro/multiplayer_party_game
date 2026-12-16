using UnityEngine;

namespace CouchGuys.Gameplay.Gnomes
{
    [CreateAssetMenu(menuName = "Couch Guys/Enemies/Angry Gnome Swarm Settings")]
    public sealed class AngryGnomeSettings : ScriptableObject
    {
        public const string ResourcesPath = "AngryGnomeSettings";
        [SerializeField] private AngryGnome m_prefab;
        [Header("Ceramic shatter on death")]
        [Tooltip("Reuse the regular gnome's saved fracture prefab and debris tuning. This does not trigger its reward or swarm logic.")]
        [SerializeField] private GardenGnomeSettings m_shatterSettings;
        [Header("Summoned by a shattered garden gnome")]
        [SerializeField] private Vector2Int m_spawnCount = new Vector2Int(5, 10);
        [SerializeField, Range(0, 200)] private int m_maximumActive = 80;
        [SerializeField, Range(10, 1000)] private int m_spawnAttempts = 200;
        [Tooltip("Walking distance from the target to the front of the arriving line, in metres.")]
        [SerializeField] private Vector2 m_arrivalDistance = new Vector2(18f, 24f);
        [Tooltip("Minimum direct horizontal clearance from every living player, including the gnome's body radius.")]
        [SerializeField, Min(1f)] private float m_minimumPlayerSpawnDistance = 15f;
        [Tooltip("Full angle of the allowed cone behind the target player's camera. Every line member must fit inside it.")]
        [SerializeField, Range(10f, 170f)] private float m_rearSpawnConeAngle = 120f;
        [Tooltip("Distance between gnomes following the same route. Never smaller than spawn clearance.")]
        [SerializeField, Min(.5f)] private float m_lineSpacing = 1.2f;
        [Tooltip("Followers leave the line and attack freely within this distance of their target.")]
        [SerializeField, Min(1f)] private float m_breakFormationDistance = 4f;
        [Tooltip("Minimum clearance inside the playable suburbs boundary for every member of the line.")]
        [SerializeField, Range(.5f, 20f)] private float m_suburbsEdgeInset = 2f;
        [SerializeField, HideInInspector] private float m_suburbsSpawnBandWidth = 4f;
        // Retain older serialized tuning without using it to pull spawns behind containment.
        [SerializeField, HideInInspector] private float m_forestInwardReach = 18f;
        [SerializeField, HideInInspector] private float m_maximumTreeDistance = 24f;
        [SerializeField, Range(.1f, 12f)] private float m_navMeshSampleRadius = 4f;
        [SerializeField, Range(.1f, 10f)] private float m_spawnSpacing = 1.1f;
        [SerializeField] private Vector2 m_scaleRange = new Vector2(.65f, .8f);
        [Header("Chase and melee (each hit deals exactly 2 damage)")]
        [SerializeField, Min(.1f)] private float m_runSpeed = 4.2f;
        [SerializeField, Min(.1f)] private float m_attackRange = 1.15f;
        [SerializeField, Min(1.07f)] private float m_attackInterval = 1.3f;
        [SerializeField, Range(.1f, 1f)] private float m_attackWindup = .45f;
        [SerializeField, Min(1f)] private float m_thiefSearchRadius = 30f;
        [SerializeField, Min(1f)] private float m_health = 20f;
        [SerializeField, Min(5f)] private float m_maximumLifetime = 150f;
        [SerializeField, Min(1f)] private float m_noTargetLifetime = 10f;
        public AngryGnome Prefab => m_prefab;
        public GardenGnomeSettings ShatterSettings => m_shatterSettings;
        public Vector2Int SpawnCount => new Vector2Int(Mathf.Clamp(Mathf.Min(m_spawnCount.x,m_spawnCount.y),0,50),Mathf.Clamp(Mathf.Max(m_spawnCount.x,m_spawnCount.y),0,50));
        public int MaximumActive => Mathf.Clamp(m_maximumActive,0,200);
        public int SpawnAttempts => Mathf.Clamp(m_spawnAttempts,10,1000);
        public Vector2 ArrivalDistance => new Vector2(Mathf.Max(5f, Mathf.Min(m_arrivalDistance.x, m_arrivalDistance.y)), Mathf.Max(5f, Mathf.Max(m_arrivalDistance.x, m_arrivalDistance.y)));
        public float MinimumPlayerSpawnDistance => Mathf.Max(1f, m_minimumPlayerSpawnDistance);
        public float RearSpawnConeAngle => Mathf.Clamp(m_rearSpawnConeAngle, 10f, 170f);
        public float LineSpacing => Mathf.Max(SpawnSpacing, Mathf.Max(.5f, m_lineSpacing));
        public float BreakFormationDistance => Mathf.Max(AttackRange + .5f, m_breakFormationDistance);
        public float SuburbsEdgeInset => Mathf.Clamp(m_suburbsEdgeInset,.5f,20f);
        public float SuburbsSpawnBandWidth => Mathf.Clamp(m_suburbsSpawnBandWidth,.5f,40f);
        public float ForestInwardReach => Mathf.Clamp(m_forestInwardReach,1f,40f);
        public float MaximumTreeDistance => Mathf.Clamp(m_maximumTreeDistance,1f,30f);
        public float NavMeshSampleRadius => Mathf.Clamp(m_navMeshSampleRadius,.1f,12f);
        public float SpawnSpacing => Mathf.Clamp(m_spawnSpacing,.1f,10f);
        public Vector2 ScaleRange => new Vector2(Mathf.Max(.2f,Mathf.Min(m_scaleRange.x,m_scaleRange.y)),Mathf.Max(.2f,Mathf.Max(m_scaleRange.x,m_scaleRange.y)));
        public float RunSpeed => Mathf.Max(.1f,m_runSpeed);
        public float AttackRange => Mathf.Max(.1f,m_attackRange);
        public float AttackInterval => Mathf.Max(1.07f,m_attackInterval);
        public float AttackWindup => Mathf.Clamp(m_attackWindup,.1f,1f);
        public float ThiefSearchRadius => Mathf.Max(1f,m_thiefSearchRadius);
        public float Health => Mathf.Max(1f,m_health);
        public float MaximumLifetime => Mathf.Max(5f,m_maximumLifetime);
        public float NoTargetLifetime => Mathf.Max(1f,m_noTargetLifetime);
    }
}
