using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    [DisallowMultipleComponent, RequireComponent(typeof(RogueCar))]
    public sealed partial class PoliceCar : MonoBehaviour
    {
        [SerializeField] private Transform m_model;
        [SerializeField, Min(.1f)] private float m_flashInterval = .26f;
        [SerializeField] private Color m_red = new(5f, .04f, .01f);
        [SerializeField] private Color m_blue = new(.02f, .6f, 6f);
        [Header("Twin assault rifles")]
        [SerializeField] private Transform m_leftMuzzle;
        [SerializeField] private Transform m_rightMuzzle;
        [SerializeField] private GameObject m_flash;
        [SerializeField] private WeaponAudioEmitter m_gunAudio;
        [SerializeField, Min(1f)] private float m_fireRange = 60f;
        [SerializeField, Min(.04f)] private float m_shotInterval = .08f;
        [SerializeField, Range(0f, 20f)] private float m_spread = 5f;
        [SerializeField, Min(0f)] private float m_damage = 3f;
        [Header("Rifle tracers")]
        [SerializeField, Min(.01f)] private float m_tracerDuration = .16f;
        [SerializeField, Min(.01f)] private float m_tracerWidth = .18f;
        [SerializeField, Min(.01f)] private float m_tracerLength = 3.5f;
        [SerializeField, ColorUsage(false, true)] private Color m_tracerColour = new(4f, 2.2f, .24f);
        private float m_nextShot;
        private bool m_fireRight;
        private Vector3 m_searchGoal;
        private TrafficManager.Pursuit m_case;
        private PoliceSettings m_policy;
        private TrafficVehicleController m_vehicle;
        private ThreatTelegraph m_cue;
        private Renderer[] m_lamps;
        private MaterialPropertyBlock m_light;
        private int m_slot, m_phase = -1;
        private Vector3 m_lastPosition, m_velocity, m_destination;
        private float m_readyAt;
        private GetawayRoadRouter m_roads;
        private System.Collections.Generic.List<Vector3> m_route;
        private int m_waypoint;
        private float m_replanAt;

        private void Awake()
        {
            m_vehicle = GetComponent<TrafficVehicleController>();
            m_cue = GetComponent<ThreatTelegraph>();
            m_lamps = System.Array.FindAll(m_model.GetComponentsInChildren<Renderer>(true),
                r => r.name.StartsWith("Siren_", System.StringComparison.Ordinal));
            m_light = new MaterialPropertyBlock();
        }

        internal void Assign(TrafficManager.Pursuit pursuit, PoliceSettings policy, int slot, GetawayRoadRouter roads)
        {
            m_case = pursuit;
            SetPursuitAudio(pursuit.Phase);
            m_policy = policy;
            m_roads = roads;
            m_slot = slot;
            m_lastPosition = pursuit.CrimeScene;
            m_readyAt = Time.time + policy.AttackSpacing;
        }

        internal void ReportDestroyed()
        {
            m_case?.Cars.Remove(this);
            m_case = null;
        }

        private readonly RaycastHit[] m_sightHits = new RaycastHit[16];
        private bool m_investigating;

        private static Component Mount(FishNet.Object.NetworkBehaviour actor)
        {
            if (actor is GetawayTruckController) return actor;
            var player = actor as PlayerHealth;
            var mount = RogueCar.GetMountedVehicle(player);
            if (mount == null && player != null && player.TryGetComponent(out PlayerTruckInteractor passenger))
                mount = passenger.CurrentPatrol != null ? passenger.CurrentPatrol : passenger.CurrentTruck;
            return mount;
        }

        internal bool CanSeeTarget()
        {
            var actor = m_case.Target;
            if (actor is PlayerHealth player && !player.IsEnemyTargetable) return false;
            Component mount = Mount(actor);
            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Transform target = mount != null ? mount.transform : actor.transform;
            Vector3 line = target.position + Vector3.up - origin;
            if (line.sqrMagnitude > m_policy.SightRange * m_policy.SightRange) return false;
            int count = Physics.RaycastNonAlloc(origin, line.normalized, m_sightHits, line.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = m_sightHits[i].collider.transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(target) && !hit.IsChildOf(actor.transform))
                    return false;
            }
            return count < m_sightHits.Length;
        }

        internal void Drive(RogueVehicleMotor motor, RogueCarSettings settings)
        {
            if (!OnDuty) { DriveCivilian(motor, settings); return; }
            if (DepotSafeZone.TryGetExterior(transform.position, 4f, out var exit))
            {
                m_cue.CancelServer();
                motor.Drive(settings, exit, settings.ReverseSpeed, 0f, Time.fixedDeltaTime);
                return;
            }
            var actor = m_case?.Target;
            var player = actor as PlayerHealth;
            if (actor != null && actor.IsSpawned && (!m_case.Visible || player != null && !player.IsEnemyTargetable))
            {
                m_cue.CancelServer();
                m_velocity = Vector3.zero;
                if (!m_investigating || m_lastPosition != m_case.CrimeScene ||
                    m_case.Phase != PolicePhase.Searching && m_searchGoal != m_case.CrimeScene)
                {
                    m_replanAt = 0;
                    m_route = null;
                    m_searchGoal = m_lastPosition = m_case.CrimeScene;
                }
                m_investigating = true;
                Vector3 delta = Vector3.ProjectOnPlane(m_searchGoal - transform.position, Vector3.up);
                if (m_case.Phase == PolicePhase.Searching &&
                    (delta.sqrMagnitude < 25f || DepotSafeZone.Contains(m_searchGoal)))
                {
                    Vector3 radial = Vector3.ProjectOnPlane(m_searchGoal - m_lastPosition, Vector3.up);
                    if (radial.sqrMagnitude < 1f) radial = transform.forward;
                    m_searchGoal = m_lastPosition + Quaternion.Euler(0f, m_slot % 2 == 0 ? 75f : -75f, 0f)
                        * radial.normalized * (12f + m_slot * 2f);
                    m_replanAt = 0;
                }
                if (!FollowRoad(motor, settings, m_searchGoal))
                {
                    if (DepotSafeZone.Intersects(transform.position, m_searchGoal)) motor.Stop(settings, true);
                    else motor.Drive(settings, m_searchGoal, settings.VehiclePursuitSpeed, 0f, Time.fixedDeltaTime);
                }
                return;
            }
            if (m_investigating)
            {
                m_investigating = false;
                m_route = null;
                m_replanAt = 0;
                m_lastPosition = actor != null ? actor.transform.position : transform.position;
            }
            if (actor == null || !actor.IsSpawned ||
                actor is ThiefHealth thief && !thief.IsAlive ||
                DepotSafeZone.Contains(actor.transform.position))
            {
                motor.Stop(settings, true);
                m_cue.CancelServer();
                m_readyAt = Time.time + 1f;
                return;
            }
            Component mounted = Mount(actor);
            Vector3 target = mounted != null ? mounted.transform.position : actor.transform.position;
            Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            Vector3 movement = Vector3.ProjectOnPlane(target - m_lastPosition, Vector3.up);
            m_velocity = Vector3.Lerp(m_velocity, Vector3.ClampMagnitude(movement / Time.fixedDeltaTime, 24f),
                Time.fixedDeltaTime * 5f);
            m_lastPosition = target;
            Vector3 rifleTarget = target + Vector3.up;
            if (Time.time >= m_nextShot && offset.sqrMagnitude <= m_fireRange * m_fireRange &&
                Vector3.Angle(transform.forward, offset) <= m_spread && CanSeeTarget() &&
                !DepotSafeZone.Intersects(transform.position, rifleTarget))
                TryFire(actor, mounted);
            if (!m_cue.IsPreparing && !m_cue.IsRecovering && m_cue.Phase != ThreatAttackPhase.Committed &&
                offset.magnitude > settings.ChargeRange && FollowRoad(motor, settings, target)) return;
            if (DepotSafeZone.Intersects(transform.position, target))
            {
                motor.Stop(settings, true);
                m_cue.CancelServer();
                return;
            }

            if (m_cue.Phase == ThreatAttackPhase.Committed)
            {
                if (m_cue.Remaining > 0f)
                {
                    var speed = mounted != null ? settings.VehicleRamSpeed : settings.MaxSpeed;
                    if (DepotSafeZone.Intersects(transform.position, transform.position + transform.forward * speed * Time.fixedDeltaTime))
                    { motor.Stop(settings, true); m_cue.CancelServer(); return; }
                    float steer = motor.Drive(settings, m_destination, speed, 0f, Time.fixedDeltaTime,
                        true, true, settings.ChargeTurnSpeed);
                    m_vehicle.UpdateRogueImpactsServer(steer * 32f);
                    return;
                }
                m_readyAt = Time.time + settings.ChargeRecovery;
                m_cue.RecoverServer(settings.ChargeRecovery);
            }
            if (m_cue.IsPreparing && m_cue.Remaining <= 0f)
            {
                Vector3 aim = Vector3.ProjectOnPlane(m_cue.AimPoint - transform.position, Vector3.up);
                float duration = mounted != null ? settings.VehicleRamDuration : settings.ChargeDuration;
                m_destination = transform.position + aim.normalized * (settings.MaxSpeed * duration + 12f);
                m_cue.CommitServer(duration, m_destination);
                return;
            }
            Vector3 goal = target;
            if (m_cue.IsPreparing) goal = m_cue.AimPoint;
            else if (!m_cue.IsRecovering && Time.time >= m_readyAt && Time.time >= m_case.AttackAt &&
                offset.magnitude <= settings.ChargeRange && Vector3.Angle(transform.forward, offset) < 27f)
            {
                m_case.AttackAt = Time.time + m_policy.AttackSpacing;
                goal += m_velocity * settings.ChargeAimCommitLead;
                m_cue.PrepareServer(null, goal, settings.ChargeWindup);
            }
            else if (offset.magnitude > settings.ChargeRange && m_slot > 0)
            {
                goal += m_velocity * m_policy.InterceptLead;
                if (m_slot >= 2)
                    goal += Vector3.Cross(Vector3.up, offset.normalized) * (m_slot % 2 == 0 ? 1 : -1) *
                        Mathf.Min(m_policy.FlankDistance, offset.magnitude - settings.ChargeRange);
            }
            float steering = motor.Drive(settings, goal, settings.VehiclePursuitSpeed, 0f, Time.fixedDeltaTime);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
        }

        // Fixed mounts. The driver controls the trigger, never the direction of the barrels.
        private void TryFire(Component actor, Component mount)
        {
            if (Time.time < m_nextShot) return;
            Transform muzzle = m_fireRight ? m_rightMuzzle : m_leftMuzzle;
            if (muzzle == null) return;
            Vector3 origin = muzzle.position;
            // Keep the cadence stable across fixed steps without banking shots during turns.
            m_nextShot = Mathf.Max(m_nextShot, Time.time - Time.fixedDeltaTime) + m_shotInterval;
            bool right = m_fireRight;
            m_fireRight = !right;

            Vector2 jitter = Random.insideUnitCircle * Mathf.Tan(m_spread * Mathf.Deg2Rad);
            Vector3 direction = transform.rotation * new Vector3(jitter.x, jitter.y, 1f).normalized;
            bool struck = TryGetRifleHit(origin, direction, out var hit);
            Vector3 end = struck ? hit.point : origin + direction * m_fireRange;
            if (DepotSafeZone.Intersects(origin, end)) return;
            if (actor is PlayerWeaponController weapons &&
                !weapons.FirePatrolRifleServer(this, origin, direction, hit, m_damage)) return;
            m_vehicle.PatrolShotObserversRpc(right, end);
            if (!struck || actor is PlayerWeaponController) return;
            Transform victim = hit.collider.transform;
            if (mount != null && victim.IsChildOf(mount.transform))
            {
                var truck = mount.GetComponent<TruckController>();
                if (truck != null) truck.ApplyBulletDamageServer(m_damage);
                else if (mount is PoliceCar patrol) patrol.Vehicle.ApplyBulletDamageServer(m_damage, actor);
                else if (mount is MagneticHoverboardController board) board.ApplyBulletDamageServer(m_damage);
            }
            else if (victim.IsChildOf(actor.transform))
            {
                if (actor is PlayerHealth player) player.ApplyDamageServer(m_damage, direction, 0f);
                else if (actor is ThiefHealth thief) thief.ApplyBulletDamageServer(m_damage, direction, 0f, hit.point);
            }
        }

        private bool TryGetRifleHit(Vector3 origin, Vector3 direction, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(origin, direction, m_sightHits, m_fireRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            // NonAlloc does not guarantee the closest hit when its buffer fills.
            var hits = count == m_sightHits.Length
                ? Physics.RaycastAll(origin, direction, m_fireRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : m_sightHits;
            if (hits != m_sightHits) count = hits.Length;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(transform) ||
                    m_driver != null && hit.collider.transform.IsChildOf(m_driver.transform) ||
                    !Pedestrians.PedestrianController.IsBulletHit(hit.collider)) continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider != null;
        }

        internal void ShowShot(bool right, Vector3 end)
        {
            Transform muzzle = right ? m_rightMuzzle : m_leftMuzzle;
            if (muzzle == null || m_vehicle.IsDestroyed) return;
            Vector3 origin = muzzle.position;
            m_gunAudio?.PlayShot(PlayerWeaponType.AssaultRifle, origin, muzzle);
            var pool = Feedback.LocalEffectPool.Current;
            pool?.Trace(origin, end, m_tracerDuration, m_tracerWidth * .5f, m_tracerColour, m_tracerLength);
            if (m_flash != null && (end - origin).sqrMagnitude > .001f)
                pool?.Play(m_flash, origin, Quaternion.LookRotation(end - origin), Vector3.one, .08f);
        }

        // Approach via the street network when a building blocks the direct chase.
        private bool FollowRoad(RogueVehicleMotor motor, RogueCarSettings settings, Vector3 target)
        {
            if (Time.time >= m_replanAt)
            {
                m_replanAt = Time.time + 1.4f;
                m_route = null;
                var start = transform.position;
                var sight = target - start;
                if (DepotSafeZone.Intersects(start, target) ||
                    Physics.SphereCast(start + Vector3.up, .65f, sight.normalized, out _, sight.magnitude - 2f,
                        ~0, QueryTriggerInteraction.Ignore))
                {
                    var road = m_roads.Nearest(target + m_velocity * (m_slot == 0 ? 0 : m_policy.InterceptLead));
                    if (road != null && m_roads.TryRoute(start, road.Coordinate, out m_route))
                        m_waypoint = 0;
                }
            }
            if (m_route == null) return false;
            while (m_waypoint < m_route.Count &&
                GetawayRouteFollower.ReachedWaypoint(m_route, m_waypoint, transform.position, 4f, 6f))
                m_waypoint++;
            if (m_waypoint >= m_route.Count) return false;
            Vector3 goal = GetawayRouteFollower.SteeringTarget(m_route, m_waypoint, transform.position, 7f);
            if (DepotSafeZone.Intersects(transform.position, goal)) return false;
            float steering = motor.Drive(settings, goal, settings.VehiclePursuitSpeed, 0f, Time.fixedDeltaTime);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
            return true;
        }

        private void LateUpdate()
        {
            if (s_units.Count > 0 && s_units[0] == this) UpdateSirens();
            bool active = LightsActive;
            int phase = active ? Mathf.FloorToInt(Time.time / m_flashInterval) % 2 : 2;
            if (phase == m_phase) return;
            m_phase = phase;
            foreach (var lamp in m_lamps)
            {
                bool red = lamp.name.StartsWith("Siren_Red", System.StringComparison.Ordinal);
                bool lit = active && red == (phase == 0);
                lamp.GetPropertyBlock(m_light, 0);
                m_light.SetColor("_EmissionColor", lit ? (red ? m_red : m_blue) : Color.black);
                m_light.SetColor("_BaseColor", lit ? (red ? m_red : m_blue) : Color.gray * .35f);
                lamp.SetPropertyBlock(m_light, 0);
            }
        }
    }
}
