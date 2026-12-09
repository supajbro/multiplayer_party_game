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
        [SerializeField] private LayerMask m_hitMask = ~0;
        [SerializeField, Min(0)] private float m_strikeHeight = 1.05f;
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
            if (!target.IsEnemyTargetable || DepotSafeZone.Contains(transform.position) || m_health.IsBeingKnockedBack)
            { m_swinging = false; StopMoving(); return; }
            if (!m_agent.enabled || !m_agent.isOnNavMesh) return;
            if (m_swinging) { StopMoving(); AdvanceSwingServer(); return; }
            Component body = TargetBody;
            if (!TryContactPoint(body, StrikeOrigin, out var contact)) { StopMoving(); return; }
            Vector3 forward = Vector3.ProjectOnPlane(contact - transform.position,Vector3.up);
            if (forward.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(forward);
            if (Vector3.Distance(StrikeOrigin,contact) <= m_settings.Bat.Range &&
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
            if (!NavMesh.SamplePosition(approach,out var nav,5f,m_agent.areaMask)) { StopMoving(); return; }
            m_agent.isStopped = false;
            m_agent.SetDestination(nav.position);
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
        private void StopMoving() { if (m_agent.enabled && m_agent.isOnNavMesh) m_agent.isStopped = true; }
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
                        m_settings.Bat,m_hitMask,m_victims,ApplyHitServer,m_swingBody);
                m_sampleAt = until >= BaseballBatAssets.ActiveEnd ? float.PositiveInfinity : until;
            }
            if (age >= BaseballBatAssets.SwingDuration) m_swinging = false;
        }
        private void ApplyHitServer(Component target, Vector3 away, Vector3 point)
        {
            if (!IsServerInitialized || target != TargetBody || Target == null || !Target.IsEnemyTargetable) return;
            if (BaseballBatCombat.ApplyPlayerOrVehicleHitServer(target,away,m_settings.Bat)) PlayImpactObserversRpc();
        }
        [ObserversRpc(RunLocally = true, BufferLast = true)]
        private void PlaySwingObserversRpc(uint tick)
        {
            float age = IsServerInitialized ? 0 : (float)TimeManager.TimePassed(tick);
            if (age >= BaseballBatAssets.SwingDuration) return;
            m_animator.CrossFadeInFixedTime("Bat_Swing",1f/60f,0,age);
            m_batPresentation?.PlaySwing(age);
        }
        [ObserversRpc(RunLocally = true)]
        private void PlayImpactObserversRpc() => m_batPresentation?.PlayImpact();
    }
}
