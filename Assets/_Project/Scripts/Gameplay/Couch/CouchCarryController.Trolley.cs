using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Player;
using FishNet.Object.Synchronizing;
using FishNet.Component.Transforming;
using UnityEngine;
namespace CouchGuys.Gameplay.Couch
{
    public struct TrolleyCouchPose
    {
        public FishNet.Object.NetworkObject Trolley;
        public Vector3 Position;
        public Quaternion Rotation;
    }
    public sealed partial class CouchCarryController
    {
        readonly SyncVar<TrolleyCouchPose> m_trolleyPose=new(new SyncTypeSettings(.05f));
        ShoppingTrolleyController m_transportCart,m_collisionCart;
        Matrix4x4 m_transportMatrix;
        Quaternion m_transportRotation;
        Vector3 m_renderTrolleyLocal;
        Quaternion m_renderTrolleyRotation=Quaternion.identity;
        public ShoppingTrolleyController TrolleyTransport=>m_trolleyPose.Value.Trolley!=null&&m_trolleyPose.Value.Trolley.IsSpawned?
            m_trolleyPose.Value.Trolley.GetComponent<ShoppingTrolleyController>():null;
        internal void UpdateTrolleyTransportServer()
        {
            if(!IsServerInitialized || m_rigidbody==null)return;
            ShoppingTrolleyController cart=null;
            if(!IsLoaded && !IsSled && ActiveCarrierCount>0)
            {
                foreach(var occupant in m_serverOccupants)
                {
                    if(occupant==null)continue;
                    if(occupant is not PlayerCouchCarrier player || !player.TryGetComponent(out PlayerShoppingTrolleyInteractor interactor) ||
                        interactor.RidingTrolley==null){cart=null;break;}
                    if(cart!=null && cart!=interactor.RidingTrolley){cart=null;break;}
                    cart=interactor.RidingTrolley;
                }
            }
            if(cart!=null)
            {
                Matrix4x4 current=cart.transform.localToWorldMatrix;Quaternion rotation=cart.transform.rotation;
                if(m_transportCart==cart)
                {
                    m_rigidbody.position=current.MultiplyPoint3x4(m_transportMatrix.inverse.MultiplyPoint3x4(m_rigidbody.position));
                    Quaternion turn=rotation*Quaternion.Inverse(m_transportRotation);
                    m_rigidbody.rotation=turn*m_rigidbody.rotation;
                    if(!m_rigidbody.isKinematic)
                    {
                        m_rigidbody.linearVelocity=turn*m_rigidbody.linearVelocity;
                        m_rigidbody.angularVelocity=turn*m_rigidbody.angularVelocity;
                    }
                    transform.SetPositionAndRotation(m_rigidbody.position,m_rigidbody.rotation);
                }
                m_transportCart=cart;m_transportMatrix=current;m_transportRotation=rotation;
                m_trolleyPose.Value=new TrolleyCouchPose{Trolley=cart.NetworkObject,
                    Position=cart.transform.InverseTransformPoint(m_rigidbody.position),
                    Rotation=Quaternion.Inverse(rotation)*m_rigidbody.rotation};
            }
            else
            {
                if(m_transportCart!=null && !m_rigidbody.isKinematic)m_rigidbody.linearVelocity+=m_transportCart.Velocity;
                m_transportCart=null;
                if(!ReferenceEquals(m_trolleyPose.Value.Trolley,null))m_trolleyPose.Value=default;
            }
            ApplyTrolleyCollision(cart);
        }
        void ApplyTrolleyCollision(ShoppingTrolleyController cart)
        {
            if(ReferenceEquals(m_collisionCart,cart))return;
            var network=GetComponent<NetworkTransform>();
            if(m_collisionCart!=null)
            {
                foreach(var hull in m_collisionCart.Hull)foreach(var own in m_colliders)
                    if(hull!=null&&own!=null)Physics.IgnoreCollision(hull,own,false);
            }
            m_collisionCart=cart;
            if(cart!=null)
            {
                foreach(var hull in cart.Hull)foreach(var own in m_colliders)
                    if(hull!=null&&own!=null)Physics.IgnoreCollision(hull,own,true);
                m_renderTrolleyLocal=m_trolleyPose.Value.Position;m_renderTrolleyRotation=m_trolleyPose.Value.Rotation;
            }
            if(network!=null)
            {
                network.SetSynchronizePosition(cart==null);network.SetSynchronizeRotation(cart==null);
                if(cart==null && IsServerInitialized)network.Teleport();
            }
        }
        bool RenderTrolleyTransport()
        {
            if(IsServerInitialized){UpdateTrolleyTransportServer();return false;}
            var pose=m_trolleyPose.Value;var cart=TrolleyTransport;ApplyTrolleyCollision(cart);
            if(cart==null)return false;
            float t=1-Mathf.Exp(-cart.Settings.LocalPoseSmoothing*Time.deltaTime);
            m_renderTrolleyLocal=Vector3.Lerp(m_renderTrolleyLocal,pose.Position,t);
            m_renderTrolleyRotation=Quaternion.Slerp(m_renderTrolleyRotation,pose.Rotation,t);
            transform.SetPositionAndRotation(cart.transform.TransformPoint(m_renderTrolleyLocal),
                cart.transform.rotation*m_renderTrolleyRotation);
            if(m_rigidbody!=null){m_rigidbody.position=transform.position;m_rigidbody.rotation=transform.rotation;}
            return true;
        }
    }
}