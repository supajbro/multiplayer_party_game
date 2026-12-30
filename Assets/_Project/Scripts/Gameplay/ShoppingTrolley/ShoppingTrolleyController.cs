using System.Collections.Generic;
using CouchGuys.Player;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Pedestrians;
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
        readonly RaycastHit[] m_pedestrianHits=new RaycastHit[64];
        readonly Collider[] m_pedestrianOverlaps=new Collider[64];
        readonly Vector3[] m_groundPoints=new Vector3[5];
        Rigidbody m_body;
        Vector3 m_input,m_velocity;
        bool m_reversing;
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
        internal void SetInput(NetworkObject player,Vector3 input,bool reversing=false)
        {
            if(player!=Driver || !Finite(input))return;
            m_input=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(input,Vector3.up),1);m_reversing=reversing;m_lastInput=Time.unscaledTime;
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
            // Bound travel per query so terrain support cannot be skipped on long frames.
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt/Mathf.Min(.02f,.1f/Mathf.Max(1,Mathf.Max(Settings.Speed,m_velocity.magnitude)))),1,64);
            for(int i=0;i<steps;i++)if(!SimulateStep(dt/steps))break;
        }
        bool SimulateStep(float dt)
        {
            Vector3 input=Driver!=null && Time.unscaledTime-m_lastInput<=Settings.InputTimeout?m_input:Vector3.zero;
            Vector3 desired=input*Settings.Speed*(m_reversing?Settings.ReverseMultiplier:1);
            m_velocity=Vector3.MoveTowards(m_velocity,desired,(input.sqrMagnitude>.001f?Settings.Acceleration:Settings.Braking)*dt);
            Vector3 delta=m_velocity*dt;
            Quaternion rotation=transform.rotation;
            if(input.sqrMagnitude>.01f)rotation=Quaternion.RotateTowards(rotation,Quaternion.LookRotation(m_reversing?-input:input,Vector3.up),Settings.TurnSpeed*dt);
            Vector3 position=transform.position;
            if(!TryMove(position,delta,ref rotation,out Vector3 next)){m_velocity=Vector3.zero;return false;}
            if(IsServerInitialized)HitPedestrians(position,rotation,next-position,m_velocity.magnitude);
            // The swept kinematic hull owns motion. No competing wheel forces or dynamic carrier joints.
            m_body.position=next;m_body.rotation=rotation;
            transform.SetPositionAndRotation(next,rotation);
            return true;
        }
        bool TryMove(Vector3 position,Vector3 delta,ref Quaternion rotation,out Vector3 next)
        {
            next=position+delta;
            if(!TryGround(next,rotation,out float height,out Vector3 normal))return false;
            next.y=height+Settings.GroundClearance;
            if(Mathf.Abs(next.y-position.y)>Settings.MaximumStep+.001f)return false;
            rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(rotation*Vector3.forward,normal).normalized,normal);

            // Lift onto a supported small step before sweeping forward. A horizontal
            // sweep at the old height treats curbs and uphill ground as walls.
            Vector3 raised=position+Vector3.up*Mathf.Max(0,next.y-position.y);
            if(!ClearSweep(position,raised,transform.rotation) || !ClearSweep(raised,next,rotation))return false;
            int overlaps=Physics.OverlapBoxNonAlloc(next+rotation*Settings.CollisionCentre,
                Vector3.Max(Vector3.one*.001f,Settings.CollisionHalfSize-Vector3.one*Settings.CollisionSkin),
                m_overlaps,rotation,Settings.ObstacleLayers,QueryTriggerInteraction.Ignore);
            if(overlaps==m_overlaps.Length)return false;
            for(int i=0;i<overlaps;i++)if(!Ignore(m_overlaps[i]))return false;
            return true;
        }
        bool ClearSweep(Vector3 from,Vector3 to,Quaternion rotation)
        {
            Vector3 delta=to-from;float distance=delta.magnitude;
            if(distance<.00001f)return true;
            int n=Physics.BoxCastNonAlloc(from+rotation*Settings.CollisionCentre,Settings.CollisionHalfSize,
                delta/distance,m_hits,rotation,distance+Settings.CollisionSkin,Settings.ObstacleLayers,QueryTriggerInteraction.Ignore);
            if(n==m_hits.Length)return false;
            System.Array.Sort(m_hits,0,n,GnomeSweepOrder);
            // The kinematic trolley stops before contact, so the fence never receives OnCollisionEnter.
            for(int i=0;i<n;i++)
            {
                var hit=m_hits[i];
                if(Ignore(hit.collider))continue;
                if (IsServerInitialized && m_velocity.sqrMagnitude > 1f &&
                    hit.collider.TryGetComponent<CouchGuys.Gameplay.Weapons.YardBBQ>(out var bbq))
                {
                    bbq.Strike();
                    continue;
                }
                if(hit.collider.TryGetComponent<CouchGuys.ProceduralGeneration.PicketFencePanel>(out var panel)
                    && IsServerInitialized && panel.HitTrolley(m_velocity,hit.normal))continue;
                return false;
            }
            return true;
        }
        void HitPedestrians(Vector3 position,Quaternion rotation,Vector3 delta,float speed)
        {
            if(speed<Settings.MinimumPedestrianImpactSpeed || delta.sqrMagnitude<.00000001f)return;
            Vector3 centre=position+rotation*Settings.CollisionCentre;
            int hits=Physics.BoxCastNonAlloc(centre,Settings.CollisionHalfSize,delta.normalized,
                m_pedestrianHits,rotation,delta.magnitude,~0,QueryTriggerInteraction.Collide);
            for(int i=0;i<hits;i++)HitPedestrian(m_pedestrianHits[i].collider,speed,m_pedestrianHits[i].point,delta.normalized);
            int overlaps=Physics.OverlapBoxNonAlloc(centre+delta,Settings.CollisionHalfSize,
                m_pedestrianOverlaps,rotation,~0,QueryTriggerInteraction.Collide);
            for(int i=0;i<overlaps;i++)
            {
                var c=m_pedestrianOverlaps[i];
                HitPedestrian(c,speed,c.ClosestPoint(centre+delta),delta.normalized);
            }
        }
        void HitPedestrian(Collider collider,float speed,Vector3 point,Vector3 direction)
        {
            var pedestrian=collider.GetComponentInParent<PedestrianController>();
            if(pedestrian!=null && pedestrian.IsAlive)
                pedestrian.ApplyVehicleImpactServer(speed,point,direction,Settings.MinimumPedestrianImpactSpeed, Driver);
        }
        bool TryGround(Vector3 position,Quaternion rotation,out float height,out Vector3 normal)
        {
            height=float.NegativeInfinity;normal=Vector3.zero;
            Quaternion heading=Quaternion.Euler(0,rotation.eulerAngles.y,0);
            for(int i=0;i<5;i++)
            {
                // Probe just beyond the swept hull so a curb is detected before
                // the obstacle skin reaches it. Probes stay vertical on slopes.
                Vector3 extent=Settings.CollisionHalfSize+Vector3.one*(Settings.CollisionSkin*2);
                Vector3 offset=i==4?Vector3.zero:new Vector3(Settings.CollisionCentre.x+(i%2==0?-extent.x:extent.x),
                    0,Settings.CollisionCentre.z+(i/2==0?-extent.z:extent.z));
                Vector3 origin=position+heading*offset+Vector3.up*Settings.GroundProbeHeight;
                int count=Physics.RaycastNonAlloc(origin,Vector3.down,m_hits,Settings.GroundProbeDistance,Settings.GroundLayers,QueryTriggerInteraction.Ignore);
                float closest=float.PositiveInfinity;RaycastHit found=default;
                for(int j=0;j<count;j++)
                {
                    var hit=m_hits[j];if(hit.distance>=closest || IgnoreGround(hit.collider))continue;
                    closest=hit.distance;found=hit;
                }
                if(count==m_hits.Length || float.IsPositiveInfinity(closest) || Vector3.Angle(found.normal,Vector3.up)>Settings.MaximumSlope)return false;
                m_groundPoints[i]=found.point;normal+=found.normal;
            }
            normal.Normalize();
            // Support the highest sampled surface in the fitted ground plane;
            // averaging heights embeds the hull in bumps and step edges.
            for(int i=0;i<5;i++)
            {
                Vector3 p=m_groundPoints[i];
                float support=p.y+(normal.x*(p.x-position.x)+normal.z*(p.z-position.z))/normal.y;
                height=Mathf.Max(height,support);
            }
            return true;
        }
        bool IgnoreGround(Collider c)=>c==null || c.transform.IsChildOf(transform) ||
            c.GetComponentInParent<CouchGuys.Gameplay.Gnomes.GardenGnome>()!=null ||
            c.GetComponentInParent<PlayerHealth>()!=null || c.GetComponentInParent<CouchCarryController>()!=null ||
            c.GetComponentInParent<PedestrianController>()!=null ||
            c.GetComponentInParent<ShoppingTrolleyController>()!=null;
        bool Ignore(Collider c)
        {
            if(c==null || c.transform.IsChildOf(transform))return true;
            var gnome=c.GetComponentInParent<CouchGuys.Gameplay.Gnomes.GardenGnome>();
            if(gnome!=null)
            {
                if(gnome.IsBroken)return true;
                if(m_velocity.magnitude<gnome.MinimumImpactSpeed)return false;
                // Predict passage locally; only the authoritative sweep can break the ornament.
                if(IsServerInitialized)gnome.ApplyImpactServer(m_velocity.magnitude,m_velocity,CouchGuys.Gameplay.Gnomes.GardenGnome.ResolveInstigator(Driver));
                return true;
            }
            if(c.GetComponentInParent<PedestrianController>()!=null)return true;
            var player=c.GetComponentInParent<PlayerShoppingTrolleyInteractor>();
            // A passenger can already occupy the basket before their ride RPC arrives.
            // Treat feet inside the basket as cargo too, so attachment latency (or a
            // passenger jumping/landing inside) cannot turn them into a blocking wall.
            if(player!=null && (player.NetworkObject==Driver || player.RidingTrolley==this ||
                (player.RidingTrolley==null && ContainsFeet(player.Feet,true))))return true;
            var couch=c.GetComponentInParent<CouchCarryController>();
            return couch!=null && couch.TrolleyTransport==this;
        }
        internal void IgnoreCharacter(CharacterController character,bool ignore)
        {if(character!=null && m_colliders!=null)foreach(var c in m_colliders)if(c!=null)Physics.IgnoreCollision(character,c,ignore);}
        static readonly System.Collections.Generic.IComparer<RaycastHit> GnomeSweepOrder =
            System.Collections.Generic.Comparer<RaycastHit>.Create((a,b)=>a.distance.CompareTo(b.distance));
    }
}
