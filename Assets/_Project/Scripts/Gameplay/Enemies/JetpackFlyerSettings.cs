using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [CreateAssetMenu(menuName = "Couch Guys/AI/Jetpack Flyers")]
    public sealed class JetpackFlyerSettings : ScriptableObject
    {
        public const string ResourcesPath = "Equipment/JetpackFlyers";
        [SerializeField] private NetworkObject m_prefab;
        [SerializeField] private bool m_enabled = true;
        [SerializeField] private string m_regionId = "suburbs";
        [SerializeField, Min(0)] private int m_maximumFlying = 3;
        [SerializeField, Min(1)] private int m_maximumBodies = 8;
        [SerializeField] private Vector2 m_initialDelay = new(12f, 25f);
        [SerializeField] private Vector2 m_spawnInterval = new(35f, 65f);
        [SerializeField, Range(0f, 1f)] private float m_spawnChance = .8f;
        [SerializeField, Min(1)] private int m_spawnAttempts = 16;
        [SerializeField, Min(0f)] private float m_boundaryInset = 6f;
        [Tooltip("Height above terrain/buildings at each sampled point, in metres.")]
        [SerializeField] private Vector2 m_altitude = new(6f, 10f);
        [SerializeField] private Vector2 m_flightSpeed = new(6f, 9f);
        [SerializeField, Min(1f)] private float m_turnSpeed = 90f;
        [SerializeField, Min(1f)] private float m_minimumLegDistance = 45f;
        [SerializeField, Min(.5f)] private float m_waypointRadius = 4f;
        [SerializeField, Min(1f)] private float m_waypointTimeout = 35f;
        [SerializeField, Min(.1f)] private float m_clearanceRadius = .9f;
        [SerializeField, Min(1f)] private float m_obstacleLookAhead = 7f;
        [SerializeField, Min(1f)] private float m_avoidanceClimbSpeed = 7f;
        [Tooltip("Maximum descent speed while returning to cruising height after clearing an obstacle.")]
        [SerializeField, Min(.1f)] private float m_descentSpeed = 2f;
        [SerializeField, Min(1f)] private float m_groundProbeHeight = 150f;
        [SerializeField, Min(1f)] private float m_groundProbeDistance = 1000f;
        [SerializeField] private LayerMask m_environmentMask = ~0;
        [Tooltip("Default 1 means any damaging bullet shoots the flyer down.")]
        [SerializeField, Min(.01f)] private float m_health = 1f;
        [SerializeField, Min(0f)] private float m_crashSpin = 2f;
        [SerializeField, Min(0f)] private float m_hitImpulse = 2f;
        [SerializeField, Min(.1f)] private float m_settleSeconds = 1f;
        [SerializeField, Min(0f)] private float m_recoveredFuelSeconds = 30f;
        [Tooltip("Body lifetime starts only after a player takes its jetpack.")]
        [SerializeField, Min(0f)] private float m_cleanupSeconds = 30f;
        public NetworkObject Prefab => m_prefab;
        public bool Enabled => m_enabled;
        public string RegionId => m_regionId;
        public int MaximumFlying => Mathf.Max(0, m_maximumFlying);
        public int MaximumBodies => Mathf.Max(1, m_maximumBodies);
        public float InitialDelay => Sample(m_initialDelay, 0f);
        public float SpawnInterval => Sample(m_spawnInterval, .1f);
        public float SpawnChance => Mathf.Clamp01(m_spawnChance);
        public int SpawnAttempts => Mathf.Max(1, m_spawnAttempts);
        public float BoundaryInset => Mathf.Max(0f, m_boundaryInset);
        public float Altitude => Sample(m_altitude, 1f);
        public float MinimumAltitude => Mathf.Max(1f, Mathf.Min(m_altitude.x, m_altitude.y));
        public float MaximumAltitude => Mathf.Max(MinimumAltitude, Mathf.Max(m_altitude.x, m_altitude.y));
        public float FlightSpeed => Sample(m_flightSpeed, .1f);
        public float TurnSpeed => Mathf.Max(1f, m_turnSpeed);
        public float MinimumLegDistance => Mathf.Max(1f, m_minimumLegDistance);
        public float WaypointRadius => Mathf.Max(.5f, m_waypointRadius);
        public float WaypointTimeout => Mathf.Max(1f, m_waypointTimeout);
        public float ClearanceRadius => Mathf.Max(.1f, m_clearanceRadius);
        public float ObstacleLookAhead => Mathf.Max(1f, m_obstacleLookAhead);
        public float AvoidanceClimbSpeed => Mathf.Max(1f, m_avoidanceClimbSpeed);
        public float DescentSpeed => Mathf.Max(.1f, m_descentSpeed);
        public float GroundProbeHeight => Mathf.Max(1f, m_groundProbeHeight);
        public float GroundProbeDistance => Mathf.Max(1f, m_groundProbeDistance);
        public LayerMask EnvironmentMask => m_environmentMask;
        public float Health => Mathf.Max(.01f, m_health);
        public float CrashSpin => Mathf.Max(0f, m_crashSpin);
        public float HitImpulse => Mathf.Max(0f, m_hitImpulse);
        public float SettleSeconds => Mathf.Max(.1f, m_settleSeconds);
        public float RecoveredFuelSeconds => Mathf.Max(0f, m_recoveredFuelSeconds);
        public float CleanupSeconds => Mathf.Max(0f, m_cleanupSeconds);
        private static float Sample(Vector2 range, float minimum) =>
            Random.Range(Mathf.Max(minimum, Mathf.Min(range.x, range.y)), Mathf.Max(minimum, Mathf.Max(range.x, range.y)));
    }
}
