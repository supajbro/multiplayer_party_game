using UnityEngine;
using FishNet.Object;
using CouchGuys.Gameplay.Enemies;

namespace CouchGuys.Gameplay.Vehicles
{
    [CreateAssetMenu(menuName = "Couch Guys/Vehicles/Flame Couch", fileName = "FlameCouchRideSettings")]
    public sealed class FlameCouchSettings : ScriptableObject
    {
        [Header("Departure")]
        [Min(.1f)] public float DepotSpeed = 2.5f;
        [Min(.1f)] public float DepotAcceleration = 1.5f;
        [Min(.1f)] public float Braking = 14f;
        [Min(0f)] public float MainRoadPause = 3f;
        [Min(.1f)] public float MaximumSpeed = 65f;
        [Min(.1f)] public float Acceleration = 9f;
        [Min(1f)] public float TurnDegreesPerSecond = 100f;
        [Min(0f)] public float HoverClearance = .12f;
        [Min(.1f)] public float GarageInsideDistance = 5f;
        [Min(.1f)] public float GarageOutsideDistance = 6f;
        [Min(.1f)] public float RoadJoinDistance = 8f;
        [Min(.1f)] public float TurnRadius = 5f;
        [Tooltip("Optional departure waypoints in the depot's local space. Leave empty to use the garage safety volume.")]
        public Vector3[] DepartureLocalWaypoints = System.Array.Empty<Vector3>();

        [Header("Passengers")]
        [Min(.1f)] public float InteractionRange = 2.4f;
        [Min(.1f)] public float InteractionCooldown = .3f;
        public Vector3 SeatedRootOffset;
        [Min(0f)] public float HopHeight = .75f;
        [Min(.1f)] public float HopDuration = .7f;
        [Min(0f)] public float ExitClearance = 1.2f;

        [Header("Suburbs Escape Ambush")]
        public bool EnableAmbush = true;
        public NetworkObject[] AmbushThiefPrefabs;
        public NetworkObject AmbushRogueCarPrefab;
        public RogueCarSettings AmbushRogueCarSettings;
        [Range(0, 24), Tooltip("Maximum active thieves; replacements keep spawning throughout the ride.")] public int AmbushThiefCount = 12;
        [Range(0, 12), Tooltip("Maximum active rogue cars.")] public int AmbushCarCount = 6;
        [Min(.1f), Tooltip("Game seconds between thief waves.")] public float AmbushThiefInterval = .6f;
        [Min(.1f)] public float AmbushCarInterval = 1.8f;
        [Range(1, 6)] public int AmbushThievesPerWave = 3;
        [Min(1f)] public float AmbushRoadClearance = 3f;
        [Min(1f)] public float AmbushSideSpread = 24f;
        [Min(1f)] public float AmbushMinimumDistance = 24f;
        [Min(1f)] public float AmbushForwardLead = 35f;
        [Min(1f)] public float AmbushRecycleDistance = 100f;
        [Min(1f)] public float AmbushEnemyLifetime = 22f;
        [Range(4, 40)] public int AmbushSpawnAttempts = 20;

        [Header("Exhaust Smoke (particles per second, per pipe)")]
        [Min(0f)] public float IdleSmokeRate = 4f;
        [Min(0f)] public float MaximumSmokeRate = 80f;

        [Header("High-speed passenger effects")]
        [Range(0f, 25f)] public float SpeedFovBoost = 12f;
        [Range(0f, 2f)] public float ShakeDegrees = .45f;
        [Min(1f)] public float FadeDistance = 180f;
        [Min(1f)] public float BlackoutLead = 1014f;

        public float RideFade(float remaining) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlackoutLead + FadeDistance, BlackoutLead, remaining));

        [Header("Passenger Camera")]
        [Min(.1f)] public float CameraDistance = 8f;
        public float CameraHeight = .5f;
        [Min(0f)] public float LookSensitivity = .12f;
        [Range(-89f, 0f)] public float MinimumPitch = -65f;
        [Range(0f, 89f)] public float MaximumPitch = 70f;
        [Min(.01f)] public float CameraFollowSmoothing = 14f;
        [Min(.01f)] public float CameraRotationSmoothing = 18f;
        [Min(.01f)] public float CameraCollisionRadius = .25f;
    }
}
