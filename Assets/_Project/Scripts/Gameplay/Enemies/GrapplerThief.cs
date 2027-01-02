using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Server combat policy; movement, health and owner physics use the existing thief/player systems.</summary>
    [DisallowMultipleComponent]
    public sealed partial class GrapplerThief : NetworkBehaviour
    {
        [SerializeField] private GrapplerThiefSettings m_settings;
        [SerializeField] private Transform m_gun;
        [SerializeField] private Transform m_hoverUnit;
        [SerializeField] private PedestrianRagdoll m_ragdoll;
        [SerializeField] private Transform m_muzzle;
        [SerializeField] private LineRenderer m_rope;
        [SerializeField] private ThreatTelegraph m_telegraph;
        private Quaternion m_carryRotation, m_hoverRotation;
        private Vector3 m_hoverOffset;
        private readonly SyncVar<NetworkObject> m_aimTarget = new();
        private readonly SyncVar<NetworkObject> m_heldTarget = new();
        private readonly RaycastHit[] m_hits = new RaycastHit[32];
        private ThiefHealth m_health;
        private ThiefNavigator m_navigator;
        private ThiefAnimationDriver m_animation;
        private DeliveryManager m_delivery;
        private PlayerHealth m_target, m_held;
        private NetworkObject m_attackCouch;
        private float m_nextEvaluation, m_nextAttack, m_windupEnds, m_releaseAt, m_nextPull;
        private Vector3 m_missPoint;
        private float m_missUntil;
        public PlayerHealth Target => m_held != null ? m_held : m_target;
        public float PreferredDistance => m_settings.PreferredDistance;
        public bool IsHolding => m_held != null;
        public bool IsAttackStationary => IsHolding || (m_telegraph != null &&
            (m_telegraph.IsPreparing || m_telegraph.IsRecovering));
        public Vector3 AttackAimPoint => m_telegraph != null && m_telegraph.IsPreparing
            ? m_telegraph.AimPoint : m_target != null ? m_target.AimPoint : transform.position + transform.forward;

        private void Awake()
        {
            m_health = GetComponent<ThiefHealth>();
            m_navigator = GetComponent<ThiefNavigator>();
            m_animation = GetComponent<ThiefAnimationDriver>();
            m_telegraph ??= GetComponent<ThreatTelegraph>();
            if (m_gun != null) m_carryRotation = m_gun.localRotation;
            if (m_hoverUnit != null && m_ragdoll != null)
            {
                Transform torso = m_ragdoll.Body.transform;
                m_hoverOffset = torso.InverseTransformPoint(m_hoverUnit.position);
                m_hoverRotation = Quaternion.Inverse(torso.rotation) * m_hoverUnit.rotation;
            }
        }

        public override void OnStartNetwork()
        {
            if (m_gun != null) m_gun.gameObject.SetActive(true);
        }

        public override void OnStartServer()
        {
            m_delivery = FindFirstObjectByType<DeliveryManager>();
            m_nextEvaluation = 0f;
            m_nextAttack = Time.time;
        }

        public static bool IsTargetable(PlayerHealth player) => player != null &&
            player.IsEnemyTargetable &&
            ((player.Owner.IsValid && player.Owner.IsActive) || player.IsAiTeammate ||
                (player.TryGetComponent(out DebugCouchBotController bot) && bot.IsAiTeammate)) &&
            !(player.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null);

        public static PlayerHealth FindTarget(Vector3 couchPosition)
        {
            PlayerHealth closest = null;
            float best = float.PositiveInfinity;
            foreach (PlayerHealth player in PlayerHealth.Instances)
            {
                if (!IsTargetable(player)) continue;
                float distance = (player.transform.position - couchPosition).sqrMagnitude;
                if (distance < best) { best = distance; closest = player; }
            }
            return closest;
        }

        private void Update()
        {
            if (!IsServerInitialized || m_settings == null) return;
            if (m_navigator != null && m_navigator.IsDeparting)
            {
                StopForDepartureServer();
                return;
            }
            NetworkObject couch = m_delivery != null && TryGetComponent(out ThiefSpawnMember member) && m_delivery.TryGetDelivery(member.DeliveryId, out var job) ? job.Couch : null;
            if (!m_health.IsAlive || m_health.IsBeingKnockedBack || couch == null)
            {
                CancelAttack();
                m_target = null;
                m_aimTarget.Value = null;
                return;
            }
            if (m_attackCouch != couch)
            {
                CancelAttack();
                m_attackCouch = couch;
                m_nextEvaluation = 0f;
            }
            if (m_held != null && !IsTargetable(m_held)) CancelAttack();
            if ((m_telegraph == null || !m_telegraph.IsPreparing) &&
                (Time.time >= m_nextEvaluation || !IsTargetable(m_target)))
            {
                m_nextEvaluation = Time.time + Mathf.Max(0.1f, m_settings.TargetEvaluationInterval);
                PlayerHealth target = FindTarget(couch.transform.position);
                if (target != m_target) m_windupEnds = 0f;
                m_target = target;
                m_aimTarget.Value = target != null ? target.NetworkObject : null;
            }
            if (IsGroundApproaching) return;
            if (m_held != null)
            {
                if (!IsTargetable(m_held) || !HasLineOfSight(m_held)) { CancelAttack(); return; }
                if (Time.time >= m_releaseAt)
                {
                    Vector3 velocity = m_settings.CalculateThrowVelocity(m_held.transform.position,
                        couch.transform.position, transform.forward,
                        Random.Range(-m_settings.LateralVariationDegrees, m_settings.LateralVariationDegrees));
                    m_held.ApplyEnemyGrappleThrowServer(velocity, m_settings.MomentumDuration, m_settings.AirDrag);
                    CancelAttack();
                    m_telegraph?.RecoverServer(m_settings.RewindDuration);
                }
                else if (Time.time >= m_nextPull)
                {
                    m_nextPull = Time.time + 0.1f;
                    Vector3 offset = m_muzzle.position - m_held.AimPoint;
                    m_held.ApplyGrapplePullServer(offset.normalized, m_settings.PullAcceleration,
                        Mathf.Min(m_settings.PullSpeed, Mathf.Max(0f, offset.magnitude - 2f) * 2f), 0.1f);
                }
                return;
            }
            if (m_telegraph != null)
            {
                if (m_telegraph.IsRecovering) return;
                if (m_telegraph.Phase == ThreatAttackPhase.Committed)
                {
                    if (m_telegraph.Remaining <= 0f) m_telegraph.RecoverServer(m_settings.RewindDuration);
                    return;
                }
                if (m_telegraph.IsPreparing)
                {
                    if (!IsTargetable(m_target) || !m_target.CanBeEnemyGrappled)
                    { CancelAttack(); return; }
                    if (m_telegraph.Phase == ThreatAttackPhase.Preparing &&
                        m_telegraph.Remaining <= Mathf.Min(m_settings.AimCommitLead, m_settings.AimWindup))
                        m_telegraph.LockServer(GetGrappleCommitPoint());
                    if (m_telegraph.Remaining > 0f) return;
                    FireGrappleServer();
                    return;
                }
            }
            if (!IsTargetable(m_target) || Time.time < m_nextAttack || !m_target.CanBeEnemyGrappled ||
                !HasLineOfSight(m_target) || Vector3.Angle(transform.forward,
                    Vector3.ProjectOnPlane(m_target.AimPoint - transform.position, Vector3.up)) > 16f)
            {
                m_windupEnds = 0f;
                return;
            }
            BeginAttackServer();
        }

        private void BeginAttackServer()
        {
            if (m_settings.AimWindup <= 0f)
            {
                FireGrappleServer();
                return;
            }
            if (m_windupEnds == 0f)
            {
                m_windupEnds = Time.time + m_settings.AimWindup;
                m_telegraph?.PrepareServer(m_target.NetworkObject, m_target.AimPoint, m_settings.AimWindup);
            }
            if (Time.time < m_windupEnds) return;
            FireGrappleServer();
        }

        // Roll once when aim locks, or at launch for attacks without a wind-up.
        private Vector3 GetGrappleCommitPoint()
        {
            Vector3 point = m_target.AimPoint;
            if (Random.value * 100f >= m_settings.MissChance && m_settings.MissChance < 100f) return point;
            Vector3 side = Vector3.Cross(Vector3.up, point - m_muzzle.position).normalized;
            return point + side * (Random.value < .5f ? -1.5f : 1.5f);
        }

        private void FireGrappleServer()
        {
            // The same instant-hit ray used by the player grapple. Only the first non-self
            // collider can attach; cover, couches, vehicles and other enemies cause a miss.
            Vector3 point = m_telegraph != null && m_telegraph.IsPreparing
                ? m_telegraph.AimPoint : GetGrappleCommitPoint();
            if (DepotSafeZone.Intersects(m_muzzle.position, point)) { CancelAttack(); return; }
            Vector3 direction = (point - m_muzzle.position).normalized;
            bool hit = Trace(m_muzzle.position, direction, m_settings.GrappleRange, out RaycastHit contact);
            m_nextAttack = Time.time + Mathf.Max(0.1f, m_settings.AttackCooldown);
            m_windupEnds = 0f;
            m_telegraph?.CommitServer(.2f, point);
            bool attached = hit && contact.collider.GetComponentInParent<PlayerHealth>() == m_target &&
                m_target.TryClaimEnemyGrappleServer(m_settings.HoldDuration + m_settings.PlayerRecoveryTime);
            ShowShotObserversRpc(hit ? contact.point : m_muzzle.position + direction * m_settings.GrappleRange, attached);
            if (!attached) return;
            m_held = m_target;
            m_heldTarget.Value = m_held.NetworkObject;
            m_releaseAt = Time.time + Mathf.Max(0.1f, m_settings.HoldDuration);
            m_nextPull = 0f;
            m_held.GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();
        }

        internal void StopForDepartureServer()
        {
            CancelAttack();
            m_target = null;
            m_aimTarget.Value = null;
        }

        public bool HasLineOfSight(PlayerHealth player)
        {
            if (player == null || m_muzzle == null || m_settings == null) return false;
            if (DepotSafeZone.Intersects(m_muzzle.position, player.AimPoint)) return false;
            Vector3 offset = player.AimPoint - m_muzzle.position;
            return offset.sqrMagnitude <= m_settings.GrappleRange * m_settings.GrappleRange &&
                Trace(m_muzzle.position, offset.normalized, offset.magnitude + 0.25f, out RaycastHit hit) &&
                hit.collider.GetComponentInParent<PlayerHealth>() == player;
        }

        public bool HasSightFrom(Vector3 origin, PlayerHealth target)
        {
            if (DepotSafeZone.Intersects(origin, target.AimPoint)) return false;
            Vector3 offset = target.AimPoint - origin;
            return Trace(origin, offset.normalized, offset.magnitude + 0.25f, out RaycastHit hit) &&
                hit.collider.GetComponentInParent<PlayerHealth>() == target;
        }

        private bool Trace(Vector3 origin, Vector3 direction, float range, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(origin, direction, m_hits, range,
                m_settings.HitMask, QueryTriggerInteraction.Ignore);
            // Saturation is a miss, so crowded scenes cannot grapple through omitted cover.
            if (count == m_hits.Length) return false;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (m_hits[i].collider.transform.IsChildOf(transform) || m_hits[i].distance >= distance) continue;
                nearest = m_hits[i];
                distance = nearest.distance;
            }
            return distance < float.PositiveInfinity;
        }

        private void CancelAttack()
        {
            StopGroundApproachServer();
            if (m_telegraph != null && m_telegraph.IsPreparing)
                m_nextAttack = Mathf.Max(m_nextAttack, Time.time + m_settings.RewindDuration);
            m_telegraph?.CancelServer();
            m_held = null;
            m_heldTarget.Value = null;
            m_windupEnds = 0f;
        }

        public override void OnStopServer()
        {
            CancelAttack();
            m_aimTarget.Value = null;
        }

        private void OnDisable()
        {
            if (IsServerInitialized) CancelAttack();
        }

        [ObserversRpc(RunLocally = true)]
        private void ShowShotObserversRpc(Vector3 point, bool attached)
        {
            m_animation?.TriggerShoot();
            m_missPoint = point;
            m_missUntil = attached ? 0f : Time.time + 0.18f;
        }

        [Server]
        internal void DropGunServer()
        {
            CancelAttack();
            m_aimTarget.Value = null;
            // The saved muzzle is a direct child of the weapon model, offset from the grip.
            Transform model = m_muzzle.parent;
            Vector3 position = model.position;
            position.y = Mathf.Max(position.y, transform.position.y + .35f);
            WeaponPickup pickup = WeaponPickup.SpawnServer(PlayerWeaponType.GrappleGun,
                position, model.rotation, Vector3.up * 1.5f + transform.forward,
                scene: gameObject.scene, enemyDrop: true);
            if (pickup != null && pickup.IsSpawned) ReleaseGunObserversRpc(pickup.NetworkObject);
        }

        [ObserversRpc(RunLocally = true, BufferLast = true)]
        private void ReleaseGunObserversRpc(NetworkObject pickup) => ReleaseGun(pickup);

        private void ReleaseGun(NetworkObject pickup)
        {
            m_gun.gameObject.SetActive(false);
            m_rope.enabled = false;
            // A loose gun overlaps the glove at release. Keep it from kicking the local ragdoll.
            if (pickup == null || m_ragdoll == null || !pickup.TryGetComponent(out Collider shape)) return;
            foreach (Collider part in m_ragdoll.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(shape, part);
        }

        private void LateUpdate()
        {
            // Hover is animated under Root, a sibling of the simulated torso.
            if (m_hoverUnit != null && m_ragdoll != null && m_ragdoll.IsFallen)
            {
                Transform torso = m_ragdoll.Body.transform;
                m_hoverUnit.SetPositionAndRotation(torso.TransformPoint(m_hoverOffset), torso.rotation * m_hoverRotation);
            }
            if (m_settings == null || m_gun == null || m_rope == null) return;
            bool alive = m_health.IsAlive && !m_health.IsBeingKnockedBack;
            NetworkObject target = m_heldTarget.Value != null ? m_heldTarget.Value : m_aimTarget.Value;
            if (alive && IsGroundApproaching)
            {
                Vector3 aim = m_groundAnchor.Value - m_gun.position;
                if (aim.sqrMagnitude > 0.001f) m_gun.rotation = Quaternion.LookRotation(aim);
            }
            else if (alive && target != null && target.TryGetComponent(out PlayerHealth player))
            {
                Vector3 aim = (m_telegraph != null && m_telegraph.IsPreparing
                    ? m_telegraph.AimPoint : player.AimPoint) - m_gun.position;
                if (aim.sqrMagnitude > 0.001f) m_gun.rotation = Quaternion.LookRotation(aim);
            }
            else if (alive) m_gun.localRotation = m_carryRotation;
            NetworkObject held = m_heldTarget.Value;
            m_rope.enabled = alive && (IsGroundApproaching || (held != null && held.IsSpawned) || Time.time < m_missUntil);
            if (!m_rope.enabled) return;
            m_rope.SetPosition(0, m_muzzle.position);
            m_rope.SetPosition(1, IsGroundApproaching ? m_groundAnchor.Value : held != null && held.TryGetComponent(out PlayerHealth health)
                ? health.AimPoint : m_missPoint);
        }
    }
}
