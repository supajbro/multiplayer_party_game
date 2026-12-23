using System.Collections;
using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Server-owned pursuit of one player, including their occupied vehicle.</summary>
    [DisallowMultipleComponent]
    public sealed class BaseballBatRobot : NetworkBehaviour
    {
        [SerializeField] private BaseballBatRobotSettings m_settings;
        [SerializeField] private NavMeshAgent m_agent;
        [SerializeField] private ThiefHealth m_health;
        [SerializeField] private Animator m_animator;
        [SerializeField] private BaseballBatPresentation m_batPresentation;
        [SerializeField] private RocketExplosionVfx m_deathExplosion;
        [SerializeField, Min(.1f)] private float m_explosionRadius = 2.6f;
        [SerializeField, Min(1f)] private float m_launchSpeed = 10f;
        private NavMeshPath m_path;
        [SerializeField] private LayerMask m_hitMask = ~0;
        [SerializeField, Min(0)] private float m_strikeHeight = .45f;
        private readonly SyncVar<NetworkObject> m_target = new();
        private readonly SyncVar<uint> m_swingSequence = new();
        private readonly HashSet<Component> m_victims = new();
        private float m_created, m_lostAt, m_nextPath, m_nextAttack;
        private float m_attackStarted = float.NegativeInfinity, m_sampleAt;
        private bool m_swinging;
        private Vector3 m_swingForward;
        private Component m_swingBody;
        public PlayerHealth Target => m_target.Value != null ? m_target.Value.GetComponent<PlayerHealth>() : null;
        public uint SwingSequence => m_swingSequence.Value;
        public bool IsAlive => m_health != null && m_health.IsAlive;
        public Component TargetBody => ResolveTargetBody(Target);
        private Vector3 StrikeOrigin => transform.position + Vector3.up * m_strikeHeight;

        public static Component ResolveTargetBody(PlayerHealth player)
        {
            if (player == null) return null;
            if (player.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null) return truck.CurrentTruck;
            if (player.TryGetComponent(out PlayerHoverboardInteractor board) && board.CurrentBoard != null) return board.CurrentBoard;
            return player;
        }
        // Called on the server before Spawn; target identity never changes to a nearer player.
        public void ConfigureServer(BaseballBatRobotSettings settings, PlayerHealth target)
        {
            var network = GetComponent<NetworkObject>();
            if (network != null && network.IsSpawned && !network.IsServerInitialized) return;
            m_settings = settings;
            m_target.Value = target != null ? target.NetworkObject : null;
        }
        public override void OnStartServer()
        {
            base.OnStartServer();
            m_created = m_lostAt = Time.time;
            m_path = new NavMeshPath();
            m_agent.areaMask &= DepotSafeZone.ThiefAreaMask;
            m_agent.enabled = true;
            m_agent.speed = m_settings.RunSpeed;
            m_agent.stoppingDistance = .2f;
        }
        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized) m_agent.enabled = false;
        }
        public override void OnStopServer()
        {
            if (m_agent != null) m_agent.enabled = false;
            base.OnStopServer();
        }
        private void Update()
        {
            if (!IsServerInitialized || m_settings == null || m_settings.Bat == null) return;
            if (!IsAlive) { m_swinging = false; return; }
            if (Time.time - m_created >= m_settings.MaximumLifetime) { Despawn(NetworkObject); return; }
            var target = Target;
            if (target == null || !target.IsSpawned || !target.IsAlive || target.gameObject.scene != gameObject.scene)
            {
                StopMoving(); m_swinging = false;
                if (Time.time - m_lostAt >= m_settings.LostTargetLifetime) Despawn(NetworkObject);
                return;
            }
            m_lostAt = Time.time;
            if (m_health.IsBeingKnockedBack)
            { m_swinging = false; StopMoving(); return; }
            // Recover even while the player is protected. Knockback can leave the agent off mesh.
            if (DepotSafeZone.TryGetExterior(transform.position, m_agent.radius + 1f, out var exterior))
            {
                m_swinging = false;
                StopMoving();
                if (Time.time < m_nextPath) return;
                m_nextPath = Time.time + m_settings.RepathInterval;
                RecoverOutsideDepot(exterior);
                return;
            }
            if (!m_agent.enabled || !m_agent.isOnNavMesh)
            { m_swinging = false; StopMoving(); return; }
            // A hit can knock down the aimed player before the rest of the arc connects.
            if (m_swinging) { StopMoving(); AdvanceSwingServer(); return; }
            if (!target.IsEnemyTargetable) { StopMoving(); return; }
            Component body = TargetBody;
            if (!TryContactPoint(body, StrikeOrigin, out var contact)) { StopMoving(); return; }
            Vector3 forward = Vector3.ProjectOnPlane(contact - transform.position,Vector3.up);
            if (forward.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(forward);
            // Leave room for the grip's lateral offset and upward arc against a rounded player capsule.
            float attackRange = body is PlayerHealth ? m_settings.Bat.Range - m_settings.Bat.SweepRadius : m_settings.Bat.Range;
            if (Vector3.Distance(StrikeOrigin,contact) <= attackRange &&
                BaseballBatCombat.HasLineOfSight(StrikeOrigin,contact,body,transform,m_hitMask))
            {
                StopMoving();
                if (Time.time >= m_nextAttack) BeginSwingServer(body);
                return;
            }
            if (Time.time < m_nextPath) return;
            m_nextPath = Time.time + m_settings.RepathInterval;
            // Approach the near side of a truck, rather than navigating to its inaccessible centre.
            Vector3 away = Vector3.ProjectOnPlane(transform.position-contact,Vector3.up).normalized;
            Vector3 approach = contact + away * (m_agent.radius + .2f);
            if (TryApproach(approach, 5f) || TryApproach(contact, 3f)) return;
            // The near side can be inside the depot or on a disconnected strip of pavement.
            for (int i = 0; i < 8; i++)
                if (TryApproach(contact + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * 1.5f, 2f)) return;
            StopMoving();
        }
        private NavMeshQueryFilter Filter => new() { agentTypeID = m_agent.agentTypeID, areaMask = m_agent.areaMask };

        private void RecoverOutsideDepot(Vector3 exterior)
        {
            Vector3 outward = (exterior - transform.position).normalized;
            for (int i = 0; i < 4; i++)
            {
                if (!NavMesh.SamplePosition(exterior + outward * (2f * i), out var hit, 4f, Filter) ||
                    DepotSafeZone.ContainsExpanded(hit.position, m_agent.radius)) continue;
                if (!m_agent.enabled)
                {
                    transform.position = hit.position;
                    m_agent.enabled = true;
                }
                if (!m_agent.Warp(hit.position)) continue;
                m_agent.ResetPath();
                m_nextPath = 0f;
                return;
            }
        }

        private bool TryApproach(Vector3 point, float radius)
        {
            // Sampling at a boundary can snap back to the agent's feet while still out of reach.
            if (!NavMesh.SamplePosition(point, out var hit, radius, Filter) || DepotSafeZone.Contains(hit.position) ||
                Vector3.Distance(hit.position, m_agent.nextPosition) <= m_agent.stoppingDistance + .05f ||
                !m_agent.CalculatePath(hit.position, m_path) || m_path.status != NavMeshPathStatus.PathComplete ||
                !m_agent.SetPath(m_path)) return false;
            m_agent.isStopped = false;
            return true;
        }
        public static bool TryContactPoint(Component body, Vector3 origin, out Vector3 point)
        {
            point = default;
            if (body == null) return false;
            float nearest = float.PositiveInfinity;
            foreach (var collider in body.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger || RocketProjectile.FindDamageTarget(collider) != body) continue;
                Vector3 candidate = collider.ClosestPoint(origin);
                float distance = (candidate-origin).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance; point = candidate;
            }
            return !float.IsPositiveInfinity(nearest);
        }
        private void StopMoving()
        {
            if (!m_agent.enabled || !m_agent.isOnNavMesh) return;
            if (m_agent.hasPath) m_agent.ResetPath();
            m_agent.isStopped = true;
        }
        private void BeginSwingServer(Component body)
        {
            m_nextAttack = Time.time + BaseballBatAssets.Cooldown;
            m_attackStarted = Time.time;
            m_sampleAt = BaseballBatAssets.ActiveStart;
            m_swingForward = transform.forward;
            m_swingBody = body;
            m_victims.Clear(); m_swinging = true;
            m_swingSequence.Value++;
            PlaySwingObserversRpc(TimeManager.Tick);
        }
        private void AdvanceSwingServer()
        {
            float age = Time.time - m_attackStarted;
            if (TargetBody != m_swingBody) { m_swinging = false; return; }
            if (age >= BaseballBatAssets.ActiveStart && m_sampleAt <= BaseballBatAssets.ActiveEnd)
            {
                float until = Mathf.Min(age,BaseballBatAssets.ActiveEnd);
                int steps = Mathf.Max(1,Mathf.CeilToInt((until-m_sampleAt)/.008f));
                for (int i=0;i<=steps;i++)
                    BaseballBatCombat.Sweep(StrikeOrigin,transform,m_swingForward,Mathf.Lerp(m_sampleAt,until,i/(float)steps),
                        m_settings.Bat,m_hitMask,m_victims,ApplyHitServer);
                m_sampleAt = until >= BaseballBatAssets.ActiveEnd ? float.PositiveInfinity : until;
            }
            if (age >= BaseballBatAssets.SwingDuration) m_swinging = false;
        }
        private void ApplyHitServer(Component target, Vector3 away, Vector3 point)
        {
            if (!IsServerInitialized) return;
            if (target is PlayerHealth player)
            {
                if (!player.IsEnemyTargetable || ResolveTargetBody(player) != player) return;
            }
            else if (target is not CouchGuys.Gameplay.Couch.CouchCarryController &&
                     (target != TargetBody || Target == null || !Target.IsEnemyTargetable)) return;
            if (BaseballBatCombat.ApplyPlayerOrVehicleHitServer(target,away,m_settings.Bat)) PlayImpactObserversRpc();
        }
        internal void PlayDeathServer(Vector3 position)
        {
            m_swinging = false;
            PlayDeathObserversRpc(position, TimeManager.Tick);
        }

        [ObserversRpc(BufferLast = true)]
        private void PlayDeathObserversRpc(Vector3 position, uint tick)
        {
            m_batPresentation.gameObject.SetActive(false);
            m_animator.enabled = false;
            float age = IsServerInitialized ? 0f : (float)TimeManager.TimePassed(tick);
            if (age < .5f)
            {
                Vector3 centre = position + Vector3.up * .8f;
                if (m_deathExplosion != null) RocketExplosionVfx.Play(m_deathExplosion, centre, position, m_explosionRadius);
                WeaponAudioEmitter.PlayRocketExplosion(centre);
            }
            StartCoroutine(Tumble(position, age, unchecked((int)tick ^ ObjectId)));
        }

        // Move only RobotVisual. The network root and the independent pickup never inherit the bounce.
        private IEnumerator Tumble(Vector3 origin, float age, int seed)
        {
            Transform model = m_animator.transform;
            var random = new System.Random(seed);
            Vector3 Direction() => Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0) * Vector3.forward;
            Vector3 position = origin + Vector3.up * model.localPosition.y;
            Vector3 velocity = (Vector3.up + Direction() * .38f) * m_launchSpeed;
            Vector3 axis = Direction() + Vector3.up * .4f;
            Vector3 scale = model.localScale;
            const float step = 1f / 60f, radius = .55f;
            float elapsed = 0f;
            int impacts = 0;
            while (age < 2.2f)
            {
                while (elapsed < age)
                {
                    elapsed += step;
                    velocity.y -= 25f * step;
                    Vector3 delta = velocity * step;
                    if (Physics.SphereCast(position, radius, delta, out var hit, delta.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        position += delta.normalized * hit.distance + hit.normal * .01f;
                        velocity = Vector3.Reflect(velocity, hit.normal) * .7f + Direction() * 2.5f;
                        axis = Direction() - Vector3.up * .6f;
                        if (++impacts >= 4) break;
                    }
                    else position += delta;
                    model.Rotate(axis, 780f * step, Space.World);
                }
                model.position = position;
                if (impacts >= 4) break;
                model.localScale = scale * Mathf.Clamp01((2.2f - age) / .35f);
                yield return null;
                age += Time.deltaTime;
            }
            model.gameObject.SetActive(false);
        }

        [ObserversRpc(RunLocally = true, BufferLast = true)]
        private void PlaySwingObserversRpc(uint tick)
        {
            if (!IsAlive || !m_animator.enabled) return;
            float age = IsServerInitialized ? 0 : (float)TimeManager.TimePassed(tick);
            if (age >= BaseballBatAssets.SwingDuration) return;
            m_animator.CrossFadeInFixedTime("Bat_Swing",1f/60f,0,age);
            m_batPresentation?.PlaySwing(age);
        }
        [ObserversRpc(RunLocally = true)]
        private void PlayImpactObserversRpc() => m_batPresentation?.PlayImpact();
    }
}
