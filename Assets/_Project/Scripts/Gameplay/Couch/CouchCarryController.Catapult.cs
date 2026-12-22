using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
namespace CouchGuys.Gameplay.Couch
{
    public sealed partial class CouchCarryController
    {
        private readonly SyncVar<bool> m_catapultFlight=new();
        private float m_catapultUntil,m_catapultStarted,m_catapultGravity,m_catapultDamping;
        private double m_catapultAt;
        private bool m_catapultPending,m_catapultUseGravity;
        private Vector3 m_catapultVelocity;
        public bool CatapultInFlight => m_catapultFlight.Value;
        [Server]
        internal bool TryCatapultLaunchServer(Vector3 velocity,float gravity,float duration,float cooldown)
        {
            if(IsLoaded || IsSled || !IsPickupAvailable || m_rigidbody==null || m_rigidbody.isKinematic || m_catapultFlight.Value)return false;
            foreach(var occupant in m_serverOccupants)
                if(occupant!=null && (!(occupant is PlayerCouchCarrier player) ||
                    !player.TryGetComponent(out PlayerHealth health) || !health.CanCatapultLaunchServer))return false;
            bool launched=false;
            double launchAt=CouchGuys.ProceduralGeneration.GoldenCouchCatapult.Clock+.2d;
            foreach(var carrier in m_serverOccupants)
                if(carrier is PlayerCouchCarrier player && player.TryGetComponent(out PlayerHealth health))
                    launched|=health.TryCatapultLaunchServer(velocity,duration,cooldown,launchAt);
            if(!launched)return false;
            LaunchSurfersObserversRpc(velocity, launchAt);
            m_catapultFlight.Value=true;m_catapultUntil=Time.time+duration+.2f;m_catapultStarted=Time.time+.2f;m_catapultGravity=gravity;
            m_catapultDamping=m_rigidbody.linearDamping;m_rigidbody.linearDamping=0;
            m_catapultAt=launchAt;m_catapultPending=true;m_catapultVelocity=velocity;
            m_catapultUseGravity=m_rigidbody.useGravity;m_rigidbody.useGravity=false;
            m_rigidbody.linearVelocity=Vector3.zero;m_rigidbody.angularVelocity=Vector3.zero;
            m_smoothedCarryVelocity=Vector3.zero;m_rigidbody.WakeUp();
            return true;
        }
        private bool UpdateCatapultFlightServer()
        {
            if(!m_catapultFlight.Value)return false;
            if(m_catapultPending)
            {
                if(CouchGuys.ProceduralGeneration.GoldenCouchCatapult.Clock<m_catapultAt)return true;
                m_catapultPending=false;m_rigidbody.useGravity=m_catapultUseGravity;
                m_rigidbody.linearVelocity=m_catapultVelocity;
            }
            if(Time.time>=m_catapultUntil || (Time.time>m_catapultStarted+.35f && Time.fixedTime-m_lastGroundContactTime<=Time.fixedDeltaTime*1.5f))
            {
                m_catapultFlight.Value=false;m_rigidbody.linearDamping=m_catapultDamping;return false;
            }
            // Match the CharacterController's gravity instead of fighting the grips with
            // spring forces, horizontal speed caps and a different ballistic trajectory.
            m_rigidbody.AddForce(Vector3.up*(m_catapultGravity-Physics.gravity.y),ForceMode.Acceleration);
            return true;
        }
    }
}
