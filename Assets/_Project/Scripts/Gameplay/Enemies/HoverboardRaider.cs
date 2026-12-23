using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Server-owned combat squad. Crew are saved network prefabs, never runtime-built hierarchies.</summary>
    [RequireComponent(typeof(MagneticHoverboardController))]
    public sealed class HoverboardRaider : NetworkBehaviour
    {
        private PhysicsQueryBuffer m_queries;
        [Header("Saved crew prefabs (combat-only navigators)")]
        [SerializeField] private NetworkObject m_driverPrefab;
        [SerializeField] private NetworkObject m_pistolPrefab;
        [SerializeField] private NetworkObject m_riflePrefab;
        [SerializeField] private Transform[] m_passengerAnchors = new Transform[3];
        [SerializeField, Range(0, 1)] private float m_rifleChance = .5f;
        [Header("Combat driving")]
        [SerializeField, Min(1)] private float m_pursuitSpeed = 7f;
        [SerializeField, Min(2)] private float m_attackDistance = 15f;
        [SerializeField, Min(.1f)] private float m_targetRefreshInterval = .5f;
        [SerializeField, Min(1)] private float m_damageMemorySeconds = 10f;
        [SerializeField, Min(0)] private float m_switchDelay = 2f;
        [SerializeField, Min(.1f)] private float m_stuckSeconds = 2f;
        [SerializeField, Min(.1f)] private float m_turretReactionTime = 1f;
        [Header("Player capture")]
        [SerializeField, Tooltip("Players can drive this board after its original enemy driver is killed. Capture preserves its remaining health.")]
        private bool m_allowPlayerCapture = true;
        [SerializeField, Tooltip("Rider pose and weapon tuning after capture. Vehicle health and handling keep their original settings.")]
        private MagneticHoverboardSettings m_capturedPlayerSettings;
        private readonly SyncVar<bool> m_driverDefeated = new();
        private readonly SyncVar<bool> m_captured = new();
        private MagneticHoverboardController m_board;
        private readonly List<ThiefNavigator> m_crew = new(4);
        private readonly List<DamageRecord> m_damage = new();
        private NavMeshPath m_path;
        private Vector3[] m_corners = new Vector3[16];
        private int m_cornerCount;
        private readonly Dictionary<PlayerHealth, float> m_scores = new();
        private float m_nextTarget, m_switchAt, m_reactionUntil, m_nextPath, m_stuckSince, m_reverseUntil;
        private Vector3 m_progressPosition;
        private bool m_crewCreated;
        private struct DamageRecord { public PlayerHealth Player; public float Amount, At; }
        public PlayerHealth Target { get; private set; }
        public MagneticHoverboardController Board => m_board != null ? m_board : m_board = GetComponent<MagneticHoverboardController>();
        public IReadOnlyList<ThiefNavigator> Crew => m_crew;
        public bool IsCaptured => m_captured.Value;
        public MagneticHoverboardSettings CapturedPlayerSettings => IsCaptured ? m_capturedPlayerSettings : null;
        public bool AllowsPlayerDriving => m_allowPlayerCapture && m_driverDefeated.Value && !Board.IsDestroyed;
        public Transform GetAnchor(int seat) => seat == 0 ? Board.DriverAnchor :
            seat > 0 && seat <= m_passengerAnchors.Length ? m_passengerAnchors[seat - 1] : null;

        private void Awake()
        {
            m_path = new NavMeshPath();
            m_captured.OnChange += OnCapturedChanged;
        }

        private void OnDestroy() => m_captured.OnChange -= OnCapturedChanged;

        private void OnCapturedChanged(bool previous, bool next, bool asServer)
        {
            Board.ApplyDriverSettings();
            Board.ResetCaptureWeaponCooldown();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            Board.ApplyDriverSettings();
        }

        public bool Owns(Collider collider)
        {
            if (collider == null) return false;
            if (collider.transform.IsChildOf(transform)) return true;
            var navigator = collider.GetComponentInParent<ThiefNavigator>();
            return navigator != null && navigator.CombatSquad == this;
        }

        // Former crewmates remain allies to one another, but the captured vehicle becomes a valid target.
        public bool IgnoresCrewWeaponCollider(Collider collider) => Owns(collider) &&
            (!IsCaptured || !collider.transform.IsChildOf(transform));

        [Server]
        internal void NotifyPlayerMountedServer()
        {
            if (!AllowsPlayerDriving || !Board.HasPlayerDriver) return;
            m_captured.Value = true;
            ReleaseCrewServer();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_driverDefeated.Value = false;
            m_captured.Value = false;
            m_progressPosition = transform.position;
            m_stuckSince = Time.time;
        }

        // Called by the server spawner after the board has spawned. Mount state is assigned before crew spawn.
        [Server]
        public bool SpawnCrewServer()
        {
            if (m_crewCreated || !IsSpawned || Board.IsDestroyed) return false;
            if (m_driverPrefab == null || m_pistolPrefab == null || m_riflePrefab == null ||
                m_passengerAnchors.Length != 3) return false;
            for (int i = 0; i < 4; i++)
                if (GetAnchor(i) == null) return false;
            m_crewCreated = true;
            for (int seat = 0; seat < 4; seat++)
            {
                var prefab = seat == 0 ? m_driverPrefab : Random.value < m_rifleChance ? m_riflePrefab : m_pistolPrefab;
                var anchor = GetAnchor(seat);
                NetworkObject instance = Instantiate(prefab, anchor.position, anchor.rotation);
                var navigator = instance.GetComponent<ThiefNavigator>();
                if (navigator == null || !navigator.IsCombatOnly)
                {
                    Destroy(instance.gameObject);
                    DespawnSquadServer();
                    return false;
                }
                navigator.AttachCombatBoardServer(this, seat);
                InstanceFinder.ServerManager.Spawn(instance);
                if (!instance.IsSpawned) { Destroy(instance.gameObject); DespawnSquadServer(); return false; }
                m_crew.Add(navigator);
                navigator.ConfigureTacticalSlotServer(seat, 4);
                if (seat == 0 && !Board.TryMountCombatDriverServer(navigator)) { DespawnSquadServer(); return false; }
            }
            return true;
        }

        [Server]
        public void RecordDamageServer(PlayerHealth attacker, float damage)
        {
            if (attacker == null || !attacker.IsEnemyTargetable || !float.IsFinite(damage) || damage <= 0) return;
            m_damage.Add(new DamageRecord { Player = attacker, Amount = damage, At = Time.time });
            m_nextTarget = 0;
        }

        internal PlayerHealth ChooseTargetServer()
        {
            m_scores.Clear();
            m_damage.RemoveAll(d => d.Player == null || Time.time - d.At > Mathf.Max(1, m_damageMemorySeconds));
            foreach (var hit in m_damage)
            {
                m_scores.TryGetValue(hit.Player, out float total);
                m_scores[hit.Player] = total + hit.Amount;
            }
            PlayerHealth nearest = null, aggressor = null;
            float distance = float.PositiveInfinity, highest = 0;
            foreach (var player in PlayerHealth.Instances)
            {
                if (player == null || !player.IsSpawned || !player.IsEnemyTargetable || DepotSafeZone.Contains(player.transform.position)) continue;
                float squared = (player.transform.position - transform.position).sqrMagnitude;
                if (squared < distance) { distance = squared; nearest = player; }
                if (m_scores.TryGetValue(player, out float score) && score > highest)
                { highest = score; aggressor = player; }
            }
            return aggressor != null ? aggressor : nearest;
        }

        private void Update()
        {
            if (!IsServerInitialized) return;
            // Losing a seat to knockback/grappling is not a kill. Track the original driver's health,
            // including when they were dismounted, and retain this state after their corpse despawns.
            if (!m_driverDefeated.Value && m_crew.Count > 0 && m_crew[0] != null &&
                m_crew[0].TryGetComponent(out ThiefHealth originalDriver) && !originalDriver.IsAlive)
                m_driverDefeated.Value = true;
            if (Time.time >= m_nextTarget || Target == null || !Target.IsEnemyTargetable)
            {
                m_nextTarget = Time.time + Mathf.Max(.1f, m_targetRefreshInterval);
                var next = ChooseTargetServer();
                if (next != Target && (Target == null || !Target.IsEnemyTargetable ||
                    DepotSafeZone.Contains(Target.transform.position) || Time.time >= m_switchAt))
                {
                    Target = next;
                    m_switchAt = Time.time + m_switchDelay;
                    m_reactionUntil = Time.time + m_turretReactionTime;
                }
            }
            // Player input owns steering and firing permanently after capture, including after dismounts.
            if (IsCaptured) return;
            if (Board.IsDestroyed || !HasLivingDriver())
            {
                ReleaseCrewServer();
                return;
            }
            if (CouchGuys.Networking.GameplaySessionController.IsServerGameOver || Target == null || !Target.IsEnemyTargetable || DepotSafeZone.Contains(Target.transform.position) || DepotSafeZone.Contains(transform.position))
            { Board.SetInputServer(Board.Driver, Vector2.zero); return; }
            Vector3 aim = Target.AimPoint - Board.WeaponOrigin;
            bool sight = HasClearShot(Target);
            DriveServer(sight);
            Board.SetCombatWeaponAimServer(Board.Driver, aim);
            if (sight && Time.time >= m_reactionUntil && aim.magnitude <= Board.Settings.BlastRange &&
                Vector3.Angle(Board.WeaponDirection, aim) < 8f) Board.TryShootServer(Board.Driver);
        }

        private bool HasLivingDriver() => Board.Driver != null && Board.Driver.TryGetComponent(out ThiefHealth health) &&
            health.IsAlive && Board.Driver.TryGetComponent(out ThiefNavigator navigator) && navigator.CombatSquad == this && navigator.IsRidingHoverboard;

        private bool HasClearShot(PlayerHealth player)
        {
            Vector3 origin = Board.WeaponOrigin;
            Vector3 delta = player.AimPoint - origin;
            if (DepotSafeZone.Intersects(origin, player.AimPoint)) return false;
            foreach (var hit in m_queries.Raycast(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Owns(hit.collider) || hit.collider.GetComponentInParent<PlayerHealth>() == player) continue;
                // Occupied player vehicles are valid combat targets too.
                if (player.TryGetComponent(out PlayerTruckInteractor truck) && truck.CurrentTruck != null &&
                    hit.collider.transform.IsChildOf(truck.CurrentTruck.transform)) continue;
                if (player.TryGetComponent(out PlayerHoverboardInteractor rider) && rider.CurrentBoard != null &&
                    hit.collider.transform.IsChildOf(rider.CurrentBoard.transform)) continue;
                return false;
            }
            return true;
        }

        private void DriveServer(bool sight)
        {
            Vector3 destination = Target.transform.position;
            float distance = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up).magnitude;
            if (sight && distance <= m_attackDistance)
            { Board.SetInputServer(Board.Driver, Vector2.zero); m_stuckSince = Time.time; m_progressPosition = transform.position; return; }
            if (Time.time >= m_nextPath)
            {
                m_nextPath = Time.time + .6f;
                m_path.ClearCorners();
                if (NavMesh.SamplePosition(transform.position, out var start, 6f, DepotSafeZone.ThiefAreaMask) &&
                    NavMesh.SamplePosition(destination, out var end, 6f, DepotSafeZone.ThiefAreaMask))
                    NavMesh.CalculatePath(start.position, end.position, DepotSafeZone.ThiefAreaMask, m_path);
                while ((m_cornerCount = m_path.GetCornersNonAlloc(m_corners)) == m_corners.Length)
                    m_corners = new Vector3[m_corners.Length * 2];
            }
            Vector3 waypoint = destination;
            for (int i = 0; i < m_cornerCount; i++)
            {
                Vector3 corner = m_corners[i];
                if (Vector3.ProjectOnPlane(corner - transform.position, Vector3.up).sqrMagnitude > 4f) { waypoint = corner; break; }
            }
            Vector3 direction = Vector3.ProjectOnPlane(waypoint - transform.position, Vector3.up);
            float angle = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
            if ((transform.position - m_progressPosition).sqrMagnitude > 1f)
            { m_progressPosition = transform.position; m_stuckSince = Time.time; }
            if (Time.time > m_stuckSince + m_stuckSeconds)
            { m_reverseUntil = Time.time + 1.2f; m_stuckSince = Time.time + 1.2f; }
            bool reverse = Time.time < m_reverseUntil || Mathf.Abs(angle) > 115f;
            float steering = Mathf.Clamp(angle / 40f, -1, 1) * (reverse ? -1 : 1);
            Vector3 heading = reverse ? -transform.forward : transform.forward;
            bool blocked = false;
            foreach (var hit in m_queries.SphereCast(transform.position + Vector3.up, .65f, heading, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Owns(hit.collider) || hit.normal.y > .65f || hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;
                blocked = true; steering = Vector3.Dot(hit.normal, transform.right) > 0 ? 1 : -1; break;
            }
            Vector3 travelPoint = transform.position + heading * 3f;
            if (DepotSafeZone.Intersects(transform.position, travelPoint))
            { Board.SetInputServer(Board.Driver, Vector2.zero); return; }
            float speed = Mathf.Min(m_pursuitSpeed, Board.Settings.MaximumForwardSpeed) * (blocked ? .25f : 1f);
            float throttle = reverse ? -speed / Mathf.Max(.1f, Board.Settings.ReverseSpeed) :
                speed / Mathf.Max(.1f, Board.Settings.MaximumForwardSpeed) * Mathf.Lerp(1f, .25f, Mathf.Clamp01(Mathf.Abs(angle) / 90f));
            Board.SetInputServer(Board.Driver, new Vector2(steering, Mathf.Clamp(throttle, -1, 1)));
        }

        [Server]
        public void ReleaseCrewServer()
        {
            foreach (var member in m_crew)
                if (member != null && member.IsSpawned) member.ReleaseHoverboardServer();
        }

        [Server]
        public void DespawnSquadServer()
        {
            foreach (var member in m_crew)
                if (member != null && member.IsSpawned) InstanceFinder.ServerManager.Despawn(member.NetworkObject);
            m_crew.Clear();
            if (IsSpawned) InstanceFinder.ServerManager.Despawn(NetworkObject);
        }

        public override void OnStopServer()
        {
            ReleaseCrewServer();
            base.OnStopServer();
        }
    }
}
