using CouchGuys.Gameplay.ShoppingTrolley;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class DebugCouchBotController
    {
        private PlayerShoppingTrolleyInteractor m_trolleyInteractor;
        private ShoppingTrolleyController m_assistedTrolley;

        private bool TickTrolleyHelper()
        {
            ResolveLivingLeader();
            m_trolleyInteractor ??= GetComponent<PlayerShoppingTrolleyInteractor>();
            ShoppingTrolleyController target = m_leader != null &&
                m_leader.TryGetComponent(out PlayerShoppingTrolleyInteractor leader)
                    ? leader.RidingTrolley : null;

            if (m_assistedTrolley != target ||
                (m_assistedTrolley != null && !m_assistedTrolley.IsSpawned))
                ReleaseTrolleyHelper();

            m_carrier.SetDebugBotMovementIntentServer(Vector3.zero);
            if (m_carrier.IsCarrying) m_carrier.ReleaseForAiServer();
            if (target == null || m_trolleyInteractor == null)
            {
                State = AiState.FollowPlayer;
                TickFollowPlayer();
                return true;
            }

            m_assistedTrolley = target;
            if (m_trolleyInteractor.PushingTrolley == target)
            {
                StopAgent();
                if (m_agent.enabled) m_agent.enabled = false;
                State = AiState.HoldTrolley;
                // Holding is deliberately idle: this role does not pick a driving destination.
                target.SetInput(m_networkObject, Vector3.zero);
                return true;
            }

            State = AiState.MoveToTrolley;
            if (target.Driver != null)
            {
                StopAgent(); // Never take the handle from a human or another teammate.
                return true;
            }
            if (!m_agent.enabled) ConfigureAgent();
            SetDestination(target.PushPoint.position, m_settings.ApproachSpeed,
                m_roleSettings.TrolleyStoppingDistance);
            Vector3 separation = Vector3.ProjectOnPlane(
                target.PushPoint.position - transform.position, Vector3.up);
            if (separation.sqrMagnitude <= m_roleSettings.TrolleyGrabDistance * m_roleSettings.TrolleyGrabDistance &&
                m_trolleyInteractor.TryGrabTrolleyForAiServer(target))
            {
                StopAgent();
                m_agent.enabled = false;
                State = AiState.HoldTrolley;
            }
            return true;
        }

        private void ReleaseTrolleyHelper(bool resumeNavigation = true)
        {
            if (m_trolleyInteractor != null && m_trolleyInteractor.IsServerInitialized)
                m_trolleyInteractor.ReleaseTrolleyForAiServer();
            m_assistedTrolley = null;
            if (resumeNavigation && m_agent != null && !m_agent.enabled &&
                m_health != null && m_health.IsAlive && !m_health.IsReturningToRing)
                ConfigureAgent();
        }
    }
}
