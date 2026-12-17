using CouchGuys.Gameplay.Depot;
using System.Collections.Generic;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using CouchGuys.Gameplay.Vehicles;
using FishNet.Object;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyWeapon : NetworkBehaviour
    {
        [SerializeField] private ThiefSettings m_settings;
        [SerializeField] private Transform m_muzzle;
        [Tooltip("All held weapon renderers. Hidden on every client while attached to a couch or sled.")]
        [SerializeField] private Renderer[] m_heldWeaponRenderers = System.Array.Empty<Renderer>();
        [Header("Rocket Launcher")]
        [SerializeField] private WeaponDefinition m_rocketWeapon;
        [SerializeField, Min(.1f)] private float m_rocketTargetInterval = .25f;
        [SerializeField] private ThreatTelegraph m_telegraph;
        private DeliveryManager m_delivery;
        private float m_nextRocketTargetTime;
        private EnemyWeaponType m_weaponType => m_settings != null
            ? m_settings.Combat.WeaponType : EnemyWeaponType.Pistol;
        private float m_fireInterval => m_settings != null
            ? m_settings.Combat.FireInterval : 0.8f;
        private float m_range => m_settings != null
            ? m_settings.Combat.Range : 30f;
        private int m_pelletsPerShot => m_settings != null
            ? m_settings.Combat.PelletsPerShot : 1;
        private float m_spreadAngle => m_settings != null
            ? m_settings.Combat.SpreadAngle : 5f;
        private float m_damagePerPellet => m_settings != null
            ? m_settings.Combat.DamagePerPellet : 20f;
        private float m_knockbackForce => m_settings != null
            ? m_settings.Combat.KnockbackForce : 5f;
        private float m_preferredRange => m_settings != null
            ? m_settings.Combat.PreferredRange : 12f;
        private LayerMask m_hitMask => m_settings != null
            ? m_settings.Combat.HitMask : ~0;
        private float m_missChance => m_settings != null
            ? m_settings.Combat.MissChance : 40f;
        private float m_baseAccuracy => m_settings != null
            ? m_settings.Combat.BaseAccuracy : 0.72f;
        private float m_movingAccuracyPenalty => m_settings != null
            ? m_settings.Combat.MovingAccuracyPenalty : 0.2f;
        private float m_distanceAccuracyPenalty => m_settings != null
            ? m_settings.Combat.DistanceAccuracyPenalty : 0.35f;
        private float m_reactionTime => m_settings != null
            ? m_settings.Combat.ReactionTime : 0.65f;
        private float m_aimRotationSpeed => m_settings != null
            ? m_settings.Combat.AimRotationSpeed : 150f;
        private int m_minBurstShots => m_settings != null
            ? m_settings.Combat.MinBurstShots : 1;
        private int m_maxBurstShots => m_settings != null
            ? m_settings.Combat.MaxBurstShots : 3;
        private float m_burstCooldown => m_settings != null
            ? m_settings.Combat.BurstCooldown : 1.1f;
        private float m_requiredAimAngle => m_settings != null
            ? m_settings.Combat.RequiredAimAngle : 16f;
        private float m_tracerDuration => m_settings != null
            ? m_settings.Combat.TracerDuration : 0.16f;
        private float m_tracerWidth => m_settings != null
            ? m_settings.Combat.TracerWidth : 0.025f;
        private Color m_tracerColour => m_settings != null
            ? m_settings.Combat.TracerColour : new(1f, 0.72f, 0.12f, 1f);

        private readonly Dictionary<Component, RaycastHit> m_bloodHits = new(8);
        private readonly Dictionary<PlayerHealth, float> m_damageByPlayer = new();
        private readonly HashSet<DeliveryNPC> m_dispatcherHits = new();
        private readonly Dictionary<TruckController, float> m_damageByTruck = new();
        private readonly Dictionary<CouchGuys.Gameplay.Pedestrians.PedestrianController, float> m_damageByPedestrian = new();
        private readonly List<Vector3> m_tracerEnds = new(12);
        private readonly List<Collider> m_targetColliders = new(8);
        private readonly RaycastHit[] m_hits = new RaycastHit[24];
        private PlayerHealth m_target;
        private TruckController m_targetTruck;
        private MagneticHoverboardController m_targetHoverboard;
        private readonly Dictionary<MagneticHoverboardController, float> m_damageByHoverboard = new();
        private TruckController TargetTruck => m_targetTruck != null ? m_targetTruck :
            m_target != null && m_target.TryGetComponent(out PlayerTruckInteractor occupant) ? occupant.CurrentTruck : null;
        private MagneticHoverboardController TargetBoard => m_targetHoverboard != null ? m_targetHoverboard :
            m_target != null && m_target.TryGetComponent(out PlayerHoverboardInteractor rider) ? rider.CurrentBoard : null;

        private Vector3 TargetAimPoint
        {
            get
            {
                var board = TargetBoard;
                if (board != null) return board.CombatAimPoint;
                var truck = TargetTruck;
                if (truck != null) return truck.CombatAimPoint;
                return m_target.AimPoint;
            }
        }

        private float? VehicleMissChance
        {
            get
            {
                var board = TargetBoard;
                if (board != null && !board.IsDestroyed && board.HasPlayerDriver && board.Settings != null)
                    return board.Settings.ThiefMissChance;
                var truck = TargetTruck;
                if (truck != null && truck.IsHoverTruck && !truck.IsDestroyed && truck.IsOccupied && truck.Settings != null)
                    return truck.Settings.ThiefMissChance;
                return null;
            }
        }
        private Material m_tracerMaterial;
        private ThiefAnimationDriver m_animationDriver;
        private NavMeshAgent m_agent;
        private WeaponAudioEmitter m_audio;
        private Vector3 m_aimDirection;
        private float m_nextFireTime;
        private float m_reactionEndsAt;
        private int m_burstShotsRemaining;
        private bool m_rifleBurstActive;
        private ThiefNavigator m_navigator;

        public EnemyWeaponType WeaponType => m_weaponType;
        public float PreferredRange => m_preferredRange;
        public bool IsRocketLauncher => m_weaponType == EnemyWeaponType.RocketLauncher;
        public PlayerHealth Target => m_target;
        public bool IsAttackStationary => IsRocketLauncher && m_telegraph != null &&
            (m_telegraph.IsPreparing || m_telegraph.IsRecovering);
        public Vector3 AttackAimPoint => m_telegraph != null && m_telegraph.IsPreparing
            ? m_telegraph.AimPoint : TargetAimPoint;

        private void Awake()
        {
            m_animationDriver = GetComponentInChildren<ThiefAnimationDriver>(true);
            m_navigator = GetComponent<ThiefNavigator>();
            m_telegraph ??= GetComponent<ThreatTelegraph>();
            m_agent = GetComponent<NavMeshAgent>();
            m_audio = GetComponent<WeaponAudioEmitter>();
            if (m_audio == null) m_audio = gameObject.AddComponent<WeaponAudioEmitter>();
            m_aimDirection = transform.forward;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) m_tracerMaterial = new Material(shader);
        }

        private void LateUpdate()
        {
            bool visible = m_navigator == null || !m_navigator.IsCarrying;
            foreach (var renderer in m_heldWeaponRenderers)
                if (renderer != null) renderer.forceRenderingOff = !visible;
        }

        private void OnDestroy()
        {
            if (m_tracerMaterial != null) Destroy(m_tracerMaterial);
        }

        private void OnDisable()
        {
            if (IsServerInitialized) m_telegraph?.CancelServer();
        }

        public void SetTargetServer(PlayerHealth target)
        {
            if (!IsServerInitialized && NetworkObject != null && NetworkObject.IsSpawned) return;
            if (IsRocketLauncher && target != null) return; // Couch priority overrides retaliation/nearest-to-self policies.
            SetCombatTarget(target);
        }

        private void SetCombatTarget(PlayerHealth target)
        {
            if (target != null && !target.IsEnemyTargetable) target = null;
            if (m_target != target || m_targetTruck != null || m_targetHoverboard != null)
            {
                if (m_telegraph != null && (target == null || m_telegraph.IsPreparing)) m_telegraph.CancelServer();
                EndRifleBurstServer();
                m_reactionEndsAt = Time.time + m_reactionTime;
                m_burstShotsRemaining = Random.Range(m_minBurstShots, m_maxBurstShots + 1);
            }
            m_target = target;
            m_targetTruck = null;
            m_targetHoverboard = null;
        }

        public void SetTruckTargetServer(TruckController truck)
        {
            if (!IsServerInitialized || IsRocketLauncher) return;
            if (truck != null && DepotSafeZone.Contains(truck.transform.position)) truck = null;
            if (m_targetTruck != truck)
            {
                SetTargetServer(null);
                m_reactionEndsAt = Time.time + m_reactionTime;
                m_burstShotsRemaining = Random.Range(m_minBurstShots, m_maxBurstShots + 1);
            }
            m_targetTruck = truck;
        }

        internal void SetHoverboardTargetServer(MagneticHoverboardController board)
        {
            if (!IsServerInitialized || IsRocketLauncher) return;
            if (board != null && (board.IsDestroyed || board.Driver == null || board.HasThiefDriver ||
                DepotSafeZone.Contains(board.transform.position))) board = null;
            if (m_targetHoverboard == board) return;
            SetCombatTarget(null);
            m_reactionEndsAt = Time.time + m_reactionTime;
            m_burstShotsRemaining = Random.Range(m_minBurstShots, m_maxBurstShots + 1);
            m_targetHoverboard = board;
        }

        private void Update()
        {
            if (!IsServerInitialized) return;
            if (DepotSafeZone.Contains(transform.position) || (m_navigator != null && !m_navigator.CanAttack))
            {
                SetCombatTarget(null);
                return;
            }
            if (IsRocketLauncher && (m_navigator == null || !m_navigator.IsDeparting))
            {
                var health = GetComponent<ThiefHealth>();
                if (health == null || !health.IsAlive || health.IsBeingKnockedBack)
                {
                    SetCombatTarget(null);
                    return;
                }
                m_delivery ??= FindFirstObjectByType<DeliveryManager>();
                NetworkObject couch = m_delivery != null && TryGetComponent(out ThiefSpawnMember member) && m_delivery.TryGetDelivery(member.DeliveryId, out var job) ? job.Couch : null;
                if (couch == null) { SetCombatTarget(null); return; }
                if ((m_telegraph == null || !m_telegraph.IsPreparing) &&
                    (Time.time >= m_nextRocketTargetTime || m_target == null || !m_target.IsEnemyTargetable))
                {
                    m_nextRocketTargetTime = Time.time + m_rocketTargetInterval;
                    SetCombatTarget(FindClosestCouchEnemy(couch.transform.position));
                }
            }
            if (m_targetHoverboard != null ? m_targetHoverboard.IsDestroyed || m_targetHoverboard.Driver == null || m_targetHoverboard.HasThiefDriver || DepotSafeZone.Contains(m_targetHoverboard.transform.position) : m_targetTruck != null ? m_targetTruck.IsDestroyed || DepotSafeZone.Contains(m_targetTruck.transform.position) : m_target == null || !m_target.IsEnemyTargetable)
            {
                if (m_targetTruck == null) SetCombatTarget(null);
                EndRifleBurstServer();
                return;
            }
            Vector3 desired = (TargetAimPoint - GetMuzzlePosition()).normalized;
            if (m_telegraph == null || m_telegraph.Phase != ThreatAttackPhase.Locked)
                m_aimDirection = Vector3.RotateTowards(m_aimDirection, desired,
                    m_aimRotationSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f).normalized;
            if (IsRocketLauncher)
            {
                if (m_telegraph != null)
                {
                    UpdateRocketAttackServer(desired);
                    return;
                }
                if (Time.time >= m_reactionEndsAt && Time.time >= m_nextFireTime && CanShootTarget(desired))
                    FireRocketServer();
                return;
            }
            if (Time.time < m_reactionEndsAt || Time.time < m_nextFireTime || !CanShootTarget(desired)) return;

            FireServer();
            m_burstShotsRemaining--;
            if (m_burstShotsRemaining <= 0)
            {
                EndRifleBurstServer();
                m_burstShotsRemaining = Random.Range(m_minBurstShots, m_maxBurstShots + 1);
                m_nextFireTime = Time.time + m_burstCooldown;
            }
            else m_nextFireTime = Time.time + m_fireInterval;
        }

        private void UpdateRocketAttackServer(Vector3 desired)
        {
            if (m_telegraph.IsRecovering) return;
            if (m_telegraph.Phase == ThreatAttackPhase.Committed)
            {
                if (m_telegraph.Remaining <= 0f) m_telegraph.RecoverServer(m_settings.Combat.RocketRecovery);
                return;
            }
            if (m_telegraph.IsPreparing)
            {
                if (m_telegraph.Phase == ThreatAttackPhase.Preparing &&
                    m_telegraph.Remaining <= Mathf.Min(m_settings.Combat.RocketAimCommitLead, m_settings.Combat.RocketWindup))
                    m_telegraph.LockServer(GetRocketCommitPoint());
                if (m_telegraph.Remaining > 0f) return;
                Vector3 point = m_telegraph.AimPoint;
                if (DepotSafeZone.Intersects(GetMuzzlePosition(), point))
                { m_telegraph.CancelServer(); return; }
                m_aimDirection = (point - GetMuzzlePosition()).normalized;
                // Once committed, cover and dodges cause a real miss rather than a fresh aim check.
                FireRocketServer();
                return;
            }
            if (Time.time >= m_reactionEndsAt && Time.time >= m_nextFireTime && CanShootTarget(desired))
                m_telegraph.PrepareServer(m_target.NetworkObject, TargetAimPoint, m_settings.Combat.RocketWindup);
        }

        public static PlayerHealth FindClosestCouchEnemy(Vector3 couchPosition)
        {
            PlayerHealth closest = null;
            float distance = float.PositiveInfinity;
            foreach (PlayerHealth player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsEnemyTargetable) continue;
                float squared = (player.transform.position - couchPosition).sqrMagnitude;
                if (squared < distance) { distance = squared; closest = player; }
            }
            return closest;
        }

        [Server]
        private Vector3 GetRocketCommitPoint()
        {
            Vector3 point = TargetAimPoint;
            if (!(VehicleMissChance is float missChance) || !RollMiss(missChance)) return point;
            Vector3 origin = GetMuzzlePosition();
            Vector3 direction = GetMissDirection(origin, 0f, point, m_rocketWeapon?.ExplosionRadius ?? 0f);
            return origin + direction * Vector3.Distance(origin, point);
        }

        private void FireRocketServer()
        {
            if (m_rocketWeapon?.BulletPrefab == null || m_rocketWeapon.BulletPrefab.GetComponent<RocketProjectile>() == null) return;
            Vector3 origin = GetMuzzlePosition();
            Vector3 direction = m_aimDirection;
            if (m_telegraph == null && VehicleMissChance is float missChance && RollMiss(missChance))
                direction = GetMissDirection(origin, 0f, TargetAimPoint, m_rocketWeapon.ExplosionRadius);
            RocketProjectile rocket = Instantiate(m_rocketWeapon.BulletPrefab, origin,
                Quaternion.LookRotation(direction)).GetComponent<RocketProjectile>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rocket.gameObject, gameObject.scene);
            rocket.InitializeEnemyServer(GetComponent<ThiefHealth>(), m_rocketWeapon, m_hitMask);
            ServerManager.Spawn(rocket.NetworkObject);
            m_nextFireTime = Time.time + Mathf.Max(m_fireInterval, m_burstCooldown);
            m_telegraph?.CommitServer(.2f);
            ShowShotObserversRpc(origin, System.Array.Empty<Vector3>());
        }

        private bool IsSquadCollider(Collider collider) => m_navigator != null && m_navigator.CombatSquad != null &&
            m_navigator.CombatSquad.IgnoresCrewWeaponCollider(collider);

        private bool CanShootTarget(Vector3 desired)
        {
            Vector3 origin = GetMuzzlePosition();
            Vector3 offset = TargetAimPoint - origin;
            if (DepotSafeZone.Intersects(origin, TargetAimPoint) || offset.sqrMagnitude > m_range * m_range ||
                Vector3.Angle(m_aimDirection, desired) > m_requiredAimAngle) return false;
            int count = Physics.RaycastNonAlloc(origin, desired, m_hits, m_range, m_hitMask, QueryTriggerInteraction.Ignore);
            SortHits(count);
            for (int i = 0; i < count; i++)
            {
                if (m_hits[i].collider.transform.root == transform.root || IsSquadCollider(m_hits[i].collider)) continue;
                PlayerHealth hitPlayer = m_hits[i].collider.GetComponentInParent<PlayerHealth>();
                if (m_target != null && hitPlayer == m_target) return true;
                // Rocket thieves accept collateral risk; the projectile still
                // collides with this thief and its blast damages all nearby thieves.
                if (IsRocketLauncher && m_hits[i].collider.GetComponentInParent<ThiefHealth>() != null) return true;
                var hitBoard = m_hits[i].collider.GetComponentInParent<MagneticHoverboardController>();
                if (hitBoard != null && (hitBoard == m_targetHoverboard ||
                    m_target != null && hitBoard.Driver == m_target.NetworkObject)) return true;
                TruckController hitTruck = m_hits[i].collider.GetComponentInParent<TruckController>();
                return hitTruck != null && hitTruck == TargetTruck;
            }
            return false;
        }

        [Server]
        private void FireServer()
        {
            Vector3 origin = GetMuzzlePosition();
            CouchGuys.Gameplay.Pedestrians.PedestrianManager.ReportGunshotServer(origin);
            float distance01 = Mathf.Clamp01(Vector3.Distance(origin, TargetAimPoint) / m_range);
            bool moving = m_agent != null && m_agent.enabled && m_agent.velocity.sqrMagnitude > 0.2f;
            float accuracy = Mathf.Clamp01(m_baseAccuracy - distance01 * m_distanceAccuracyPenalty -
                (moving ? m_movingAccuracyPenalty : 0f));
            float spread = m_spreadAngle * Mathf.Lerp(1.8f, 0.25f, accuracy);
            bool miss = RollMiss(VehicleMissChance ?? m_missChance);
            Vector3 shotDirection = miss ? GetMissDirection(origin, spread) : m_aimDirection;

            m_damageByPlayer.Clear();
            m_dispatcherHits.Clear();
            m_damageByTruck.Clear();
            m_damageByHoverboard.Clear();
            m_damageByPedestrian.Clear();
            m_bloodHits.Clear();
            m_tracerEnds.Clear();
            for (int pellet = 0; pellet < m_pelletsPerShot; pellet++)
            {
                Vector3 direction = ApplySpread(shotDirection, spread);
                Vector3 end = origin + direction * m_range;
                int count = Physics.RaycastNonAlloc(origin, direction, m_hits, m_range, m_hitMask, QueryTriggerInteraction.Collide);
                SortHits(count);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = m_hits[i];
                    if (!CouchGuys.Gameplay.Pedestrians.PedestrianController.IsBulletHit(hit.collider) ||
                        hit.collider.transform.root == transform.root || IsSquadCollider(hit.collider)) continue;
                    end = hit.point;
                    if (DepotSafeZone.Intersects(origin, hit.point)) break;
                    var gnome = hit.collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.GardenGnome>();
                    if (gnome != null)
                    {
                        gnome.ApplyDamageServer(m_damagePerPellet, shotDirection, GetComponent<ThiefHealth>());
                        break;
                    }
                    var angryGnome=hit.collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.AngryGnome>();
                    if(angryGnome!=null){angryGnome.ApplyDamageServer(m_damagePerPellet,shotDirection);break;}
                    var dispatcher = hit.collider.GetComponentInParent<DeliveryNPC>();
                    if (dispatcher != null)
                    {
                        if (m_damagePerPellet > 0f) m_dispatcherHits.Add(dispatcher);
                        break;
                    }
                    var traffic = hit.collider.GetComponentInParent<Traffic.TrafficVehicleController>();
                    if (traffic != null)
                    {
                        traffic.ApplyBulletDamageServer(m_damagePerPellet, GetComponent<ThiefHealth>());
                        break;
                    }
                    var pedestrian = hit.collider.GetComponentInParent<CouchGuys.Gameplay.Pedestrians.PedestrianController>();
                    if (pedestrian != null)
                    {
                        if (!m_bloodHits.ContainsKey(pedestrian)) m_bloodHits.Add(pedestrian, hit);
                        m_damageByPedestrian.TryGetValue(pedestrian, out float total);
                        m_damageByPedestrian[pedestrian] = total + m_damagePerPellet;
                        break;
                    }
                    PlayerHealth health = hit.collider.GetComponentInParent<PlayerHealth>();
                    if (health != null && health.IsAlive)
                    {
                        m_damageByPlayer.TryGetValue(health, out float damage);
                        m_damageByPlayer[health] = damage + m_damagePerPellet;
                    }
                    else
                    {
                        var board = hit.collider.GetComponentInParent<MagneticHoverboardController>();
                        if (board != null)
                        {
                            m_damageByHoverboard.TryGetValue(board, out float boardDamage);
                            m_damageByHoverboard[board] = boardDamage + m_damagePerPellet;
                        }
                        TruckController truck = hit.collider.GetComponentInParent<TruckController>();
                        if (truck != null)
                        {
                            m_damageByTruck.TryGetValue(truck, out float damage);
                            m_damageByTruck[truck] = damage + m_damagePerPellet;
                        }
                    }
                    break;
                }
                m_tracerEnds.Add(end);
            }

            foreach (var dispatcher in m_dispatcherHits)
                dispatcher.ReactToAttackServer(shotDirection, m_knockbackForce);
            foreach (KeyValuePair<PlayerHealth, float> damage in m_damageByPlayer)
            {
                Vector3 impact = Vector3.ProjectOnPlane(damage.Key.transform.position - transform.position, Vector3.up).normalized;
                damage.Key.ApplyDamageServer(damage.Value, impact, m_knockbackForce);
            }
            foreach (KeyValuePair<TruckController, float> damage in m_damageByTruck)
                damage.Key.ApplyBulletDamageServer(damage.Value);
            foreach (var damage in m_damageByHoverboard)
                damage.Key.ApplyBulletDamageServer(damage.Value);
            foreach (var damage in m_damageByPedestrian)
            {
                RaycastHit bloodHit = m_bloodHits[damage.Key];
                damage.Key.ApplyBulletDamageServer(damage.Value, bloodHit.point, (bloodHit.point - origin).normalized, GetComponent<ThiefHealth>());
            }
            if (m_weaponType == EnemyWeaponType.AssaultRifle)
                m_rifleBurstActive = true;
            ShowShotObserversRpc(origin, m_tracerEnds.ToArray());
        }

        private static bool RollMiss(float chance) => Random.value * 100f < chance || chance >= 100f;

        private Vector3 GetMissDirection(Vector3 origin, float spread, Vector3? aimPoint = null, float clearance = 0f)
        {
            // Aim outside the target's bounding sphere, allowing room for pellet spread.
            var board = TargetBoard;
            var truck = TargetTruck;
            Transform targetRoot = board != null ? board.transform : truck != null ? truck.transform : m_target.transform;
            targetRoot.GetComponentsInChildren<Collider>(m_targetColliders);
            Bounds bounds = new Bounds(TargetAimPoint, Vector3.zero);
            foreach (Collider collider in m_targetColliders)
                if (collider.enabled && !collider.isTrigger) bounds.Encapsulate(collider.bounds);
            Vector3 offset = (aimPoint ?? bounds.center) - origin;
            float radius = bounds.extents.magnitude + clearance;
            float angle = Mathf.Asin(Mathf.Clamp01(radius / Mathf.Max(offset.magnitude, 0.01f))) * Mathf.Rad2Deg;
            angle += spread + Random.Range(2f, 6f);
            if (Random.value < 0.5f) angle = -angle;
            return Quaternion.LookRotation(offset.normalized) * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        }

        private void SortHits(int count)
        {
            for (int i = 1; i < count; i++)
            {
                RaycastHit value = m_hits[i];
                int j = i - 1;
                while (j >= 0 && m_hits[j].distance > value.distance) { m_hits[j + 1] = m_hits[j]; j--; }
                m_hits[j + 1] = value;
            }
        }

        [ObserversRpc(RunLocally = true)]
        private void ShowShotObserversRpc(Vector3 origin, Vector3[] ends)
        {
            m_animationDriver?.TriggerShoot();
            m_audio?.PlayShot((PlayerWeaponType)m_weaponType, origin, m_muzzle);
            if (ends == null) return;
            for (int i = 0; i < ends.Length; i++)
            {
                GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bullet.name = $"{m_weaponType}BulletVisual";
                if (bullet.TryGetComponent(out Collider collider)) Destroy(collider);
                bullet.AddComponent<EnemyBulletVisual>().Initialise(
                    origin, ends[i], m_tracerDuration, m_tracerWidth, m_tracerMaterial, m_tracerColour);
            }
        }

        [Server]
        private void EndRifleBurstServer()
        {
            if (!m_rifleBurstActive)
                return;

            m_rifleBurstActive = false;
            PlayRifleStopObserversRpc(GetMuzzlePosition());
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayRifleStopObserversRpc(Vector3 origin) => m_audio?.PlayRifleStop(origin);

        private Vector3 GetMuzzlePosition() =>
            m_muzzle != null ? m_muzzle.position : transform.position + Vector3.up * 1.1f;

        private static Vector3 ApplySpread(Vector3 forward, float angle)
        {
            if (angle <= 0f) return forward;
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
            Vector2 spread = Random.insideUnitCircle * Mathf.Tan(angle * Mathf.Deg2Rad);
            return rotation * new Vector3(spread.x, spread.y, 1f).normalized;
        }

    }
}
