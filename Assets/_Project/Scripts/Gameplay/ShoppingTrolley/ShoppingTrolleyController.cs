using System.Collections.Generic;
using CouchGuys.Player;
using CouchGuys.Gameplay.Couch;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
namespace CouchGuys.Gameplay.ShoppingTrolley
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(NetworkObject),typeof(Rigidbody))]
    public sealed class ShoppingTrolleyController : NetworkBehaviour
    {
        public static readonly HashSet<ShoppingTrolleyController> Active=new();
        [SerializeField] ShoppingTrolleySettings m_settings;
        [SerializeField] Transform m_pushPoint,m_leftGrip,m_rightGrip,m_auraTarget;
        [SerializeField] Collider[] m_colliders;
        readonly SyncVar<NetworkObject> m_driver=new();
        readonly RaycastHit[] m_hits=new RaycastHit[32];
        readonly Collider[] m_overlaps=new Collider[32];
        Rigidbody m_body;
        Vector3 m_input,m_velocity;
        float m_lastInput;
        public ShoppingTrolleySettings Settings=>m_settings;
        public NetworkObject Driver=>m_driver.Value;
        public Transform PushPoint=>m_pushPoint;
        public Transform LeftGrip=>m_leftGrip;
        public Transform RightGrip=>m_rightGrip;
        public Transform AuraTarget=>m_auraTarget;
        public Collider[] Hull=>m_colliders;
        public Vector3 Velocity=>m_velocity;
        void Awake(){m_body=GetComponent<Rigidbody>();m_body.isKinematic=true;m_body.useGravity=false;}
        void OnEnable()=>Active.Add(this);
        public override void OnStartServer(){base.OnStartServer();m_body.isKinematic=true;m_body.useGravity=false;}
        public override void OnStartClient(){base.OnStartClient();m_body.isKinematic=true;m_body.useGravity=false;}
        public override void OnStopServer(){ReleaseDriver();m_velocity=Vector3.zero;base.OnStopServer();}
        void OnDisable(){Active.Remove(this);if(IsServerInitialized) ReleaseDriver();}
        public bool CanGrab(Vector3 position)
        {
            Vector3 local=transform.InverseTransformPoint(position);
            return Settings!=null && m_pushPoint!=null && local.z < -Settings.RearTolerance &&
                Vector3.ProjectOnPlane(position-m_pushPoint.position,Vector3.up).sqrMagnitude<=Settings.InteractionRange*Settings.InteractionRange;
        }
        public bool ContainsFeet(Vector3 feet,bool remaining)
        {
            Vector3 p=transform.InverseTransformPoint(feet);
            float margin=remaining?Settings.ExitMargin:0;
            return Mathf.Abs(p.x)<=Settings.BasketHalfSize.x+margin && Mathf.Abs(p.z)<=Settings.BasketHalfSize.y+margin &&
                p.y>=Settings.BasketFloor-.2f && p.y<=Settings.BasketFloor+(remaining?Settings.ExitHeight:Settings.EnterHeight);
        }
        internal bool TryGrab(PlayerShoppingTrolleyInteractor player)
        {
            if(!IsServerInitialized || Driver!=null || player==null || !player.CanPush || !CanGrab(player.transform.position))return false;
            m_driver.Value=player.NetworkObject;m_input=Vector3.zero;m_velocity=Vector3.zero;m_lastInput=Time.unscaledTime;return true;
        }
        internal void ReleaseDriver()
        {
            var old=Driver;m_driver.Value=null;m_input=Vector3.zero;
            if(old!=null && old.TryGetComponent(out PlayerShoppingTrolleyInteractor player))player.ClearPushServer(this);
        }
        internal void SetInput(NetworkObject player,Vector3 input)
        {
            if(player!=Driver || !Finite(input))return;
            m_input=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(input,Vector3.up),1);m_lastInput=Time.unscaledTime;
        }
        public static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
        void Update()
        {
            if(Settings==null)return;
            if(!IsServerInitialized)
            {
                // Keep the owner's character queries aligned with the smoothed client platform.
                if(IsClientInitialized){m_body.position=transform.position;m_body.rotation=transform.rotation;}
                return;
            }
            if(Driver!=null && (!Driver.IsSpawned || (!Driver.Owner.IsActive &&
                !(Driver.TryGetComponent(out DebugCouchBotController aiDriver) && aiDriver.IsAiTeammate)) ||
                !Driver.TryGetComponent(out PlayerShoppingTrolleyInteractor player) || !player.IsHealthy ||
                Vector3.Distance(player.transform.position,PushPoint.position)>Settings.BreakDistance))ReleaseDriver();
            if(Driver==null&&m_velocity.sqrMagnitude<.000001f)return;
            Simulate(Time.deltaTime);
        }
        internal void Simulate(float dt)
        {
            if(dt<=0 || Settings==null)return;
            Vector3 input=Driver!=null && Time.unscaledTime-m_lastInput<=Settings.InputTimeout?m_input:Vector3.zero;
            Vector3 desired=input*Settings.Speed*(Vector3.Dot(input,transform.forward)<-.3f?Settings.ReverseMultiplier:1);
            m_velocity=Vector3.MoveTowards(m_velocity,desired,(input.sqrMagnitude>.001f?Settings.Acceleration:Settings.Braking)*dt);
            Vector3 delta=m_velocity*dt;
            Quaternion rotation=transform.rotation;
            if(input.sqrMagnitude>.01f)rotation=Quaternion.RotateTowards(rotation,Quaternion.LookRotation(input,Vector3.up),Settings.TurnSpeed*dt);
            Vector3 position=transform.position;
            float distance=delta.magnitude;
            if(distance>.00001f)
            {
                int n=Physics.BoxCastNonAlloc(transform.TransformPoint(Settings.CollisionCentre),Settings.CollisionHalfSize,
                    delta/distance,m_hits,rotation,distance+Settings.CollisionSkin,Settings.ObstacleLayers,QueryTriggerInteraction.Ignore);
                float safe=distance;
                for(int i=0;i<n;i++)if(!Ignore(m_hits[i].collider))
                    safe=Mathf.Min(safe,Mathf.Max(0,m_hits[i].distance-Settings.CollisionSkin));
                if(n==m_hits.Length)safe=0;
                delta=delta.normalized*safe;
                if(safe<distance)m_velocity=Vector3.zero;
            }
            Vector3 next=position+delta;
            if(!TryGround(next,rotation,out float height,out Vector3 normal) ||
                Mathf.Abs(height-position.y)>Settings.MaximumStep){m_velocity=Vector3.zero;return;}
            next.y=height+Settings.GroundClearance;
            rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(rotation*Vector3.forward,normal).normalized,normal);
            int overlaps=Physics.OverlapBoxNonAlloc(next+rotation*Settings.CollisionCentre,Settings.CollisionHalfSize-Vector3.one*Settings.CollisionSkin,m_overlaps,rotation,Settings.ObstacleLayers,QueryTriggerInteraction.Ignore);
            if(overlaps==m_overlaps.Length){m_velocity=Vector3.zero;return;}
            for(int i=0;i<overlaps;i++)if(!Ignore(m_overlaps[i])){m_velocity=Vector3.zero;return;}
            // The swept kinematic hull owns motion. No competing wheel forces or dynamic carrier joints.
            m_body.position=next;m_body.rotation=rotation;
            transform.SetPositionAndRotation(next,rotation);
        }
        bool TryGround(Vector3 position,Quaternion rotation,out float height,out Vector3 normal)
        {
            height=0;normal=Vector3.zero;
            for(int i=0;i<5;i++)
            {
                Vector3 offset=i==4?Vector3.zero:new Vector3(i%2==0?-.5f:.5f,0,i/2==0?-.65f:.6f);
                Vector3 origin=position+rotation*offset+Vector3.up*Settings.GroundProbeHeight;
                int count=Physics.RaycastNonAlloc(origin,Vector3.down,m_hits,Settings.GroundProbeDistance,Settings.GroundLayers,QueryTriggerInteraction.Ignore);
                float closest=float.PositiveInfinity;RaycastHit found=default;
                for(int j=0;j<count;j++)
                {
                    var hit=m_hits[j];if(hit.distance>=closest || IgnoreGround(hit.collider))continue;
                    closest=hit.distance;found=hit;
                }
                if(count==m_hits.Length || float.IsPositiveInfinity(closest) || Vector3.Angle(found.normal,Vector3.up)>Settings.MaximumSlope)return false;
                height+=found.point.y;normal+=found.normal;
            }
            height/=5;normal.Normalize();return true;
        }
        bool IgnoreGround(Collider c)=>c==null || c.transform.IsChildOf(transform) ||
            c.GetComponentInParent<PlayerHealth>()!=null || c.GetComponentInParent<CouchCarryController>()!=null ||
            c.GetComponentInParent<ShoppingTrolleyController>()!=null;
        bool Ignore(Collider c)
        {
            if(c==null || c.transform.IsChildOf(transform))return true;
            var player=c.GetComponentInParent<PlayerShoppingTrolleyInteractor>();
            if(player!=null && (player.NetworkObject==Driver || player.RidingTrolley==this))return true;
            var couch=c.GetComponentInParent<CouchCarryController>();
            return couch!=null && couch.TrolleyTransport==this;
        }
        internal void IgnoreCharacter(CharacterController character,bool ignore)
        {if(character!=null && m_colliders!=null)foreach(var c in m_colliders)if(c!=null)Physics.IgnoreCollision(character,c,ignore);}
    }
}