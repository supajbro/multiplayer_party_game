using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    [DisallowMultipleComponent, RequireComponent(typeof(RogueCar))]
    public sealed class PoliceCar : MonoBehaviour
    {
        [SerializeField] private AudioSource m_siren;
        [SerializeField] private Transform m_model;
        [SerializeField, Min(.1f)] private float m_flashInterval = .26f;
        [SerializeField] private Color m_red = new(5f, .04f, .01f);
        [SerializeField] private Color m_blue = new(.02f, .6f, 6f);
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
            m_policy = policy;
            m_roads = roads;
            m_slot = slot;
            m_lastPosition = pursuit.LastKnown;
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
                mount = passenger.CurrentTruck;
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
            if (DepotSafeZone.TryGetExterior(transform.position, 4f, out var exit))
            {
                m_cue.CancelServer();
                motor.Drive(settings, exit, settings.ReverseSpeed, 0f, Time.fixedDeltaTime);
                return;
            }
            var actor = m_case?.Target;
            var player = actor as PlayerHealth;
            if (actor != null && actor.IsSpawned && !m_case.Visible)
            {
                m_cue.CancelServer();
                m_velocity = Vector3.zero;
                m_lastPosition = m_case.LastKnown;
                if (!m_investigating) m_replanAt = 0;
                m_investigating = true;
                Vector3 delta = Vector3.ProjectOnPlane(m_lastPosition - transform.position, Vector3.up);
                if (delta.sqrMagnitude < 25f) motor.Stop(settings, true);
                else if (!FollowRoad(motor, settings, m_lastPosition))
                {
                    if (DepotSafeZone.Intersects(transform.position, m_lastPosition)) motor.Stop(settings, true);
                    else motor.Drive(settings, m_lastPosition, settings.VehiclePursuitSpeed, 0f, Time.fixedDeltaTime);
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
            if (actor == null || !actor.IsSpawned || player != null && !player.IsEnemyTargetable ||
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
            if (m_cue.IsRecovering) { motor.Stop(settings); return; }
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
            else if (Time.time >= m_readyAt && Time.time >= m_case.AttackAt &&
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
            float approach = m_cue.IsPreparing ? settings.VehicleAimSpeed : settings.VehiclePursuitSpeed;
            float steering = motor.Drive(settings, goal, approach, 0f, Time.fixedDeltaTime);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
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

        private void OnDisable()
        {
            if (m_siren != null) m_siren.Stop();
        }

        private void LateUpdate()
        {
            bool active = m_vehicle.IsClientInitialized && m_vehicle.IsSpawned && !m_vehicle.IsDestroyed;
            if (active && !m_siren.isPlaying) m_siren.Play();
            if (!active && m_siren.isPlaying) m_siren.Stop();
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
