using System.Collections.Generic;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Player
{
    /// <summary>
    /// Server-authoritative teammate controller built on the original debug couch bot.
    /// It drives an unowned Player prefab through NavMesh navigation and the normal
    /// couch, weapon, health, animation, and NetworkTransform systems.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerCouchCarrier))]
    [RequireComponent(typeof(PlayerHealth))]
    [RequireComponent(typeof(NetworkObject))]
    [DisallowMultipleComponent]
    public sealed partial class DebugCouchBotController : MonoBehaviour
    {
        public enum DebugCarryBehaviour
        {
            Cooperative,
            Opposing,
            FixedDirection
        }

        public enum AiState
        {
            FollowPlayer,
            MoveToCouch,
            CarryCouch,
            MoveToSled,
            CarrySled,
            Combat,
            Dead,
            Revive,
            MoveToTrolley,
            HoldTrolley,
            ApproachVehicle,
            DriveVehicle,
            RideVehicle,
            CollectWeapon
        }

        private static readonly Dictionary<CouchCarryPoint, DebugCouchBotController>
            s_carryPointReservations = new();
        private static readonly Dictionary<SledGrabPoint, DebugCouchBotController>
            s_sledPointReservations = new();
        private static ThiefHealth[] s_cachedThieves;
        private static float s_nextThiefCacheRefreshTime;

        private NavMeshAgent m_agent;
        private CharacterController m_characterController;
        private PlayerCouchCarrier m_carrier;
        private PlayerHealth m_health;
        private PlayerWeaponController m_weapon;
        private NetworkObject m_networkObject;
        private DebugCouchBotSettings m_settings;
        private PlayerHealth m_leader;
        private CouchCarryController m_targetCouch;
        private CouchCarryPoint m_targetPoint;
        private SledController m_targetSled;
        private SledGrabPoint m_targetSledPoint;
        private ThiefHealth m_combatTarget;
        private Vector3 m_externalVelocity;
        private float m_vehicleImpactUntil;
        private float m_nextDestinationTime;
        private float m_nextGrabAttemptTime;
        private float m_nextEnemyScanTime;
        private float m_nextLeaderSearchTime;
        private int m_botIndex;
        private bool m_isInitialised;
        private bool m_weaponConfigured;
        private bool m_deadStateApplied;
        private bool m_usingConstrainedCarryMovement;
        private DebugCarryBehaviour m_carryBehaviour;
        private float m_verticalVelocity;

        public bool IsAiTeammate => m_isInitialised;
        public int BotIndex => m_botIndex;
        public AiState State { get; private set; } = AiState.FollowPlayer;
#if UNITY_EDITOR
        public Vector3? PlaytestDestination { get; set; }
#endif

        private void Awake()
        {
            ResolveReferences();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedCache()
        {
            s_reviveClaims.Clear();
            s_deliveryNavigation.Clear();
            s_carryPointReservations.Clear();
            s_sledPointReservations.Clear();
            s_cachedThieves = null;
            s_nextThiefCacheRefreshTime = 0f;
        }

        internal void Initialise(
            DebugCouchBotSettings settings,
            int botIndex,
            PlayerHealth leader,
            DebugCarryBehaviour carryBehaviour = DebugCarryBehaviour.Cooperative)
        {
            if (settings == null)
            {
                return;
            }

            ResolveReferences();
            m_settings = settings;
            m_botIndex = Mathf.Max(0, botIndex);
            m_leader = leader;
            m_carryBehaviour = carryBehaviour;
            if (!m_isInitialised) m_health.DamageReceivedServer += RecordDamage;
            m_isInitialised = true;
            enabled = true;
            ConfigureAgent();
        }

        internal void ApplyExternalImpulseServer(Vector3 impulse, bool vehicleImpact = false)
        {
            if (m_isInitialised && m_health != null && m_health.IsAlive)
            {
                if (vehicleImpact)
                {
                    m_externalVelocity = impulse;
                    m_vehicleImpactUntil = Time.time + 0.25f;
                }
                else m_externalVelocity += impulse;
            }
        }

        internal void ApplyGrapplePullServer(Vector3 direction, float acceleration, float speed, float deltaTime)
        {
            if (!m_isInitialised || m_health == null || !m_health.IsAlive) return;
            m_externalVelocity += direction * Mathf.Min(acceleration * deltaTime,
                Mathf.Max(0f, speed - Vector3.Dot(m_externalVelocity, direction)));
        }

        private bool m_grappleFlying;
        private bool m_grappleAgentWasEnabled;
        private float m_grappleFlightStartedAt;
        private float m_grappleFlightDrag;
        private float m_grappleFlightGravity;

        internal void ApplyTeammateThrowServer(Vector3 velocity)
        {
            // Match the player's -25 m/s² motor gravity while the bot is off the NavMesh.
            m_externalVelocity = Vector3.zero;
            ApplyGrappleFlickServer(velocity, velocity.magnitude, 2f, 25f / Mathf.Max(1f, -Physics.gravity.y));
        }

        internal void ApplyEnemyGrappleThrowServer(Vector3 velocity, float drag)
        {
            m_externalVelocity = Vector3.zero;
            ApplyGrappleFlickServer(velocity, velocity.magnitude, drag, 1f);
        }

        internal void ApplyGrappleFlickServer(Vector3 impulse, float maximumSpeed, float drag, float gravity)
        {
            if (!CanSimulate() || !m_health.IsAlive || m_characterController == null) return;
            if (!m_grappleFlying)
            {
                SetConstrainedCarryMovement(false);
                m_grappleAgentWasEnabled = m_supportAttached || (m_agent != null && m_agent.enabled);
            }
            m_grappleFlying = true;
            m_grappleFlightStartedAt = Time.time;
            m_grappleFlightDrag = drag;
            m_grappleFlightGravity = gravity;
            m_externalVelocity = Vector3.ClampMagnitude(m_externalVelocity + impulse, maximumSpeed);
            if (m_agent != null) m_agent.enabled = false;
            m_characterController.enabled = true;
        }

        private void UpdateGrappleFlight()
        {
            m_externalVelocity += Physics.gravity * (m_grappleFlightGravity * Time.deltaTime);
            CollisionFlags flags = m_characterController.Move(m_externalVelocity * Time.deltaTime);
            Vector3 horizontal = Vector3.ProjectOnPlane(m_externalVelocity, Vector3.up);
            m_externalVelocity += Vector3.MoveTowards(horizontal, Vector3.zero,
                m_grappleFlightDrag * Time.deltaTime) - horizontal;
            if ((flags & CollisionFlags.Above) != 0) m_externalVelocity.y = Mathf.Min(0f, m_externalVelocity.y);
            if ((flags & CollisionFlags.Below) == 0 || m_externalVelocity.y > 0f ||
                Time.time < m_grappleFlightStartedAt + 0.15f) return;
            m_externalVelocity.y = -2f;
            NavMeshHit landing = default;
            // Robot roots can be below ground when the capsule lands. Sample at its sole.
            Vector3 feet = transform.TransformPoint(m_characterController.center -
                Vector3.up * (m_characterController.height * .5f));
            if (m_grappleAgentWasEnabled && (!NavMesh.SamplePosition(feet, out landing,
                1f, m_agent.areaMask) || Mathf.Abs(landing.position.y - feet.y) > .5f)) return;
            m_grappleFlying = false;
            m_externalVelocity.y = 0f;
            m_verticalVelocity = 0f;
            if (m_grappleAgentWasEnabled)
            {
                transform.position = landing.position;
                m_agent.enabled = true;
                m_agent.Warp(landing.position);
            }
        }

        private void Update()
        {
            using var performanceScope = CouchGuys.Networking.PerformanceWorkload.Measure(CouchGuys.Networking.PerformanceWorkload.SystemId.TeammateAI, Time.frameCount);
            if (!CanSimulate())
            {
                return;
            }

            if (m_roleSettings != null && m_roleSettings.Role == AITeammateRole.Trolley &&
                (!m_health.IsAlive || m_health.IsKnockedDown || m_health.IsReturningToRing || m_grappleFlying || Time.time < m_vehicleImpactUntil))
                ReleaseTrolleyHelper();

            if (m_supportAttached && (!m_health.IsAlive || m_health.IsKnockedDown ||
                m_health.IsReturningToRing || m_grappleFlying || Time.time < m_vehicleImpactUntil))
                LeaveSupportVehicle(!m_grappleFlying && m_health.IsAlive);

            if (!m_weaponConfigured)
            {
                // PlayerWeaponController starts with an empty inventory.
                if (m_roleSettings == null || m_roleSettings.Role != AITeammateRole.HumanSupport)
                    m_weapon?.ConfigureAiWeaponServer(PlayerWeaponType.AssaultRifle);
                m_weaponConfigured = true;
            }

            if (!m_health.IsAlive)
            {
                EnterDeadState();
                return;
            }

            if (m_deadStateApplied) ConfigureAgent();
            m_deadStateApplied = false;
            if (m_health.IsReturningToRing)
            {
                StopAgent();
                m_externalVelocity = Vector3.zero;
                m_grappleFlying = false;
                return;
            }
            if (m_carrier.HeldByTeammate)
            {
                m_carrier.MoveHeldTeammate();
                return;
            }
            if (m_grappleFlying)
            {
                m_carrier.SetDebugBotMovementIntentServer(Vector3.zero);
                UpdateGrappleFlight();
                return;
            }
            if (m_health.IsKnockedDown || Time.time < m_vehicleImpactUntil)
            {
                State = AiState.FollowPlayer;
                m_carrier.SetDebugBotMovementIntentServer(Vector3.zero);
                StopAgent();
                SetConstrainedCarryMovement(false);
                ApplyKnockback();
                return;
            }

#if UNITY_EDITOR
            if (PlaytestDestination is Vector3 waypoint)
            {
                if (m_supportAttached) LeaveSupportVehicle();
                if (m_roleSettings != null && m_roleSettings.Role == AITeammateRole.Trolley)
                    ReleaseTrolleyHelper();
                ApproachVehicle(waypoint);
                ApplyKnockback();
                UpdateFacing();
                return;
            }
#endif
            if (m_vehicleDrivingSettings != null && m_roleSettings != null &&
                m_roleSettings.Role == AITeammateRole.HumanSupport)
            {
                ResolveLivingLeader();
                if (TickVehicleSupport()) return;
            }
            else if (m_supportAttached) LeaveSupportVehicle();

            if (m_roleSettings != null && m_roleSettings.Role == AITeammateRole.Grabber)
            {
                TickGrabber();
                return;
            }

            if (TickRoleBehaviour())
            {
                ApplyKnockback();
                UpdateFacing();
                return;
            }

            ResolveLivingLeader();
            SledController leaderSled = GetLeaderSled();
            CouchCarryController leaderCouch = GetLeaderCouch();
            if (leaderSled != null)
            {
                m_combatTarget = null;
                m_targetCouch = null;
                ReleaseTargetPointReservation();
                m_targetPoint = null;
                if (m_carrier.IsCarrying && m_carrier.GetCarriedSledServer() != leaderSled)
                    m_carrier.ReleaseForAiServer();
                m_targetSled = leaderSled;
                State = m_carrier.GetCarriedSledServer() == leaderSled
                    ? AiState.CarrySled
                    : AiState.MoveToSled;
            }
            else if (leaderCouch != null)
            {
                m_targetSled = null;
                ReleaseTargetSledPointReservation();
                m_targetSledPoint = null;
                m_combatTarget = null;
                if (m_carrier.IsCarrying)
                {
                    if (m_carrier.GetCarriedCouchServer() != leaderCouch)
                    {
                        m_carrier.ReleaseForAiServer();
                        m_targetPoint = null;
                        State = AiState.MoveToCouch;
                    }
                    else
                    {
                        State = AiState.CarryCouch;
                    }
                }
                else
                {
                    m_targetCouch = leaderCouch;
                    State = AiState.MoveToCouch;
                }
            }
            else
            {
                m_targetCouch = null;
                m_targetSled = null;
                ReleaseTargetPointReservation();
                ReleaseTargetSledPointReservation();
                m_targetPoint = null;
                m_targetSledPoint = null;
                if (m_carrier.IsCarrying)
                {
                    m_carrier.ReleaseForAiServer();
                }

                RefreshCombatTarget();
                State = m_combatTarget != null ? AiState.Combat : AiState.FollowPlayer;
            }

            switch (State)
            {
                case AiState.MoveToCouch:
                    TickMoveToCouch();
                    break;
                case AiState.CarryCouch:
                    TickCarryCouch();
                    break;
                case AiState.MoveToSled:
                    TickMoveToSled();
                    break;
                case AiState.CarrySled:
                    TickCarrySled();
                    break;
                case AiState.Combat:
                    TickCombat();
                    break;
                default:
                    TickFollowPlayer();
                    break;
            }

            ApplyKnockback();
            UpdateFacing();
        }

        private bool CanSimulate()
        {
            return m_isInitialised && m_settings != null && m_networkObject != null &&
                   m_networkObject.IsServerInitialized && !m_networkObject.Owner.IsValid &&
                   m_health != null && m_carrier != null && m_agent != null;
        }

        private void TickGrabber()
        {
            // Keep the original requester as the target even while they respawn.
            if (m_carrier.HoldingTeammate || m_leader == null || !m_leader.IsSpawned || !m_leader.IsAlive)
            {
                StopAgent();
                return;
            }
            Vector3 delta = m_leader.transform.position - transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (flat.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 540f * Time.deltaTime);
            if (delta.sqrMagnitude <= m_carrier.TeammateRange * m_carrier.TeammateRange &&
                m_carrier.TryGrabTeammateServer(m_leader.GetComponent<PlayerCouchCarrier>()))
                StopAgent();
            else SetDestination(m_leader.transform.position, m_settings.ApproachSpeed, 1.3f);
        }

        private void TickFollowPlayer()
        {
            SetConstrainedCarryMovement(false);
            m_carrier.SetDebugBotMovementIntentServer(Vector3.zero);
            if (m_leader == null)
            {
                StopAgent();
                return;
            }

            Vector3 localOffset = m_botIndex switch
            {
                0 => new Vector3(-1f, 0f, -1f),
                1 => new Vector3(1f, 0f, -1f),
                _ => new Vector3(0f, 0f, -1.6f)
            };
            localOffset *= m_roleSettings != null ? m_roleSettings.FollowDistance : m_settings.FollowDistance;
            Vector3 destination = m_leader.transform.position +
                                  m_leader.transform.TransformDirection(localOffset);
            SetDestination(destination, m_settings.ApproachSpeed, m_settings.FollowDistance * 0.45f);
        }

        private void TickMoveToCouch()
        {
            SetConstrainedCarryMovement(false);
            if (m_targetCouch == null || !m_targetCouch.IsSpawned)
            {
                m_targetPoint = null;
                StopAgent();
                return;
            }

            if (!IsTargetPointValid())
            {
                ReleaseTargetPointReservation();
                m_targetPoint = FindAvailablePoint(m_targetCouch);
            }

            if (m_targetPoint == null)
            {
                Vector3 waitingOffset = Quaternion.Euler(0f, m_botIndex * 120f, 0f) *
                                        (Vector3.back * 2f);
                SetDestination(
                    m_targetCouch.transform.position + waitingOffset,
                    m_settings.ApproachSpeed,
                    0.75f);
                return;
            }

            Vector3 standPosition = CalculateStandPosition(m_targetPoint);
            SetDestination(standPosition, m_settings.ApproachSpeed, 0.15f);
            float grabDistance = m_roleSettings != null ? m_roleSettings.CouchInteractionDistance : Mathf.Max(0.7f, m_settings.PointStandOff + 0.45f);
            if (Vector3.ProjectOnPlane(transform.position - standPosition, Vector3.up).sqrMagnitude <= grabDistance * grabDistance)
                FaceDirection(m_targetCouch.CouchRigidbody.worldCenterOfMass - transform.position);
            if (Vector3.ProjectOnPlane(transform.position - standPosition, Vector3.up).sqrMagnitude <= grabDistance * grabDistance &&
                Time.unscaledTime >= m_nextGrabAttemptTime)
            {
                bool grabbed = m_carrier.TryGrabPointForDebugBotServer(
                    m_targetCouch,
                    m_targetPoint.PointIndex);
                m_nextGrabAttemptTime = Time.unscaledTime + m_settings.RetryDelay;
                if (grabbed)
                {
                    ReleaseTargetPointReservation();
                    State = AiState.CarryCouch;
                }
                else
                {
                    ReleaseTargetPointReservation();
                    m_targetPoint = null;
                }
            }
        }

        private void TickCarryCouch()
        {
            CouchCarryController couch = m_carrier.GetCarriedCouchServer();
            if (couch == null || couch != (m_autonomousCarry ? m_targetCouch : GetLeaderCouch()))
            {
                m_carrier.ReleaseForAiServer();
                m_targetPoint = null;
                State = AiState.FollowPlayer;
                SetConstrainedCarryMovement(false);
                return;
            }

            Vector3 movementIntent = ResolveCarryMovementIntent(
                m_carryBehaviour,
                m_autonomousCarry ? GetDeliveryMovementIntent(couch) : GetLeaderMovementIntent(),
                m_settings.ConfiguredDirection);
            m_carrier.SetDebugBotMovementIntentServer(movementIntent);

            CouchCarryPoint point = couch.GetPoint(m_carrier.CarriedPointIndex);
            if (point == null)
            {
                m_carrier.ReleaseForAiServer();
                SetConstrainedCarryMovement(false);
                return;
            }

            if (m_roleSettings != null && Vector3.ProjectOnPlane(point.transform.position - transform.position,
                Vector3.up).magnitude > couch.MaxCarryDistance + m_roleSettings.FollowDistance)
            {
                m_carrier.ReleaseForAiServer();
                m_targetPoint = null;
                State = AiState.MoveToCouch;
                SetConstrainedCarryMovement(false);
                return;
            }

            m_targetPoint = point;
            float speed = m_settings.CarryingSpeed *
                          m_carrier.CalculateCarryingSpeedMultiplier(couch);
            ApplyConstrainedCarryMovement(movementIntent, speed);
        }

        private void TickMoveToSled()
        {
            SetConstrainedCarryMovement(false);
            if (m_targetSled == null || !m_targetSled.IsSpawned)
            {
                m_targetSledPoint = null;
                StopAgent();
                return;
            }
            if (m_targetSledPoint == null || m_targetSledPoint.Sled != m_targetSled ||
                !m_targetSledPoint.IsAvailable)
            {
                ReleaseTargetSledPointReservation();
                m_targetSledPoint = FindAvailableSledPoint(m_targetSled);
            }
            if (m_targetSledPoint == null)
            {
                SetDestination(m_targetSled.transform.position - m_targetSled.transform.forward * 2f,
                    m_settings.ApproachSpeed, 0.75f);
                return;
            }

            Vector3 standPosition = CalculateSledStandPosition(m_targetSledPoint);
            SetDestination(standPosition, m_settings.ApproachSpeed, 0.15f);
            float grabDistance = Mathf.Max(0.7f, m_settings.PointStandOff + 0.45f);
            if ((transform.position - standPosition).sqrMagnitude <= grabDistance * grabDistance &&
                Time.unscaledTime >= m_nextGrabAttemptTime)
            {
                bool grabbed = m_carrier.TryGrabSledPointForDebugBotServer(
                    m_targetSled, m_targetSledPoint.PointIndex);
                m_nextGrabAttemptTime = Time.unscaledTime + m_settings.RetryDelay;
                if (grabbed)
                {
                    ReleaseTargetSledPointReservation();
                    State = AiState.CarrySled;
                }
                else
                {
                    ReleaseTargetSledPointReservation();
                    m_targetSledPoint = null;
                }
            }
        }

        private void TickCarrySled()
        {
            SledController sled = m_carrier.GetCarriedSledServer();
            if (sled == null || sled != GetLeaderSled())
            {
                m_carrier.ReleaseForAiServer();
                m_targetSledPoint = null;
                State = AiState.FollowPlayer;
                SetConstrainedCarryMovement(false);
                return;
            }
            Vector3 movementIntent = ResolveCarryMovementIntent(
                m_carryBehaviour,
                GetLeaderMovementIntent(),
                m_settings.ConfiguredDirection);
            m_carrier.SetDebugBotMovementIntentServer(movementIntent);
            SledGrabPoint point = sled.GetPoint(m_carrier.CarriedPointIndex);
            if (point == null)
            {
                m_carrier.ReleaseForAiServer();
                SetConstrainedCarryMovement(false);
                return;
            }
            m_targetSledPoint = point;
            ApplyConstrainedCarryMovement(
                movementIntent,
                m_settings.CarryingSpeed * sled.CalculateCarrierMovementSpeedMultiplier());
        }

        private void TickCombat()
        {
            SetConstrainedCarryMovement(false);
            if (!IsCombatTargetValid(m_combatTarget))
            {
                m_combatTarget = null;
                State = AiState.FollowPlayer;
                StopAgent();
                return;
            }

            Vector3 offset = Vector3.ProjectOnPlane(
                m_combatTarget.transform.position - transform.position,
                Vector3.up);
            float combatRange = m_settings.CombatRange;
            bool melee = m_weapon != null && (!m_weapon.HasEquippedWeapon ||
                m_weapon.EquippedWeapon == PlayerWeaponType.BaseballBat);
            if (melee) combatRange = m_weapon.AiMeleeRange;
            else if (m_weapon != null) combatRange = Mathf.Min(combatRange, m_weapon.CurrentWeaponRange);
            if (offset.sqrMagnitude > combatRange * combatRange)
            {
                SetDestination(
                    m_combatTarget.transform.position,
                    m_settings.ApproachSpeed,
                    combatRange * 0.8f);
                return;
            }

            StopAgent();
            FaceDirection(offset);
            if (melee)
            {
                if (Vector3.Dot(transform.forward, offset.normalized) > .8f)
                    m_weapon.AttackMeleeForAiServer();
                return;
            }
            m_weapon?.TryFireAtThiefServer(m_combatTarget);
        }

        private void RefreshCombatTarget()
        {
            if (IsCombatTargetValid(m_combatTarget) &&
                (m_combatTarget.transform.position - transform.position).sqrMagnitude <=
                m_settings.EnemyDetectionRadius * m_settings.EnemyDetectionRadius)
            {
                return;
            }

            m_combatTarget = null;
            if (Time.unscaledTime < m_nextEnemyScanTime)
            {
                return;
            }

            m_nextEnemyScanTime = Time.unscaledTime + m_settings.EnemyDetectionInterval;
            ThiefHealth[] thieves = GetCachedThieves();
            float bestDistance = m_settings.EnemyDetectionRadius * m_settings.EnemyDetectionRadius;
            for (int index = 0; index < thieves.Length; index++)
            {
                ThiefHealth thief = thieves[index];
                if (!IsCombatTargetValid(thief))
                {
                    continue;
                }

                float distance = (thief.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    m_combatTarget = thief;
                }
            }
        }

        private ThiefHealth[] GetCachedThieves()
        {
            if (s_cachedThieves == null || Time.unscaledTime >= s_nextThiefCacheRefreshTime)
            {
                s_cachedThieves = FindObjectsByType<ThiefHealth>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
                s_nextThiefCacheRefreshTime =
                    Time.unscaledTime + m_settings.EnemyDetectionInterval;
            }

            return s_cachedThieves;
        }

        private static bool IsCombatTargetValid(ThiefHealth target)
        {
            return target != null && target.isActiveAndEnabled && target.IsAlive &&
                   target.NetworkObject != null && target.NetworkObject.IsSpawned;
        }

        private CouchCarryPoint FindAvailablePoint(CouchCarryController couch)
        {
            for (int offset = 0; offset < CouchCarryController.MaximumCarryPoints; offset++)
            {
                int pointIndex = (m_botIndex + 1 + offset) %
                                 CouchCarryController.MaximumCarryPoints;
                CouchCarryPoint point = couch.GetPoint(pointIndex);
                if (point == null || !point.IsAvailable)
                {
                    continue;
                }

                if (s_carryPointReservations.TryGetValue(point, out DebugCouchBotController owner) &&
                    owner != null && owner != this && owner.m_health != null &&
                    owner.m_health.IsAlive)
                {
                    continue;
                }

                s_carryPointReservations[point] = this;
                return point;
            }

            return null;
        }

        private SledGrabPoint FindAvailableSledPoint(SledController sled)
        {
            for (int offset = 0; offset < SledController.MaximumGrabPoints; offset++)
            {
                int pointIndex = (m_botIndex + 1 + offset) % SledController.MaximumGrabPoints;
                SledGrabPoint point = sled.GetPoint(pointIndex);
                if (point == null || !point.IsAvailable) continue;
                if (s_sledPointReservations.TryGetValue(point, out DebugCouchBotController owner) &&
                    owner != null && owner != this && owner.m_health != null && owner.m_health.IsAlive)
                    continue;
                s_sledPointReservations[point] = this;
                return point;
            }
            return null;
        }

        private void ReleaseTargetPointReservation()
        {
            if (m_targetPoint != null &&
                s_carryPointReservations.TryGetValue(
                    m_targetPoint,
                    out DebugCouchBotController owner) &&
                owner == this)
            {
                s_carryPointReservations.Remove(m_targetPoint);
            }
        }

        private void ReleaseTargetSledPointReservation()
        {
            if (m_targetSledPoint != null &&
                s_sledPointReservations.TryGetValue(m_targetSledPoint, out DebugCouchBotController owner) &&
                owner == this)
                s_sledPointReservations.Remove(m_targetSledPoint);
        }

        private bool IsTargetPointValid()
        {
            return m_targetPoint != null && m_targetPoint.Couch == m_targetCouch &&
                   m_targetPoint.IsAvailable;
        }

        private Vector3 CalculateStandPosition(CouchCarryPoint point)
        {
            Vector3 awayFromCouch = Vector3.ProjectOnPlane(
                point.transform.position - point.Couch.CouchRigidbody.worldCenterOfMass,
                Vector3.up);
            if (awayFromCouch.sqrMagnitude < 0.001f)
            {
                awayFromCouch = -point.Couch.transform.forward;
            }

            float standOff = Mathf.Min(
                m_settings.PointStandOff,
                point.Couch.MaxCarryDistance);
            return point.transform.position + awayFromCouch.normalized * standOff;
        }

        private Vector3 CalculateSledStandPosition(SledGrabPoint point)
        {
            Vector3 away = Vector3.ProjectOnPlane(
                point.transform.position - point.Sled.SledRigidbody.worldCenterOfMass, Vector3.up);
            if (away.sqrMagnitude < 0.001f) away = -point.Sled.transform.forward;
            float standOff = Mathf.Min(m_settings.PointStandOff, point.Sled.MaxGrabDistance);
            return point.transform.position + away.normalized * standOff;
        }

        private void SetDestination(Vector3 destination, float speed, float stoppingDistance)
        {
            if (!m_agent.enabled)
            {
                return;
            }

            if (!m_agent.isOnNavMesh &&
                NavMesh.SamplePosition(
                    transform.position,
                    out NavMeshHit currentHit,
                    8f,
                    m_agent.areaMask))
            {
                m_agent.Warp(currentHit.position);
            }

            if (!m_agent.isOnNavMesh)
            {
                return;
            }

            m_agent.speed = Mathf.Max(0.1f, speed);
            m_agent.stoppingDistance = Mathf.Max(0.05f, stoppingDistance);
            if (Time.unscaledTime < m_nextDestinationTime)
            {
                return;
            }

            m_nextDestinationTime =
                Time.unscaledTime + m_settings.DestinationUpdateInterval;
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 3f, m_agent.areaMask))
            {
                m_agent.isStopped = false;
                m_agent.SetDestination(hit.position);
            }
        }

        internal void SetRingRecoveryPositionServer(Vector3 position)
        {
            m_externalVelocity = Vector3.zero;
            m_verticalVelocity = 0f;
            if (m_agent != null && m_agent.enabled) m_agent.Warp(position);
        }

        private void StopAgent()
        {
            if (m_agent != null && m_agent.enabled && m_agent.isOnNavMesh)
            {
                m_agent.isStopped = true;
                m_agent.ResetPath();
            }
        }

        internal static Vector3 ResolveCarryMovementIntent(
            DebugCarryBehaviour behaviour,
            Vector3 leaderIntent,
            Vector3 fixedDirection)
        {
            Vector3 intent = behaviour switch
            {
                DebugCarryBehaviour.Opposing => -leaderIntent,
                DebugCarryBehaviour.FixedDirection => fixedDirection,
                _ => leaderIntent
            };
            return Vector3.ClampMagnitude(Vector3.ProjectOnPlane(intent, Vector3.up), 1f);
        }

        private Vector3 GetLeaderMovementIntent()
        {
            return m_leader != null &&
                   m_leader.TryGetComponent(out PlayerCouchCarrier leaderCarrier)
                ? leaderCarrier.GetServerMovementIntent()
                : Vector3.zero;
        }

        private void ApplyConstrainedCarryMovement(Vector3 movementIntent, float speed)
        {
            SetConstrainedCarryMovement(true);
            if (m_characterController == null ||
                !m_carrier.TryGetCarryMovementConstraint(
                    out Transform anchor,
                    out Vector3 outwardDirection,
                    out float minimumDistance,
                    out float comfortableDistance,
                    out float maximumDistance,
                    out float inwardSpeedMultiplier,
                    out _))
            {
                return;
            }

            Vector3 constrainedMovement = ThirdPersonPlayerController.ApplyDirectionalResistance(
                movementIntent,
                transform.position,
                anchor.position,
                outwardDirection,
                minimumDistance,
                comfortableDistance,
                maximumDistance,
                inwardSpeedMultiplier,
                out _);

            if (m_characterController.isGrounded && m_verticalVelocity < 0f)
            {
                m_verticalVelocity = -2f;
            }
            else
            {
                m_verticalVelocity = Mathf.Max(
                    m_verticalVelocity + Physics.gravity.y * Time.deltaTime,
                    -50f);
            }

            Vector3 displacement = constrainedMovement * Mathf.Max(0f, speed) * Time.deltaTime;
            displacement.y = m_verticalVelocity * Time.deltaTime;
            Vector3 attachmentCorrection = ThirdPersonPlayerController.CalculateAttachmentCorrection(
                transform.position + displacement,
                anchor.position,
                outwardDirection,
                minimumDistance,
                maximumDistance);
            m_characterController.Move(displacement + attachmentCorrection);
            if (m_agent != null && m_agent.enabled)
            {
                m_agent.nextPosition = transform.position;
            }
        }

        private void SetConstrainedCarryMovement(bool constrained)
        {
            if (m_agent == null || !m_agent.enabled || m_usingConstrainedCarryMovement == constrained)
            {
                return;
            }

            m_usingConstrainedCarryMovement = constrained;
            if (constrained)
            {
                StopAgent();
                m_agent.updatePosition = false;
                m_agent.nextPosition = transform.position;
                return;
            }

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit resume, 3f, m_agent.areaMask))
                m_agent.Warp(resume.position);
            else
                m_agent.nextPosition = transform.position;
            m_agent.updatePosition = true;
            m_verticalVelocity = 0f;
        }

        private void UpdateFacing()
        {
            if (State == AiState.MoveToCouch && m_targetCouch != null && m_targetPoint != null &&
                Vector3.ProjectOnPlane(transform.position - CalculateStandPosition(m_targetPoint), Vector3.up).sqrMagnitude <=
                Mathf.Pow(m_roleSettings != null ? m_roleSettings.CouchInteractionDistance : 1f, 2f))
            {
                FaceDirection(m_targetCouch.CouchRigidbody.worldCenterOfMass - transform.position);
                return;
            }
            // Carry orientation always wins over navigation/combat facing. Human
            // carriers face their current anchor through ThirdPersonPlayerController;
            // server-driven teammates resolve that exact same anchor here.
            if (m_carrier != null && m_carrier.IsCarrying)
            {
                if (m_carrier.TryGetCarryFacingDirection(out Vector3 carryFacing))
                {
                    FaceDirection(carryFacing);
                }

                // Never fall through to desiredVelocity while attached, even during
                // a one-frame point/state transition. That fallback caused free spins.
                return;
            }

            if (State == AiState.Combat && m_combatTarget != null)
            {
                FaceDirection(m_combatTarget.transform.position - transform.position);
            }
            else if (m_agent != null && m_agent.enabled)
            {
                FaceDirection(m_agent.desiredVelocity);
            }
        }

        private void FaceDirection(Vector3 direction)
        {
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                Quaternion.LookRotation(direction.normalized, Vector3.up),
                m_settings.TurnSpeed * Time.deltaTime);
        }

        private void ApplyKnockback()
        {
            if (m_externalVelocity.sqrMagnitude < 0.0001f)
            {
                return;
            }

            if (m_usingConstrainedCarryMovement && m_characterController != null)
            {
                m_characterController.Move(m_externalVelocity * Time.deltaTime);
                if (m_agent != null && m_agent.enabled)
                {
                    m_agent.nextPosition = transform.position;
                }
            }
            else if (m_agent != null && m_agent.enabled && m_agent.isOnNavMesh)
            {
                m_agent.Move(m_externalVelocity * Time.deltaTime);
            }

            m_externalVelocity = Vector3.MoveTowards(
                m_externalVelocity,
                Vector3.zero,
                8f * Time.deltaTime);
        }

        private CouchCarryController GetLeaderCouch()
        {
            if (m_leader == null || !m_leader.IsAlive ||
                !m_leader.TryGetComponent(out PlayerCouchCarrier carrier))
            {
                return null;
            }

            return carrier.GetCarriedCouchServer();
        }

        private SledController GetLeaderSled()
        {
            if (m_leader == null || !m_leader.IsAlive ||
                !m_leader.TryGetComponent(out PlayerCouchCarrier carrier)) return null;
            return carrier.GetCarriedSledServer();
        }

        private void ResolveLivingLeader()
        {
            if (m_leader != null && m_leader.IsAlive && !m_leader.IsAiTeammate)
            {
                return;
            }

            if (Time.unscaledTime < m_nextLeaderSearchTime)
            {
                return;
            }

            m_nextLeaderSearchTime = Time.unscaledTime + 1f;
            PlayerHealth[] players = FindObjectsByType<PlayerHealth>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            float bestDistance = float.PositiveInfinity;
            m_leader = null;
            for (int index = 0; index < players.Length; index++)
            {
                PlayerHealth player = players[index];
                if (player == null || !player.IsAlive || player.IsAiTeammate ||
                    player.NetworkObject == null || !player.NetworkObject.IsSpawned ||
                    !player.Owner.IsValid)
                {
                    continue;
                }

                float distance = (player.transform.position - transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    m_leader = player;
                }
            }
        }

        private void EnterDeadState()
        {
            ReleaseReviveClaim();
            State = AiState.Dead;
            if (m_deadStateApplied)
            {
                return;
            }

            m_deadStateApplied = true;
            m_carrier.SetDebugBotMovementIntentServer(Vector3.zero);
            m_carrier.ReleaseForAiServer();
            m_combatTarget = null;
            m_targetCouch = null;
            m_targetSled = null;
            ReleaseTargetPointReservation();
            ReleaseTargetSledPointReservation();
            m_targetPoint = null;
            m_targetSledPoint = null;
            StopAgent();
            SetConstrainedCarryMovement(false);
            if (m_agent != null)
            {
                m_agent.enabled = false;
            }
        }

        private void OnDestroy()
        {
            ReleaseTrolleyHelper(false);
            if (m_health != null) m_health.DamageReceivedServer -= RecordDamage;
            ReleaseReviveClaim();
            if (m_isInitialised)
            {
                m_carrier?.ReleaseForAiServer();
            }
            ReleaseTargetPointReservation();
            ReleaseTargetSledPointReservation();
        }

        internal void PrepareForDebugDespawnServer()
        {
            if (m_supportAttached) LeaveSupportVehicle(false);
            ReleaseTrolleyHelper(false);
            m_carrier?.SetDebugBotMovementIntentServer(Vector3.zero);
            m_carrier?.ReleaseForAiServer();
            ReleaseTargetPointReservation();
            ReleaseTargetSledPointReservation();
            StopAgent();
            SetConstrainedCarryMovement(false);
        }

        private void ConfigureAgent()
        {
            m_agent = GetComponent<NavMeshAgent>();
            if (m_agent == null)
            {
                Debug.LogError("AI teammate requires a NavMeshAgent.", this);
                enabled = false;
                return;
            }

            m_characterController = GetComponent<CharacterController>();
            m_agent.radius = m_characterController != null
                ? Mathf.Max(0.1f, m_characterController.radius)
                : 0.4f;
            m_agent.height = m_characterController != null
                ? Mathf.Max(0.5f, m_characterController.height)
                : 1.8f;
            m_agent.baseOffset = 0f;
            m_agent.speed = m_settings.ApproachSpeed;
            m_agent.angularSpeed = m_settings.TurnSpeed;
            m_agent.acceleration = 18f;
            m_agent.autoBraking = true;
            m_agent.updateRotation = false;
            m_agent.updatePosition = true;
            m_agent.enabled = true;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                m_agent.Warp(hit.position);
            }
        }

        private void ResolveReferences()
        {
            m_carrier ??= GetComponent<PlayerCouchCarrier>();
            m_health ??= GetComponent<PlayerHealth>();
            m_weapon ??= GetComponent<PlayerWeaponController>();
            m_networkObject ??= GetComponent<NetworkObject>();
        }
    }
}
