using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Enemies;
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
        private Vector3 m_waypoint;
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
                // Wait beside the dispenser, clear of the next couch.
                Vector3 depot = manager.CourierWaitingPosition(m_dispatcher);
                if ((depot - transform.position).sqrMagnitude > 25f)
                    WalkTo(depot);
                else
                {
                    Stop();
                    if (Time.time >= m_retryAt)
                    {
                        m_retryAt = Time.time + m_dispatchRetry;
                        manager.TryDispatchCourier(m_dispatcher, out m_jobId);
                    }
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
                    CarryTo(destination.DropPosition.position);
                else ReleaseCarryServer();
            }
            else if (!couch.IsLoaded && couch.IsPickupAvailable) ApproachGrip(couch);
            else WalkTo(couch.transform.position);
            DefendCouch(couch);
        }

        private void WalkTo(Vector3 goal)
        {
            if (Time.time >= m_nextDestination)
            {
                m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
                if (!NavMesh.SamplePosition(goal, out var hit, 5f, m_agent.areaMask)) { Stop(); return; }
                m_agent.speed = m_settings.MovementSpeed;
                m_agent.isStopped = false;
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

        private void CarryTo(Vector3 goal)
        {
            // The shared grip constraints move the agent manually while carrying.
            if (Time.time >= m_nextDestination || (m_waypoint - transform.position).sqrMagnitude < .09f)
            {
                m_nextDestination = Time.time + m_settings.DestinationUpdateInterval;
                m_waypoint = goal;
                if (NavMesh.SamplePosition(goal, out var hit, 5f, m_agent.areaMask) &&
                    m_agent.CalculatePath(hit.position, m_path))
                {
                    var corners = m_path.corners;
                    for (int i = 1; i < corners.Length; i++)
                        if ((corners[i] - transform.position).sqrMagnitude > .16f)
                        { m_waypoint = corners[i]; break; }
                }
            }
            TickCarryMovement(Vector3.ProjectOnPlane(m_waypoint - transform.position, Vector3.up).normalized);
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
