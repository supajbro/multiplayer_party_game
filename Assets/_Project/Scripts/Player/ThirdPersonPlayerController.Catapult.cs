using UnityEngine;
namespace CouchGuys.Player
{
    public sealed partial class ThirdPersonPlayerController
    {
        private float m_catapultFlightUntil, m_catapultTakeoffTime;
        private double m_nextCatapultLaunch;
        private bool m_catapultPending;
        private double m_catapultAt;
        private Vector3 m_catapultVelocity;
        private float m_catapultDuration;
        public bool CatapultInFlight => Time.time<m_catapultFlightUntil &&
            !(Time.time>m_catapultTakeoffTime+.25f && IsGrounded && m_verticalVelocity<=0f);
        internal bool TryLaunchFromCatapult(Vector3 velocity,float duration,float cooldown,double launchAt=0)
        {
            if(!isActiveAndEnabled || m_externalControlPaused || m_movementLocked || Time.timeAsDouble<m_nextCatapultLaunch)return false;
            if(m_worldGrappleActive)SetWorldGrapple(false,default,null);
            m_nextCatapultLaunch=Time.timeAsDouble+cooldown;
            if(launchAt>CouchGuys.ProceduralGeneration.GoldenCouchCatapult.Clock)
            {
                m_catapultPending=true;m_catapultAt=launchAt;m_catapultVelocity=velocity;m_catapultDuration=duration;
                return true;
            }
            BeginCatapultFlight(velocity,duration);
            return true;
        }
        private bool WaitForCatapultTakeoff()
        {
            if(!m_catapultPending)return false;
            if(CouchGuys.ProceduralGeneration.GoldenCouchCatapult.Clock<m_catapultAt)return true;
            m_catapultPending=false;BeginCatapultFlight(m_catapultVelocity,m_catapultDuration);return false;
        }
        private void BeginCatapultFlight(Vector3 velocity,float duration)
        {
            m_catapultTakeoffTime=Time.time;m_catapultFlightUntil=Time.time+duration;
            m_externalVelocity=Vector3.ProjectOnPlane(velocity,Vector3.up);m_verticalVelocity=velocity.y;
            m_currentSpeed=0;MovementIntent=Vector3.zero;m_fountainTakeoffPending=true;m_jetpackWasFlying=false;
            m_grappleFlightUntil=Time.time+duration;m_grappleFlightDrag=0;m_grappleFlightGravity=1;
        }
    }
}
