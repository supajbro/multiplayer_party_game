using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.ProceduralGeneration;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CouchGuys.Player
{
    /// <summary>Server-authoritative teammate using shared combat, cargo and truck systems.</summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(PlayerHealth), typeof(PlayerWeaponController))]
    [DisallowMultipleComponent]
    public sealed partial class WheelieController : NetworkBehaviour
    {
        public struct CombatState
        {
            public bool Engaged, Reloading;
            public Vector3 AimPoint;
            public int Magazine, Reserve;
        }

        [SerializeField] private WheelieSettings m_settings;
        [SerializeField] private NavMeshAgent m_agent;
        [SerializeField] private PlayerHealth m_health;
        [SerializeField] private PlayerWeaponController m_weapon;
        private readonly SyncVar<NetworkObject> m_assignedPlayer = new();
        private readonly SyncVar<int> m_squadId = new();
        private readonly SyncVar<int> m_memberIndex = new();
        private readonly SyncVar<CombatState> m_combat = new();
        private NetworkObject m_pendingLeader;
        private int m_pendingSquad, m_pendingMember;
        private PlayerWeaponType m_startingWeapon;
        private bool m_weaponReady;
        private ThiefHealth m_target;
        private float m_reactAt, m_nextScan, m_nextDestination, m_nextPublish, m_deadAt = float.PositiveInfinity;
        private Vector3 m_impulse;
        private NavMeshPath m_path;
        private bool m_movingOffNavMesh;
        private float m_verticalSpeed, m_nextPillowBounce;
        private readonly RaycastHit[] m_moveHits = new RaycastHit[24];
        private const float CollisionSkin = .02f;
        private static int s_squadSequence;
        private static readonly List<WheelieController> s_instances = new();
        private static ThiefHealth[] s_thieves;
        private static float s_refreshThieves;
        public static IReadOnlyList<WheelieController> Instances => s_instances;
        public WheelieSettings Settings => m_settings;
        public NetworkObject AssignedPlayer => m_assignedPlayer.Value;
        public int SquadId => m_squadId.Value;
        public int MemberIndex => IsSpawned ? m_memberIndex.Value : m_pendingMember;
        internal int InitialMemberIndex => m_pendingMember;
        public CombatState Combat => m_combat.Value;
        public ThiefHealth ServerTarget => m_target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() { s_instances.Clear(); s_thieves = null; s_refreshThieves = 0f; s_squadSequence = 0; }
        internal static int NextSquadId() => ++s_squadSequence;

        internal void Initialise(NetworkObject leader, int squad, int member, PlayerWeaponType weapon, bool courier)
        {
            m_pendingLeader = leader; m_pendingSquad = squad; m_pendingMember = member; m_startingWeapon = weapon;
            m_pendingCourier = courier;
            m_verticalSpeed = 0f;
            m_nextPillowBounce = 0f;
        }

        private void Awake()
        {
            m_agent ??= GetComponent<NavMeshAgent>(); m_health ??= GetComponent<PlayerHealth>();
            m_weapon ??= GetComponent<PlayerWeaponController>(); m_path = new NavMeshPath();
            m_agent.enabled = false;
            if (m_settings != null && TryGetComponent(out CapsuleCollider capsule))
            { capsule.radius = m_settings.AgentRadius; capsule.height = m_settings.AgentHeight; capsule.center = Vector3.up * m_settings.AgentHeight * .5f; }
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (m_settings == null || m_pendingLeader == null) { ServerManager.Despawn(NetworkObject); return; }
            m_courier.Value = m_pendingCourier;
            m_assignedPlayer.Value = m_pendingLeader; m_squadId.Value = m_pendingSquad; m_memberIndex.Value = m_pendingMember;
            m_agent.radius = m_settings.AgentRadius; m_agent.height = m_settings.AgentHeight;
            m_agent.baseOffset = 0f; m_agent.updateRotation = false; m_agent.updatePosition = true;
            m_agent.speed = m_settings.MovementSpeed; m_agent.acceleration = m_settings.Acceleration;
            m_agent.angularSpeed = m_settings.TurningSpeed; m_agent.autoBraking = true;
            m_agent.avoidancePriority = 35 + (m_pendingSquad * m_settings.SquadSize + m_pendingMember) % 40;
            m_agent.enabled = !m_movingOffNavMesh;
            if (m_agent.enabled) m_agent.Warp(transform.position);
            m_nextScan = Time.time + m_pendingMember * m_settings.EnemyScanInterval / m_settings.SquadSize;
            s_instances.Add(this);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized) m_agent.enabled = false;
        }
        public override void OnStopServer() { ReleaseAssistanceServer(); s_instances.Remove(this); base.OnStopServer(); }
        private void OnDestroy() => s_instances.Remove(this);

        private void Update()
        {
            if (IsClientInitialized && IsCourier) UpdateChant();
            if (!IsServerInitialized || !IsSpawned || m_settings == null) return;
            NetworkObject leader = AssignedPlayer;
            // Never reassign to a nearer player after disconnect/despawn.
            if (!IsCourier && (leader == null || !leader.IsSpawned)) { ServerManager.Despawn(NetworkObject); return; }
            if (!m_weaponReady && m_health.IsAlive)
            { m_weapon.ConfigureAiWeaponServer(m_startingWeapon); m_weaponReady = true; }
            if (!m_health.IsAlive)
            {
                ReleaseAssistanceServer();
                Stop(); m_target = null;
                if (float.IsPositiveInfinity(m_deadAt)) m_deadAt = Time.time + m_settings.CorpseLifetime;
                Publish(false, transform.position);
                if (Time.time >= m_deadAt) ServerManager.Despawn(NetworkObject);
                return;
            }
            m_deadAt = float.PositiveInfinity;
            if (m_movingOffNavMesh)
            {
                m_target = null;
                Publish(false, transform.position);
                return;
            }
            if (m_health.IsKnockedDown || m_health.IsReturningToRing)
            { ReleaseAssistanceServer(); Stop(); ApplyImpulse(); Publish(false, transform.position); return; }
            if (IsCourier)
            {
                TickCourierServer();
                ApplyImpulse();
                Publish(m_target != null, m_target != null
                    ? m_target.transform.position + Vector3.up * m_settings.HostileAimHeight
                    : transform.position + transform.forward);
                return;
            }
            if (TickAssistanceServer(leader))
            { m_target = null; Publish(false, transform.position + transform.forward); return; }
            if (!m_agent.enabled || !m_agent.isOnNavMesh) return;
            Vector3 leaderPosition = leader.transform.position;
            if (Time.time >= m_nextScan)
            {
                m_nextScan = Time.time + m_settings.EnemyScanInterval;
                ScanEnemies(leaderPosition);
            }
            bool engaged = IsValidTarget(m_target, leaderPosition) &&
                Vector3.Distance(transform.position, leaderPosition) <= m_settings.MaximumDistanceFromLeader;
            Vector3 aim = engaged ? m_target.transform.position + Vector3.up * m_settings.HostileAimHeight : transform.position + transform.forward;
            if (engaged)
            {
                float range = Mathf.Min(m_settings.MaximumEngagementDistance, m_weapon.CurrentWeaponRange);
                bool sight = m_weapon.HasWheelieLineOfSight(m_target);
                float distance = Vector3.Distance(transform.position, m_target.transform.position);
                if (distance > range * m_settings.PreferredWeaponRangeFraction || !sight)
                {
                    Vector3 direction = Vector3.ProjectOnPlane(transform.position - m_target.transform.position, Vector3.up).normalized;
                    SetDestination(m_target.transform.position + direction * (range * m_settings.PreferredWeaponRangeFraction), leaderPosition);
                }
                else Stop();
                TurnTowards(aim - transform.position);
                if (sight && distance <= range && Time.time >= m_reactAt &&
                    Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(aim - transform.position, Vector3.up)) <= m_settings.AimAlignmentDegrees)
                    m_weapon.TryFireWheelieAtThiefServer(m_target);
            }
            else
            {
                m_target = null;
                Vector3 destination = FormationPosition(leaderPosition);
                if (Vector3.Distance(transform.position, destination) <= m_settings.ArrivalTolerance) Stop();
                else SetDestination(destination, leaderPosition);
                if (m_agent.velocity.sqrMagnitude > .01f) TurnTowards(m_agent.velocity);
            }
            float remaining = m_agent.hasPath ? Mathf.Max(0f, m_agent.remainingDistance - m_agent.stoppingDistance) : 0f;
            float speed = Mathf.Min(m_settings.MovementSpeed, Mathf.Sqrt(2f * m_settings.Deceleration * remaining));
            m_agent.acceleration = speed < m_agent.velocity.magnitude ? m_settings.Deceleration : m_settings.Acceleration;
            m_agent.speed = speed;
            ApplyImpulse(); Publish(engaged, aim);
        }

        private void FixedUpdate()
        {
            if (!IsServerInitialized || !IsSpawned || !m_movingOffNavMesh || AssignedPlayer == null) return;

            float deltaTime = Time.fixedDeltaTime;
            bool canSteer = m_health.IsAlive && !m_health.IsKnockedDown && !m_health.IsReturningToRing;
            Vector3 position = transform.position;
            Vector3 horizontalStep = m_impulse * deltaTime;
            if (canSteer)
            {
                Vector3 direction = Vector3.ProjectOnPlane(FormationPosition(AssignedPlayer.transform.position) - position, Vector3.up);
                float distance = direction.magnitude;
                if (distance > m_settings.ArrivalTolerance)
                {
                    horizontalStep += direction / distance * Mathf.Min(distance - m_settings.ArrivalTolerance, m_settings.MovementSpeed * deltaTime);
                    TurnTowards(direction);
                }
            }

            if (Sweep(position, horizontalStep, out RaycastHit wall))
            {
                Vector3 allowed = horizontalStep.normalized * Mathf.Max(0f, wall.distance - CollisionSkin);
                position += allowed;
                horizontalStep = Vector3.ProjectOnPlane(horizontalStep - allowed, wall.normal);
                if (Sweep(position, horizontalStep, out RaycastHit obstruction))
                    horizontalStep = horizontalStep.normalized * Mathf.Max(0f, obstruction.distance - CollisionSkin);
            }
            position += horizontalStep;
            m_impulse = Vector3.MoveTowards(m_impulse, Vector3.zero, m_settings.ImpulseDamping * deltaTime);
            float gravity = Mathf.Max(.1f, m_settings.AirGravity);
            m_verticalSpeed -= gravity * deltaTime;
            Vector3 fall = Vector3.up * (m_verticalSpeed * deltaTime);
            if (!Sweep(position, fall, out RaycastHit contact))
            {
                transform.position = position + fall;
                return;
            }

            transform.position = position + fall.normalized * Mathf.Max(0f, contact.distance - CollisionSkin);
            float landingSpeed = -m_verticalSpeed;
            m_verticalSpeed = 0f;
            if (landingSpeed <= 0f) return;

            var pillow = contact.collider.GetComponentInParent<JumpingPillow>();
            if (m_health.IsAlive && pillow != null && contact.collider == pillow.SurfaceCollider &&
                landingSpeed >= pillow.MinimumLandingSpeed && contact.normal.y >= pillow.MinimumUpNormal &&
                Time.time >= m_nextPillowBounce)
            {
                m_verticalSpeed = Mathf.Sqrt(2f * gravity * pillow.BounceHeight);
                m_nextPillowBounce = Time.time + pillow.BounceCooldown;
                pillow.NotifyPlayerLanding(contact.point, landingSpeed);
                PlayPillowBounceObserversRpc(contact.point, contact.normal, landingSpeed);
                return;
            }

            if (m_health.IsAlive && contact.normal.y >= .5f) TryResumeNavigation();
        }

        private bool Sweep(Vector3 position, Vector3 displacement, out RaycastHit closest)
        {
            closest = default;
            float distance = displacement.magnitude;
            if (distance < .0001f) return false;
            Vector3 direction = displacement / distance;
            WheelieSquadSpawner.GetCapsule(position, m_settings, 0f, out Vector3 bottom, out Vector3 top);
            int count = gameObject.scene.GetPhysicsScene().CapsuleCast(bottom, top, m_settings.AgentRadius, direction,
                m_moveHits, distance + CollisionSkin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_moveHits[i];
                if (hit.distance >= nearest || Vector3.Dot(hit.normal, direction) >= -.001f ||
                    hit.collider.GetComponentInParent<PlayerHealth>() != null ||
                    hit.collider.GetComponentInParent<ThiefHealth>() != null) continue;
                closest = hit;
                nearest = hit.distance;
            }
            return closest.collider != null;
        }

        private void TryResumeNavigation()
        {
            Vector3 position = transform.position;
            float snapDistance = Mathf.Max(.25f, m_settings.AgentRadius);
            var filter = new NavMeshQueryFilter { agentTypeID = m_agent.agentTypeID, areaMask = m_agent.areaMask };
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, snapDistance, filter)) return;

            transform.position = hit.position;
            m_agent.enabled = true;
            if (m_agent.Warp(hit.position))
            {
                m_movingOffNavMesh = false;
                m_nextDestination = 0f;
                return;
            }

            m_agent.enabled = false;
            transform.position = position;
        }

        [ObserversRpc(ExcludeServer = true)]
        private void PlayPillowBounceObserversRpc(Vector3 point, Vector3 normal, float speed)
        {
            // The procedural pillow is local to each peer and has no network object to reference.
            int count = gameObject.scene.GetPhysicsScene().Raycast(point + normal * .3f, -normal,
                m_moveHits, .6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var surface = m_moveHits[i].collider;
                var pillow = surface.GetComponentInParent<JumpingPillow>();
                if (pillow == null || pillow.SurfaceCollider != surface) continue;
                pillow.NotifyPlayerLanding(point, speed);
                break;
            }
        }

        private Vector3 FormationPosition(Vector3 leader)
        {
            float angle = (MemberIndex + .5f) * Mathf.PI * 2f / m_settings.SquadSize + SquadId * 2.39996323f;
            float radius = Mathf.Max(m_settings.FollowingDistance,
                m_settings.SquadMemberSpacing / (2f * Mathf.Sin(Mathf.PI / m_settings.SquadSize)));
            Vector3 result = leader + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            Vector3 separation = Vector3.zero;
            foreach (var other in s_instances)
            {
                if (other == null || other == this || !other.m_health.IsAlive) continue;
                Vector3 delta = Vector3.ProjectOnPlane(transform.position - other.transform.position, Vector3.up);
                float distance = delta.magnitude;
                if (distance > .001f && distance < m_settings.SquadMemberSpacing)
                    separation += delta / distance * (m_settings.SquadMemberSpacing - distance);
            }
            return result + Vector3.ClampMagnitude(separation, m_settings.SquadMemberSpacing);
        }

        private void ScanEnemies(Vector3 leader)
        {
            if (s_thieves == null || Time.time >= s_refreshThieves)
            { s_thieves = FindObjectsByType<ThiefHealth>(FindObjectsSortMode.None); s_refreshThieves = Time.time + m_settings.EnemyScanInterval; }
            ThiefHealth best = null; float bestScore = float.PositiveInfinity;
            foreach (ThiefHealth candidate in s_thieves)
            {
                if (!IsValidTarget(candidate, leader) || !m_weapon.HasWheelieLineOfSight(candidate)) continue;
                var enemyWeapon = candidate.GetComponent<EnemyWeapon>();
                float score = Vector3.Distance(transform.position, candidate.transform.position);
                if (enemyWeapon != null && enemyWeapon.Target != null && enemyWeapon.Target.NetworkObject == AssignedPlayer)
                    score -= m_settings.ThreatPriorityBonus;
                if (candidate == m_target) score -= m_settings.ArrivalTolerance;
                if (score < bestScore) { bestScore = score; best = candidate; }
            }
            if (best != m_target) { m_target = best; m_reactAt = Time.time + m_settings.ReactionTime; }
        }

        private bool IsValidTarget(ThiefHealth target, Vector3 leader) => target != null && target.IsSpawned && target.IsAlive &&
            target.gameObject.scene == gameObject.scene &&
            Vector3.Distance(target.transform.position, transform.position) <= m_settings.EnemyDetectionRange &&
            Vector3.Distance(target.transform.position, leader) <= m_settings.MaximumDistanceFromLeader;

        private void SetDestination(Vector3 desired, Vector3 leader)
        {
            if (Time.time < m_nextDestination) return;
            m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
            Vector3 offset = Vector3.ClampMagnitude(desired - leader, m_settings.MaximumDistanceFromLeader);
            if (!NavMesh.SamplePosition(leader + offset, out NavMeshHit hit, m_settings.NavigationSampleRadius, m_agent.areaMask) ||
                Mathf.Abs(hit.position.y - desired.y) > m_settings.MaximumNavigationHeightDifference ||
                !m_agent.CalculatePath(hit.position, m_path) || m_path.status != NavMeshPathStatus.PathComplete) { Stop(); return; }
            // A reachable endpoint alone can still route a pursuit far around the leader.
            if (m_target != null)
                foreach (Vector3 corner in m_path.corners)
                    if (Vector3.Distance(corner, leader) > m_settings.MaximumDistanceFromLeader) { Stop(); return; }
            m_agent.stoppingDistance = m_settings.ArrivalTolerance;
            m_agent.isStopped = false; m_agent.SetPath(m_path);
        }
        private void Stop() { if (m_agent != null && m_agent.enabled && m_agent.isOnNavMesh) m_agent.isStopped = true; }
        private void TurnTowards(Vector3 direction)
        {
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), m_settings.TurningSpeed * Time.deltaTime);
        }
        internal void ApplyImpulseServer(Vector3 impulse) { if (IsServerInitialized) m_impulse += Vector3.ProjectOnPlane(impulse, Vector3.up); }
        private void ApplyImpulse()
        {
            if (m_agent.enabled && m_agent.isOnNavMesh && m_impulse.sqrMagnitude > .001f)
                m_agent.Move(m_impulse * Time.deltaTime);
            m_impulse = Vector3.MoveTowards(m_impulse, Vector3.zero, m_settings.ImpulseDamping * Time.deltaTime);
        }
        private void Publish(bool engaged, Vector3 aim)
        {
            if (Time.time < m_nextPublish) return;
            m_nextPublish = Time.time + m_settings.CombatStateInterval;
            m_combat.Value = new CombatState { Engaged = engaged, AimPoint = aim, Reloading = m_weapon.IsReloading,
                Magazine = m_weapon.CurrentMagazine, Reserve = m_weapon.CurrentReserve };
        }
    }
}
