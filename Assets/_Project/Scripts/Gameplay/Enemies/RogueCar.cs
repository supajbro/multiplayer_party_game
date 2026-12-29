using System.Collections.Generic;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Dedicated Rogue Car prefab controller. Traffic owns replication and combat.</summary>
    [RequireComponent(typeof(TrafficVehicleController))]
    [DisallowMultipleComponent]
    public sealed partial class RogueCar : MonoBehaviour
    {
        internal static readonly HashSet<RogueCar> Instances = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstances() => Instances.Clear();

        internal bool IsLocalMusicThreat => isActiveAndEnabled && m_vehicle != null &&
            (m_patrol == null || m_patrol.OnDuty) && m_vehicle.IsClientInitialized && m_vehicle.IsSpawned && !m_vehicle.IsDestroyed;

        internal bool LeavesGrassTrail => m_vehicle != null && m_vehicle.IsClientInitialized &&
            m_vehicle.IsSpawned && !m_vehicle.IsDestroyed && !m_vehicle.IsBatLaunched;

        private void OnEnable() => Instances.Add(this);

        private TrafficVehicleController m_vehicle;
        private Rigidbody m_body;
        [SerializeField, Tooltip("Default tuning; the active Hard delivery settings take precedence when spawned.")]
        private RogueCarSettings m_settings;
        private PoliceCar m_patrol;
        private PlayerHealth m_target;
        private NetworkObject m_couch;
        private int m_targetPriority;
        private float m_refreshAt;
        private RogueVehicleMotor m_motor;
        private float m_structureDamageAt;
        [SerializeField] private ThreatTelegraph m_telegraph;
        private Vector3 m_chargeDestination;
        private ThreatAttackPhase m_vehiclePhase;
        private float m_vehiclePhaseEndsAt;
        internal bool CanRamVehicles => m_patrol != null ? CanDamagePlayers : m_vehiclePhase == ThreatAttackPhase.Committed &&
            Time.time < m_vehiclePhaseEndsAt;
        public bool CanDamagePlayers => m_telegraph == null ||
            (m_telegraph.Phase == ThreatAttackPhase.Committed && m_telegraph.Remaining > 0f);

        private void Awake()
        {
            m_vehicle = GetComponent<TrafficVehicleController>();
            m_body = GetComponent<Rigidbody>();
            m_motor = new RogueVehicleMotor(m_body);
            m_telegraph ??= GetComponent<ThreatTelegraph>();
            m_patrol = GetComponent<PoliceCar>();
        }

        internal void Initialise(RogueCarSettings settings, NetworkObject couch = null)
        {
            m_settings = settings;
            m_couch = couch;
            m_target = null;
            m_refreshAt = 0f;
            m_vehiclePhase = ThreatAttackPhase.Idle;
            m_vehicle = GetComponent<TrafficVehicleController>();
            m_body = GetComponent<Rigidbody>();
            m_motor = new RogueVehicleMotor(m_body);
        }

        private static bool IsLiving(PlayerHealth player) => player != null &&
            player.IsEnemyTargetable;

        private static bool IsCarrier(PlayerHealth player) =>
            player.TryGetComponent(out PlayerCouchCarrier carrier) && carrier.CarriedCouch != null;

        internal static Component GetMountedVehicle(PlayerHealth player)
        {
            if (player == null) return null;
            if (player.TryGetComponent(out PlayerTruckInteractor passenger) && passenger.CurrentFlameCouch != null)
                return passenger.CurrentFlameCouch;
            if (player.TryGetComponent(out PlayerHoverboardInteractor rider) &&
                rider.CurrentBoard is MagneticHoverboardController board && !board.IsDestroyed)
                return board;
            if (player.TryGetComponent(out PlayerTruckInteractor occupant) &&
                occupant.CurrentTruck is TruckController truck && truck.IsHoverTruck && !truck.IsDestroyed)
                return truck;
            return null;
        }

        private static int TargetPriority(PlayerHealth player, Component vehicle) =>
            vehicle != null ? 2 : IsCarrier(player) ? 1 : 0;

        private void RefreshTarget()
        {
            PlayerHealth nearest = null;
            int bestPriority = -1;
            float distance = float.PositiveInfinity;
            foreach (PlayerHealth player in PlayerHealth.Instances)
            {
                if (!IsLiving(player)) continue;
                Component vehicle = GetMountedVehicle(player);
                Vector3 position = vehicle != null ? vehicle.transform.position : player.transform.position;
                if (DepotSafeZone.Contains(position)) continue;
                int priority = TargetPriority(player, vehicle);
                float candidateDistance = (position - transform.position).sqrMagnitude;
                if (priority > bestPriority || (priority == bestPriority && candidateDistance < distance))
                {
                    nearest = player;
                    distance = candidateDistance;
                    bestPriority = priority;
                }
            }
            m_target = nearest;
            m_targetPriority = bestPriority;
            m_refreshAt = Time.time + Mathf.Max(0.05f, m_settings.TargetRefreshInterval);
        }

        private void FixedUpdate()
        {
            if (CouchGuys.Gameplay.Weapons.BalloonLiftEffect.IsLifted(this)) return;
            if (m_settings == null || !m_vehicle.IsServerInitialized) return;
            if (m_vehicle.IsDestroyed || m_vehicle.IsBatLaunched)
            { m_vehiclePhase = ThreatAttackPhase.Idle; m_telegraph?.CancelServer(); return; }
            if (m_patrol != null) { m_patrol.Drive(m_motor, m_settings); return; }
            if (UpdateRoadTravelServer()) return;
            if (UpdateVehicleRamServer()) return;
            if (m_telegraph != null && UpdateChargeServer()) return;
            Component vehicle = GetMountedVehicle(m_target);
            if (Time.time >= m_refreshAt || !IsLiving(m_target) ||
                TargetPriority(m_target, vehicle) != m_targetPriority)
            {
                RefreshTarget();
                vehicle = GetMountedVehicle(m_target);
            }

            Transform target = vehicle != null ? vehicle.transform : m_target != null ? m_target.transform
                : m_couch != null && m_couch.IsSpawned ? m_couch.transform : null;
            if (target == null)
            {
                m_motor.Stop(m_settings);
                m_telegraph?.CancelServer();
                return;
            }
            if (DepotSafeZone.Contains(target.position) || DepotSafeZone.Contains(transform.position))
            { m_motor.Stop(m_settings, true); m_telegraph?.CancelServer(); return; }
            Vector3 offset = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            if (vehicle != null)
            {
                if (DepotSafeZone.Intersects(transform.position, target.position))
                {
                    m_motor.Stop(m_settings, true);
                    return;
                }
                if (offset.magnitude <= m_settings.ChargeRange &&
                    Vector3.Angle(transform.forward, offset) <= 35f)
                {
                    m_vehiclePhase = ThreatAttackPhase.Committed;
                    m_vehiclePhaseEndsAt = Time.time + m_settings.VehicleRamDuration;
                    m_chargeDestination = transform.position + Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized *
                        (m_settings.VehicleRamSpeed * m_settings.VehicleRamDuration + 10f);
                    UpdateVehicleRamServer();
                    return;
                }
                float pursuitSteering = m_motor.Drive(m_settings, target.position,
                    m_settings.VehiclePursuitSpeed, 0f, Time.fixedDeltaTime);
                m_vehicle.UpdateRogueImpactsServer(pursuitSteering * 32f);
                return;
            }
            if (m_telegraph != null && offset.magnitude <= m_settings.ChargeRange &&
                Vector3.Angle(transform.forward, offset) <= 22f &&
                !DepotSafeZone.Intersects(transform.position, target.position))
            {
                Vector3 direction = offset.sqrMagnitude > .001f ? offset.normalized : transform.forward;
                m_chargeDestination = transform.position + direction * (m_settings.MaxSpeed * m_settings.ChargeDuration + 10f);
                m_telegraph.CommitServer(m_settings.ChargeDuration, target.position);
                UpdateChargeServer();
                return;
            }
            float steering = m_motor.Drive(m_settings, target.position,
                m_settings.MaxSpeed * (m_telegraph != null ? m_settings.ApproachSpeedMultiplier : 1f),
                0f, Time.fixedDeltaTime);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
        }

        private bool UpdateVehicleRamServer()
        {
            if (m_vehiclePhase == ThreatAttackPhase.Idle) return false;
            if (DepotSafeZone.Contains(transform.position) || DepotSafeZone.Intersects(transform.position,
                transform.position + m_body.linearVelocity * Time.fixedDeltaTime))
            {
                m_vehiclePhase = ThreatAttackPhase.Idle;
                m_motor.Stop(m_settings, true);
                return true;
            }
            if (Time.time >= m_vehiclePhaseEndsAt)
            {
                m_vehiclePhase = ThreatAttackPhase.Idle;
                return false;
            }
            float ramSteering = m_motor.Drive(m_settings, m_chargeDestination, m_settings.VehicleRamSpeed,
                0f, Time.fixedDeltaTime, true, true, m_settings.VehicleRamTurnSpeed);
            m_vehicle.UpdateRogueImpactsServer(ramSteering * 32f);
            return true;
        }

        private bool UpdateChargeServer()
        {
            if (m_telegraph.Phase == ThreatAttackPhase.Committed)
            {
                if (DepotSafeZone.Intersects(transform.position,
                    transform.position + m_body.linearVelocity * Time.fixedDeltaTime))
                {
                    m_motor.Stop(m_settings, true);
                    m_telegraph.CancelServer();
                    return true;
                }
                if (m_telegraph.Remaining <= 0f)
                {
                    // Reacquire/pursue in this physics step, without a stationary recovery phase.
                    m_telegraph.CancelServer();
                    return false;
                }
                float steering = m_motor.Drive(m_settings, m_chargeDestination, m_settings.MaxSpeed,
                    0f, Time.fixedDeltaTime, true, true, m_settings.ChargeTurnSpeed);
                m_vehicle.UpdateRogueImpactsServer(steering * 32f);
                return true;
            }
            return false;
        }
        internal void HandleStructureCollisionServer(Collision collision)
        {
            if (m_settings == null ||
                Time.time < m_structureDamageAt || collision.collider.isTrigger ||
                collision.collider.GetComponentInParent<PlayerHealth>() != null ||
                collision.collider.GetComponentInParent<ThiefHealth>() != null) return;
            // The truck owns this special collision on the server. Do not let
            // callback order destroy/freeze the rogue car before it can be launched.
            if (collision.collider.GetComponentInParent<GetawayTruckController>() != null) return;
            // TrafficVehicleController chooses exactly one wreck for a car collision.
            if (collision.collider.GetComponentInParent<TrafficVehicleController>() != null) return;
            float impactSpeed = 0f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                // Exclude road/terrain contact, including landings and road seams.
                if (Mathf.Abs(contact.normal.y) > 0.65f) continue;
                impactSpeed = Mathf.Max(impactSpeed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)));
            }
            if (impactSpeed <= 0f || impactSpeed < m_settings.MinimumDamagingCollisionSpeed) return;
            m_structureDamageAt = Time.time + 0.65f;
            m_vehicle.ApplyBulletDamageServer(impactSpeed * Mathf.Max(0f, m_settings.StructureCollisionDamageMultiplier));
        }

        private void OnDisable()
        {
            Instances.Remove(this);
            m_vehiclePhase = ThreatAttackPhase.Idle;
            if (m_vehicle != null && m_vehicle.IsServerInitialized) m_telegraph?.CancelServer();
        }
    }
}
