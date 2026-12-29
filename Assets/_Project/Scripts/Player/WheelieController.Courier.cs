using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Networking;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Player
{
    public sealed partial class WheelieController
    {
        [Header("Doorstep Dash courier")]
        [SerializeField] private AudioSource m_chant;
        [SerializeField, Min(1f)] private float m_chantRange = 12f;
        [SerializeField, Min(.25f)] private float m_dispatchRetry = 2f;
        [SerializeField, Min(1f)] private float m_defenceRadius = 7f;

        private readonly SyncVar<bool> m_courier = new();
        private bool m_pendingCourier;
        private DeliveryNPC m_dispatcher;
        private int m_jobId;
        private float m_retryAt;
        private bool m_waitingForWork;
        [SerializeField] private GetawayTruckSettings m_couchNavigation;
        [SerializeField, Min(.1f)] private float m_courierWalkSpeed = 4.5f;
        private CouchClearancePath m_clearance;
        private Vector3 m_walkGoal;
        private Vector3 m_lastWalkPosition;
        private float m_checkProgressAt;
        private Vector3 m_waypoint;
        private bool m_clearedDepot;
        internal bool IsCourier => m_courier.Value;

        private void UpdateChant()
        {
            if (m_chant == null) return;
            var local = NetworkPlayerOwnership.LocalPlayer;
            float distance = local != null && m_health.IsAlive
                ? Vector3.Distance(local.transform.position, transform.position) : float.PositiveInfinity;
            if (distance >= m_chantRange)
            {
                if (m_chant.isPlaying) m_chant.Stop();
                return;
            }
            m_chant.volume = Mathf.SmoothStep(.65f, 0f, distance / m_chantRange);
            if (!m_chant.isPlaying) m_chant.Play();
        }

        private void TickCourierServer()
        {
            if (m_agent.enabled && !m_agent.isOnNavMesh && Time.time >= m_nextDestination)
            {
                m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
                if (NavMesh.SamplePosition(transform.position, out var floor, m_settings.NavigationSampleRadius, m_agent.areaMask))
                    m_agent.Warp(floor.position);
            }
            if (!m_agent.enabled || !m_agent.isOnNavMesh || GameplaySessionController.IsServerGameOver)
            {
                ReleaseCarryServer();
                Stop();
                m_target = null;
                return;
            }
            if (m_dispatcher == null || !m_dispatcher.isActiveAndEnabled || m_dispatcher.Manager == null)
            {
                m_dispatcher = null;
                foreach (var npc in DeliveryNPC.ActiveNpcs)
                    if (npc != null && npc.isActiveAndEnabled && npc.gameObject.scene == gameObject.scene && npc.Manager != null)
                    { m_dispatcher = npc; break; }
                if (m_dispatcher == null) { ReleaseCarryServer(); m_target = null; Stop(); return; }
            }

            var manager = m_dispatcher.Manager;
            if (m_jobId == 0 || !manager.TryGetDelivery(m_jobId, out var job))
            {
                ReleaseCarryServer();
                m_target = null;
                m_jobId = 0;
                if (Time.time < m_retryAt) { Stop(); return; }
                if (m_waitingForWork && !manager.HasCourierWork())
                {
                    m_retryAt = Time.time + m_dispatchRetry;
                    Stop();
                    return;
                }
                m_waitingForWork = false;
                if (!manager.CanTalkToDispatcher(m_dispatcher, transform.position))
                {
                    WalkTo(manager.DispatcherApproach(m_dispatcher, transform.position));
                    return;
                }
                Stop();
                TurnTowards(m_dispatcher.transform.position - transform.position);
                if (!manager.TalkToDispatcher(this, m_dispatcher, out m_jobId))
                {
                    m_waitingForWork = m_jobId == 0;
                    m_retryAt = Time.time + m_dispatchRetry;
                    m_nextDestination = 0f;
                }
                return;
            }

            var couch = job.Couch != null ? job.Couch.GetComponent<CouchCarryController>() : null;
            if (job.Status != DeliveryState.Transport || couch == null || couch.DeliveryId != m_jobId)
            { Stop(); m_target = null; return; }

            if (CarriedCouch != null && (CarriedCouch != couch || couch.IsLoaded || !couch.IsPickupAvailable))
                ReleaseCarryServer();
            if (CarriedCouch == couch)
            {
                var destination = manager.GetDestination(job.DestinationIndex);
                if (destination != null && destination.DropPosition != null)
                    CarryTo(manager.CourierDepot, destination.DropPosition.position);
                else ReleaseCarryServer();
            }
            else if (!couch.IsLoaded && couch.IsPickupAvailable) ApproachGrip(couch);
            else WalkTo(couch.transform.position);
            DefendCouch(couch);
        }

        private void WalkTo(Vector3 goal)
        {
            // Keep a valid route while the goal is stationary. Reissuing SetDestination
            // each scan can interrupt a pending path or an entrance traversal.
            if (m_agent.pathPending || m_agent.isOnOffMeshLink) return;
            bool stalled = false;
            if (Time.time >= m_checkProgressAt)
            {
                stalled = (transform.position - m_lastWalkPosition).sqrMagnitude < .04f;
                m_lastWalkPosition = transform.position;
                m_checkProgressAt = Time.time + 1f;
            }
            if (Time.time >= m_nextDestination &&
                (stalled || m_agent.isStopped || !m_agent.hasPath || m_agent.isPathStale ||
                 m_agent.pathStatus != NavMeshPathStatus.PathComplete || (goal - m_walkGoal).sqrMagnitude > .16f))
            {
                m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
                if (!NavMesh.SamplePosition(goal, out var hit, 3f, m_agent.areaMask)) { Stop(); return; }
                m_agent.speed = m_courierWalkSpeed;
                m_agent.isStopped = false;
                m_walkGoal = goal;
                m_agent.SetDestination(hit.position);
            }
            if (m_agent.velocity.sqrMagnitude > .01f) TurnTowards(m_agent.velocity);
        }

        private void ApproachGrip(CouchCarryController couch)
        {
            CouchCarryPoint nearest = null;
            float distance = float.PositiveInfinity;
            Vector3 origin = transform.position + Vector3.up * (.5f * m_settings.AgentHeight);
            for (int i = 0; i < CouchCarryController.MaximumCarryPoints; i++)
            {
                var point = couch.GetPoint(i);
                if (point == null || !point.IsAvailable) continue;
                float d = Vector3.Distance(origin, point.transform.position);
                if (d < distance) { nearest = point; distance = d; }
            }
            if (nearest != null && distance <= m_settings.CarryGrabRange + m_settings.AgentRadius &&
                couch.TryGrabPointServer(this, nearest.PointIndex))
            {
                m_nextDestination = 0f;
                return;
            }
            WalkTo(nearest != null ? nearest.transform.position : couch.transform.position);
        }

        private void CarryTo(DepotController depot, Vector3 goal)
        {
            // Steer the couch centre, not the offset grip. The hull needs more room
            // at doorways and corners than the small Wheelie navigation agent.
            var couch = CarriedCouch;
            Vector3 centre = couch.transform.position;
            if (Time.time >= m_nextDestination)
            {
                // A turn can swing the grip back across the clearance margin. Once the
                // pair has exited, don't pull it back to the door on the next replan.
                if (!m_clearedDepot && depot != null)
                {
                    Vector3 target = depot.CourierCarryTarget(transform.position, couch, goal);
                    m_clearedDepot = target == goal;
                    goal = target;
                }
                m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
                Vector3[] corners = null;
                if (m_couchNavigation != null)
                {
                    m_clearance ??= new CouchClearancePath();
                    m_clearance.TryBuild(couch, goal, m_couchNavigation, 5f, true, out corners, out _);
                }
                if (corners == null && NavMesh.SamplePosition(centre, out var start, 3f, m_agent.areaMask) &&
                    NavMesh.SamplePosition(goal, out var end, 5f, m_agent.areaMask) &&
                    NavMesh.CalculatePath(start.position, end.position, m_agent.areaMask, m_path))
                    corners = m_path.corners;
                m_waypoint = goal;
                if (corners != null)
                    for (int i = 1; i < corners.Length; i++)
                        if (Vector3.ProjectOnPlane(corners[i] - centre, Vector3.up).sqrMagnitude > .64f)
                        { m_waypoint = corners[i]; break; }
            }
            if (!m_clearedDepot && depot != null &&
                depot.TryGetCourierPassage(transform.position, centre, out Vector3 entrance))
            {
                CrossEntrance(couch, depot.transform, entrance);
                return;
            }
            TickCarryMovement(Vector3.ProjectOnPlane(m_waypoint - centre, Vector3.up).normalized);
        }

        private void CrossEntrance(CouchCarryController couch, Transform depot, Vector3 entrance)
        {
            // The normal grip correction pushes out along the couch's rotated end.
            // At a jamb that can pin the carrier against the wall while the couch
            // keeps going. Steer the agent down the opening independently instead.
            Vector3 right = depot.right, forward = depot.forward;
            Vector3 offset = transform.position - entrance;
            float lateral = Vector3.Dot(offset, right);
            float depth = Vector3.Dot(offset, forward);
            Vector3 cargo = couch.transform.position - entrance;
            float lead = Vector3.Dot(cargo, forward) - depth;
            // Stay behind the load if it catches on a post or another carrier.
            bool besideFrame = Mathf.Abs(lateral) > .8f && depth < 0f;
            float advance = besideFrame ? 0f : Mathf.Clamp01(lead - PlayerCouchCarrier.CarryDistance);
            Vector3 movement = -right * lateral + forward * advance;
            float step = couch.GetConfiguredCarrierMoveSpeedServer() * Time.deltaTime;
            m_agent.nextPosition = transform.position;
            m_agent.Move(Vector3.ClampMagnitude(movement, 1f) * step);
            transform.position = m_agent.nextPosition;

            // Let the carrier catch up before asking the physical couch to advance.
            m_carryIntent = Vector3.ClampMagnitude(forward * Mathf.Clamp01(2.5f - lead)
                - right * Vector3.Dot(cargo, right), 1f);
            TurnTowards(couch.transform.position - transform.position);
        }

        private bool ThreatensJob(ThiefHealth thief, CouchCarryController couch)
        {
            if (thief == null || !thief.IsSpawned || !thief.IsAlive || thief.gameObject.scene != gameObject.scene ||
                !thief.TryGetComponent(out ThiefNavigator navigator)) return false;
            if (navigator.CarriedCouch == couch) return true;
            return !navigator.IsCombatOnly && !navigator.IsCarrying &&
                thief.TryGetComponent(out ThiefSpawnMember member) && member.DeliveryId == m_jobId &&
                Vector3.Distance(thief.transform.position, couch.transform.position) <= m_defenceRadius;
        }

        private void DefendCouch(CouchCarryController couch)
        {
            if (Time.time >= m_nextScan)
            {
                m_nextScan = Time.time + m_settings.EnemyScanInterval;
                if (s_thieves == null || Time.time >= s_refreshThieves)
                {
                    s_thieves = FindObjectsByType<ThiefHealth>(FindObjectsSortMode.None);
                    s_refreshThieves = m_nextScan;
                }
                ThiefHealth best = null;
                float range = Mathf.Min(m_weapon.CurrentWeaponRange, m_settings.MaximumEngagementDistance);
                foreach (var thief in s_thieves)
                {
                    if (!ThreatensJob(thief, couch)) continue;
                    float distance = Vector3.Distance(transform.position, thief.transform.position);
                    if (distance > range || !m_weapon.HasWheelieLineOfSight(thief)) continue;
                    best = thief;
                    range = distance;
                }
                if (best != m_target) m_reactAt = Time.time + m_settings.ReactionTime;
                m_target = best;
            }
            if (!ThreatensJob(m_target, couch)) { m_target = null; return; }
            TurnTowards(m_target.transform.position - transform.position);
            if (Time.time >= m_reactAt) m_weapon.TryFireWheelieAtThiefServer(m_target);
        }
    }
}
