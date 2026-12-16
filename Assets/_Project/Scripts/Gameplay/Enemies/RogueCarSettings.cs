using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [CreateAssetMenu(fileName = "RogueCarSettings", menuName = "Couch Guys/Enemies/Rogue Car Settings")]
    public sealed class RogueCarSettings : ScriptableObject
    {
        [Header("Destruction")]
        public CouchGuys.Gameplay.Vehicles.VehicleDestructionSettings Destruction = new(19f, 10f, 11f);

        [Header("Movement")]
        [Min(0.1f)] public float MaxSpeed = 15f;
        [Min(0.1f), Tooltip("Maximum pursuit speed in m/s when chasing an occupied hoverboard or hover truck.")]
        public float VehiclePursuitSpeed = 10.5f;
        [Header("Vehicle Ram")]
        [Min(.1f)] public float VehicleAimDuration = 1f;
        [Min(0f)] public float VehicleAimSpeed = 3f;
        [Range(0f, 95f)] public float VehicleAimTurnSpeed = 35f;
        [Min(0f), Tooltip("Seconds before launch when the ram direction stops tracking the target.")]
        public float VehicleAimCommitLead = .6f;
        [Min(.1f)] public float VehicleRamSpeed = 16.5f;
        [Min(.1f)] public float VehicleRamDuration = 1.6f;
        [Range(0f, 45f)] public float VehicleRamTurnSpeed = 3f;
        [Min(.1f)] public float VehicleRamRecovery = 2.5f;
        [Header("Steering")]
        [Min(0f)] public float Acceleration = 10f;
        [Min(0.1f)] public float ReverseSpeed = 5f;
        [Min(0f), Tooltip("Maximum yaw speed in degrees per second.")] public float TurnSpeed = 95f;
        [Min(0.1f)] public float MinTurningRadius = 4f;
        [Min(0f), Tooltip("Maximum yaw control acceleration. Larger chassis need more steering authority.")]
        public float AngularAcceleration = 8f;
        [Tooltip("Scale steering torque by the chassis inertia tensor. Enable for large compound vehicles.")]
        public bool CompensateSteeringInertia;
        [Min(0.05f)] public float TargetRefreshInterval = 0.5f;
        [Min(0.1f)] public float StuckDetectionTime = 2f;
        [Tooltip("Back toward close targets behind the vehicle instead of circling them. Useful for larger vehicles.")]
        public bool ReverseTowardsNearbyTargets;
        [Header("Charge Telegraph")]
        [Min(2f)] public float ChargeRange = 24f;
        [Min(.1f)] public float ChargeWindup = 1.8f;
        [Min(.05f)] public float ChargeAimCommitLead = .6f;
        [Min(.1f)] public float ChargeDuration = 2f;
        [Min(.1f)] public float ChargeRecovery = 2.2f;
        [Range(.1f, 1f)] public float ApproachSpeedMultiplier = .4f;
        [Range(0f, 45f)] public float ChargeTurnSpeed = 12f;
        [Header("Forward Navigation Turnaround")]
        [Min(.1f)] public float TurnaroundForwardDuration = 2f;
        [Min(.1f)] public float TurnaroundReverseDuration = 1.4f;
        [Min(1f)] public float TurnaroundTimeout = 12f;

        [Header("Combat")]
        [Min(1f)] public float MaxHealth = 120f;
        [Min(0f)] public float PlayerCollisionDamage = 28f;
        [Min(0f)] public float PlayerKnockbackForce = 13f;
        [Range(0f, 1f), Tooltip("Fraction of the target vehicle's maximum health removed by a rogue ram.")]
        public float VehicleRamDamageFraction = .25f;
        [Min(0f), Tooltip("Damage per metre/second of impact normal speed.")]
        public float StructureCollisionDamageMultiplier = 5f;
        [Min(0f)] public float MinimumDamagingCollisionSpeed = 3.5f;

        [Header("Spawning")]
        [Min(0f)] public float InitialSpawnDelay = 45f;
        [Min(0.1f)] public float SpawnCheckInterval = 60f;
        [Range(0f, 1f)] public float SpawnChance = 0.15f;
        [Min(0), Tooltip("Simultaneous live rogue cars across Hard deliveries, including cars leaving the world. Wrecks do not consume a slot. No lifetime spawn limit.")]
        public int MaxActiveCars = 3;
        [Min(24f)] public float MinimumSpawnDistance = 45f;
        [Min(0f)] public float DepotClearance = 20f;
        [Min(0f), Tooltip("Seconds after the couch and at least one living human player clear the depot frontage before encounters become eligible.")]
        public float DepotExitGrace = 8f;
        [Min(0f)] public float RoadArrivalDistance = 24f;
        [Min(.1f)] public float RoadArrivalSpeed = 10f;
    }
}
