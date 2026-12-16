using CouchGuys.Gameplay.Depot;
using CouchGuys.Player;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Enemies
{
    public sealed partial class GrapplerThief
    {
        private readonly SyncVar<Vector3> m_groundAnchor = new();
        private readonly SyncVar<bool> m_groundApproaching = new();
        private NavMeshAgent m_approachAgent;
        private PlayerHealth m_approachTarget;
        private Vector3 m_groundDestination, m_lastApproachPosition;
        private float m_savedSpeed, m_savedAcceleration, m_savedStoppingDistance;
        private float m_nextGroundApproach, m_groundApproachEnds, m_lastApproachProgress;

        public bool IsGroundApproaching => m_groundApproaching.Value;

        // Called only by the server navigator, before its normal combat positioning.
        internal bool UpdateGroundApproachServer(NavMeshAgent agent, PlayerHealth target)
        {
            bool available = m_settings != null && m_settings.GroundApproachEnabled &&
                agent != null && agent.enabled && agent.isOnNavMesh &&
                m_health != null && m_health.IsAlive && !m_health.IsBeingKnockedBack &&
                m_navigator != null && !m_navigator.IsDeparting && !m_navigator.IsRidingHoverboard &&
                IsTargetable(target) && !DepotSafeZone.Contains(target.transform.position);
            if (IsGroundApproaching)
            {
                if (!available || target != m_approachTarget || Time.time >= m_groundApproachEnds ||
                    Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up).magnitude <= PreferredDistance + 1f ||
                    Vector3.Distance(transform.position, m_groundDestination) < .8f ||
                    !GroundRouteClear(agent, m_groundDestination) || !GroundAnchorSupported())
                {
                    StopGroundApproachServer();
                    return false;
                }
                if (Vector3.Distance(transform.position, m_lastApproachPosition) > .25f)
                {
                    m_lastApproachPosition = transform.position;
                    m_lastApproachProgress = Time.time;
                }
                if (Time.time - m_lastApproachProgress > .5f)
                {
                    StopGroundApproachServer();
                    return false;
                }
                FaceGroundAnchor();
                return true;
            }

            if (!available || Time.time < m_nextGroundApproach || IsAttackStationary ||
                (m_telegraph != null && (m_telegraph.IsPreparing || m_telegraph.IsRecovering ||
                    m_telegraph.Phase == ThreatAttackPhase.Committed)) ||
                Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up).magnitude <=
                    Mathf.Max(m_settings.GroundApproachStartDistance, PreferredDistance + 3f)) return false;

            // A failed shot candidate falls back to walking, with a short retry delay.
            m_nextGroundApproach = Time.time + .5f;
            if (!TryFindGroundAnchor(agent, target.transform.position, out Vector3 destination, out Vector3 anchor)) return false;
            m_approachAgent = agent;
            m_savedSpeed = agent.speed;
            m_savedAcceleration = agent.acceleration;
            m_savedStoppingDistance = agent.stoppingDistance;
            m_approachTarget = target;
            m_groundDestination = destination;
            m_groundAnchor.Value = anchor;
            agent.speed = Mathf.Max(agent.speed, m_settings.GroundApproachSpeed);
            agent.acceleration = Mathf.Max(agent.acceleration, m_settings.GroundApproachAcceleration);
            agent.stoppingDistance = .3f;
            agent.isStopped = false;
            if (!agent.SetDestination(destination))
            {
                StopGroundApproachServer();
                return false;
            }
            m_lastApproachPosition = transform.position;
            m_lastApproachProgress = Time.time;
            m_groundApproachEnds = Time.time + Mathf.Max(.1f, m_settings.GroundApproachMaxDuration);
            m_groundApproaching.Value = true;
            ShowShotObserversRpc(anchor, false);
            FaceGroundAnchor();
            return true;
        }

        private void FaceGroundAnchor()
        {
            Vector3 direction = Vector3.ProjectOnPlane(m_groundAnchor.Value - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction);
            m_approachAgent.updateRotation = false; // Normal grappler navigation also owns rotation.
        }

        private bool TryFindGroundAnchor(NavMeshAgent agent, Vector3 target, out Vector3 destination, out Vector3 anchor)
        {
            destination = anchor = default;
            Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            float travel = Mathf.Min(m_settings.GroundApproachRange, offset.magnitude - PreferredDistance);
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            // Shorter shots let the thief grapple up to an obstacle, then walk around it.
            for (int i = 0; i < 3; i++)
            {
                float distance = travel * (1f - i * .25f);
                if (distance < 3f) continue;
                Vector3 candidate = transform.position + offset.normalized * distance;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit nav, 1f, filter) ||
                    Mathf.Abs(nav.position.y - transform.position.y) > 1.5f ||
                    !GroundRouteClear(agent, nav.position)) continue;
                if (!Physics.Raycast(nav.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground,
                    3f, m_settings.GroundApproachMask, QueryTriggerInteraction.Ignore) ||
                    ground.normal.y < .7f || ground.rigidbody != null ||
                    Mathf.Abs(ground.point.y - nav.position.y) > .35f) continue;
                Vector3 point = ground.point + ground.normal * .05f;
                Vector3 rope = ground.point - m_muzzle.position;
                if (DepotSafeZone.Intersects(m_muzzle.position, point) ||
                    !Trace(m_muzzle.position, rope.normalized, rope.magnitude + .15f, out RaycastHit hit) ||
                    hit.collider != ground.collider || Vector3.Distance(hit.point, point) > .3f) continue;
                destination = nav.position;
                anchor = point;
                return true;
            }
            return false;
        }

        private bool GroundRouteClear(NavMeshAgent agent, Vector3 destination)
        {
            if (DepotSafeZone.Intersects(transform.position, destination) ||
                agent.Raycast(destination, out _)) return false;
            Vector3 offset = destination - transform.position;
            if (offset.sqrMagnitude < .01f) return true;
            float radius = Mathf.Max(.1f, agent.radius * .9f);
            Vector3 bottom = transform.position + Vector3.up * (radius + .15f);
            Vector3 top = transform.position + Vector3.up * Mathf.Max(radius + .15f, agent.height - radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, offset.normalized,
                m_hits, offset.magnitude, m_settings.HitMask, QueryTriggerInteraction.Ignore);
            if (count == m_hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!m_hits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        private bool GroundAnchorSupported()
        {
            return Physics.Raycast(m_groundAnchor.Value + Vector3.up * .2f, Vector3.down,
                out RaycastHit ground, .6f, m_settings.GroundApproachMask, QueryTriggerInteraction.Ignore) &&
                ground.normal.y >= .7f && ground.rigidbody == null;
        }

        private void StopGroundApproachServer()
        {
            if (m_approachAgent == null) return;
            m_groundApproaching.Value = false;
            m_missUntil = 0f;
            m_nextGroundApproach = Time.time + Mathf.Max(.1f, m_settings != null ? m_settings.GroundApproachCooldown : 2f);
            // Restore even when health has disabled the agent for ragdoll recovery.
            m_approachAgent.speed = m_savedSpeed;
            m_approachAgent.acceleration = m_savedAcceleration;
            m_approachAgent.stoppingDistance = m_savedStoppingDistance;
            if (m_approachAgent.enabled && m_approachAgent.isOnNavMesh)
            {
                m_approachAgent.ResetPath();
                m_approachAgent.velocity = Vector3.zero;
            }
            m_approachAgent = null;
            m_approachTarget = null;
        }
    }
}
