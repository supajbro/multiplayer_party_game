using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Input;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Component.Transforming;
using FishNet.Transporting;
using UnityEngine;
namespace CouchGuys.Player
{
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(NetworkObject),typeof(PlayerInputReader),typeof(CharacterController))]
    public sealed class PlayerShoppingTrolleyInteractor : NetworkBehaviour
    {
        readonly SyncVar<NetworkObject> m_push=new(),m_ride=new();
        readonly SyncVar<Vector3> m_localPosition=new(new SyncTypeSettings(.05f));
        readonly SyncVar<float> m_localYaw=new(new SyncTypeSettings(.05f));
        Vector3 m_grabPosition;
        Quaternion m_grabRotation;
        float m_grabElapsed;
        RobotHoverVFX m_hoverVFX;
        PlayerInputReader m_input;ThirdPersonPlayerController m_controller;CharacterController m_capsule;
        [SerializeField] CapsuleCollider m_driverHitbox;
        NetworkTransform m_network;PlayerCouchCarrier m_carrier;PlayerHealth m_health;
        ShoppingTrolleyController m_nearby,m_appliedPush,m_appliedRide;
        Matrix4x4 m_previousPlatform;Quaternion m_previousRotation;
        Vector3 m_smoothedLocal;float m_smoothedYaw,m_nextInput,m_nextPrompt,m_nextInteract,m_lastRideUpdate,m_lastServerInteract;
        bool m_applied,m_exitRequested;
        public ShoppingTrolleyController PushingTrolley=>Resolve(m_push.Value);
        public ShoppingTrolleyController RidingTrolley=>Resolve(m_ride.Value);
        public bool IsPushing=>PushingTrolley!=null;
        public bool IsHealthy=>m_health==null || m_health.IsAlive&&!m_health.IsKnockedDown&&!m_health.HasReviveInteraction;
        public bool CanPush=>IsHealthy && !IsPushing && RidingTrolley==null && (m_carrier==null||!m_carrier.IsCarrying) && FreeOfVehicles();
        bool FreeOfVehicles()=>!(TryGetComponent(out PlayerHoverboardInteractor h)&&h.IsMounted) &&
            !(TryGetComponent(out PlayerTruckInteractor t)&&(t.CurrentPatrol!=null||t.CurrentTruck!=null||t.CurrentFlameCouch!=null)) &&
            !CouchGuys.Networking.GameplaySessionController.IsServerGameOver;
        static ShoppingTrolleyController Resolve(NetworkObject o)=>o!=null&&o.IsSpawned&&o.gameObject.activeInHierarchy?o.GetComponent<ShoppingTrolleyController>():null;
        public Vector3 Feet=>transform.TransformPoint(m_capsule.center)-Vector3.up*(m_capsule.height*.5f);
        public string InteractionPrompt=>IsPushing?"Press E to Release Trolley":HasPriorityWorldInteraction()?"Press E to Push Trolley":null;
        void Awake()
        {
            m_hoverVFX=GetComponent<RobotHoverVFX>();
            m_input=GetComponent<PlayerInputReader>();m_controller=GetComponent<ThirdPersonPlayerController>();
            m_capsule=GetComponent<CharacterController>();m_network=GetComponent<NetworkTransform>();
            m_carrier=GetComponent<PlayerCouchCarrier>();m_health=GetComponent<PlayerHealth>();
            m_push.OnChange+=OnAttachment;m_ride.OnChange+=OnAttachment;
        }
        void OnDestroy(){m_push.OnChange-=OnAttachment;m_ride.OnChange-=OnAttachment;}
        public override void OnStartClient(){base.OnStartClient();ApplyState();}
        public override void OnStopServer(){EndAttachments();base.OnStopServer();}
        public override void OnStopClient(){Restore();base.OnStopClient();}
        public bool HasPriorityWorldInteraction()
        {
            if(IsPushing)return true;
            if(!IsOwner||!CanPush)return false;
            if(Time.unscaledTime<m_nextPrompt)return m_nearby!=null&&m_nearby.Driver==null&&m_nearby.CanGrab(transform.position);
            m_nearby=null;float closest=float.PositiveInfinity;
            foreach(var trolley in ShoppingTrolleyController.Active)
            {
                if(trolley==null||!trolley.IsSpawned||trolley.Driver!=null||!trolley.CanGrab(transform.position))continue;
                float d=(transform.position-trolley.PushPoint.position).sqrMagnitude;
                if(d<closest){closest=d;m_nearby=trolley;}
            }
            m_nextPrompt=Time.unscaledTime+(m_nearby!=null?m_nearby.Settings.PromptInterval:.1f);
            return m_nearby!=null;
        }
        void Update()
        {
            if(IsServerInitialized && ((m_ride.Value!=null&&!m_ride.Value.IsSpawned)||(m_push.Value!=null&&!m_push.Value.IsSpawned)||!IsHealthy||!FreeOfVehicles()))EndAttachments();
            if(!IsOwner || m_input==null)return;
            var push=PushingTrolley;var ride=RidingTrolley;
            if(push!=null && Time.unscaledTime>=m_nextInput)
            {
                m_nextInput=Time.unscaledTime+push.Settings.InputInterval;
                Vector2 move=m_input.CanDriveTrolley?m_input.VehicleMove:Vector2.zero;
                InputServerRpc(m_controller.TrolleyMovementIntent(move),move.y<0);
            }
            if(IsHealthy && Time.unscaledTime>=m_nextInteract && m_input.VehicleInteractPressedThisFrame && HasPriorityWorldInteraction() &&
                m_input.TryConsumeInteractPress(true))
            {
                var target=push!=null?push:m_nearby;m_nextInteract=Time.unscaledTime+target.Settings.InteractionCooldown;
                PushServerRpc(push!=null?null:target.NetworkObject);
            }
            if(push!=null)return;
            if(!IsHealthy || !FreeOfVehicles()){if(ride!=null&&!m_exitRequested){m_exitRequested=true;RideServerRpc(null,default,0);}return;}
            if(ride!=null)
            {
                if(!ride.ContainsFeet(Feet,true) && !m_exitRequested){m_exitRequested=true;RideServerRpc(null,default,0);}
                return;
            }
            if(!m_capsule.enabled || !m_capsule.isGrounded)return;
            foreach(var trolley in ShoppingTrolleyController.Active)
                if(trolley!=null&&trolley.IsSpawned&&trolley.ContainsFeet(Feet,false))
                {RideServerRpc(trolley.NetworkObject,trolley.transform.InverseTransformPoint(transform.position),
                    Mathf.DeltaAngle(trolley.transform.eulerAngles.y,transform.eulerAngles.y));break;}
        }
        [ServerRpc] void PushServerRpc(NetworkObject target)
        {
            if(Time.unscaledTime<m_lastServerInteract)return;
            if(target==null){if(PushingTrolley!=null){m_lastServerInteract=Time.unscaledTime+PushingTrolley.Settings.InteractionCooldown;PushingTrolley.ReleaseDriver();}return;}
            var cart=Resolve(target);
            if(cart==null || !cart.IsSpawned || cart.gameObject.scene!=gameObject.scene || !cart.TryGrab(this))return;
            m_lastServerInteract=Time.unscaledTime+cart.Settings.InteractionCooldown;m_push.Value=target;ApplyState();
        }
        [ServerRpc] void InputServerRpc(Vector3 input,bool reversing,Channel channel=Channel.Unreliable)
        {if(IsHealthy)PushingTrolley?.SetInput(NetworkObject,input,reversing);}
        [ServerRpc] void RideServerRpc(NetworkObject target,Vector3 local,float yaw)
        {
            if(target==null){m_ride.Value=null;ApplyState();return;}
            var cart=Resolve(target);
            if(cart==null||!cart.IsSpawned||cart.gameObject.scene!=gameObject.scene||!IsHealthy||!FreeOfVehicles()||IsPushing ||
                !ShoppingTrolleyController.Finite(local)||!float.IsFinite(yaw)||!cart.ContainsFeet(Feet,true) ||
                (cart.transform.TransformPoint(local)-transform.position).sqrMagnitude>cart.Settings.InteractionRange*cart.Settings.InteractionRange)return;
            m_localPosition.Value=local;m_localYaw.Value=yaw;m_ride.Value=target;m_lastRideUpdate=Time.unscaledTime;ApplyState();
        }
        [ServerRpc] void RiderPoseServerRpc(Vector3 local,float yaw,Channel channel=Channel.Unreliable)
        {
            var cart=RidingTrolley;if(cart==null||!IsHealthy)return;
            if(!ShoppingTrolleyController.Finite(local)||!float.IsFinite(yaw))return;
            float elapsed=Mathf.Clamp(Time.unscaledTime-m_lastRideUpdate,.02f,.5f);
            float limit=cart.Settings.MaximumRiderSpeed*elapsed+.15f;
            if((local-m_localPosition.Value).sqrMagnitude>limit*limit)return;
            Vector3 feet=cart.transform.TransformPoint(local)+Vector3.up*(m_capsule.center.y-m_capsule.height*.5f);
            if(!cart.ContainsFeet(feet,true)){m_ride.Value=null;ApplyState();return;}
            m_localPosition.Value=local;m_localYaw.Value=Mathf.DeltaAngle(0,yaw);m_lastRideUpdate=Time.unscaledTime;
        }
        internal bool TryGrabTrolleyForAiServer(ShoppingTrolleyController cart)
        {
            if (!IsServerInitialized || Owner.IsValid || cart == null || !cart.IsSpawned ||
                cart.gameObject.scene != gameObject.scene ||
                !TryGetComponent(out DebugCouchBotController bot) || !bot.IsAiTeammate ||
                bot.RoleSettings == null || (bot.RoleSettings.Role != AITeammateRole.Trolley && bot.RoleSettings.Role != AITeammateRole.HumanSupport) ||
                !cart.TryGrab(this)) return false;
            m_push.Value = cart.NetworkObject;
            ApplyState();
            return true;
        }
        internal bool TryRideForAiServer(ShoppingTrolleyController cart)
        {
            if (!IsServerInitialized || Owner.IsValid || !CanPush || cart.Driver == null ||
                Vector3.Distance(transform.position, cart.transform.position) > cart.Settings.InteractionRange) return false;
            Vector3 floor = cart.transform.TransformPoint(Vector3.up * cart.Settings.BasketFloor);
            m_localPosition.Value = cart.transform.InverseTransformPoint(floor - (Feet - transform.position));
            m_localYaw.Value = 0f;
            m_ride.Value = cart.NetworkObject;
            ApplyState();
            return true;
        }

        internal void ReleaseTrolleyForAiServer()
        {
            if (IsServerInitialized && !Owner.IsValid) EndAttachments();
        }
        internal void ClearPushServer(ShoppingTrolleyController cart)
        {if(PushingTrolley==cart){m_push.Value=null;ApplyState();}}
        void CapturePushPose(ShoppingTrolleyController cart)
        {
            // Each peer blends from its displayed pose to the same prefab anchor.
            m_grabPosition=cart.transform.InverseTransformPoint(transform.position);
            m_grabRotation=Quaternion.Inverse(cart.transform.rotation)*transform.rotation;
            m_grabElapsed=0f;
        }
        void ApplyPushPose(ShoppingTrolleyController cart,float dt)
        {
            var anchor=cart.PushPoint;
            m_grabElapsed+=dt;
            float duration=cart.Settings.AuraAttachTime;
            if(m_grabElapsed>=duration)
            {
                transform.SetPositionAndRotation(anchor.position,anchor.rotation);
                return;
            }
            float t=Mathf.SmoothStep(0f,1f,m_grabElapsed/duration);
            transform.SetPositionAndRotation(
                Vector3.Lerp(cart.transform.TransformPoint(m_grabPosition),anchor.position,t),
                Quaternion.Slerp(cart.transform.rotation*m_grabRotation,anchor.rotation,t));
        }
        void EndAttachments()
        {PushingTrolley?.ReleaseDriver();m_push.Value=null;m_ride.Value=null;ApplyState();}
        void OnAttachment(NetworkObject old,NetworkObject value,bool server)=>ApplyState();
        void ApplyState()
        {
            var push=PushingTrolley;var ride=RidingTrolley;
            if(m_appliedPush!=push && push!=null)CapturePushPose(push);
            if(m_appliedPush!=push){m_appliedPush?.IgnoreCharacter(m_capsule,false);push?.IgnoreCharacter(m_capsule,true);}
            if(m_appliedRide!=ride && ride!=null)
            {
                m_previousPlatform=ride.transform.localToWorldMatrix;m_previousRotation=ride.transform.rotation;
                m_smoothedLocal=m_localPosition.Value;m_smoothedYaw=m_localYaw.Value;m_exitRequested=false;
            }
            m_appliedPush=push;m_appliedRide=ride;m_applied=push!=null||ride!=null;
            if(m_hoverVFX!=null)m_hoverVFX.SetTrolleyVisualOffset(ride!=null?-Mathf.Min(ride.Settings.RiderHoverDrop,m_hoverVFX.DefaultVisualLift):0);
            m_controller.SetExternalControlPaused(push!=null);
            m_capsule.enabled=push==null;
            if(m_driverHitbox!=null)m_driverHitbox.enabled=push!=null;
            if(m_network!=null){m_network.SetSynchronizePosition(!m_applied);m_network.SetSynchronizeRotation(!m_applied);}
            if(TryGetComponent(out CouchGuyAnimationDriver animation))animation.SetTrolleyGrips(push?.LeftGrip,push?.RightGrip);
            if(!m_applied && (IsOwner||IsServerInitialized))m_network?.Teleport();
        }
        void Restore()
        {
            m_appliedPush?.IgnoreCharacter(m_capsule,false);m_appliedPush=null;m_appliedRide=null;m_applied=false;
            if(m_hoverVFX!=null)m_hoverVFX.SetTrolleyVisualOffset(0);
            if(m_controller!=null)m_controller.SetExternalControlPaused(false);
            if(m_capsule!=null)m_capsule.enabled=true;
            if(m_driverHitbox!=null)m_driverHitbox.enabled=false;
            if(m_network!=null){m_network.SetSynchronizePosition(true);m_network.SetSynchronizeRotation(true);}
            if(TryGetComponent(out CouchGuyAnimationDriver a))a.SetTrolleyGrips(null,null);
        }
        public Vector3 ConsumePlatformDisplacement()
        {
            var ride=RidingTrolley;
            if(!IsOwner||ride==null)return Vector3.zero;
            Matrix4x4 matrix=ride.transform.localToWorldMatrix;
            Vector3 moved=matrix.MultiplyPoint3x4(m_previousPlatform.inverse.MultiplyPoint3x4(transform.position));
            transform.rotation=ride.transform.rotation*Quaternion.Inverse(m_previousRotation)*transform.rotation;
            m_previousPlatform=matrix;m_previousRotation=ride.transform.rotation;
            return moved-transform.position;
        }
        void LateUpdate()
        {
            var push=PushingTrolley;var ride=RidingTrolley;
            if(push!=null)
            {
                ApplyPushPose(push,Time.deltaTime);
                return;
            }
            if(ride==null){if(m_applied)ApplyState();return;}
            if(IsOwner)
            {
                // Normal locomotion consumes the platform delta in its ONE controller Move,
                // preserving grounded/jump state. Disabled controllers are used only by external tools.
                if(!m_controller.isActiveAndEnabled)
                {
                    Vector3 delta=ConsumePlatformDisplacement();
                    if(m_capsule.enabled)m_capsule.Move(delta);else transform.position+=delta;
                }
                if(Time.unscaledTime>=m_nextInput)
                {
                    m_nextInput=Time.unscaledTime+ride.Settings.InputInterval;
                    RiderPoseServerRpc(ride.transform.InverseTransformPoint(transform.position),
                        Mathf.DeltaAngle(ride.transform.eulerAngles.y,transform.eulerAngles.y));
                }
            }
            else
            {
                float t=IsServerInitialized?1:1-Mathf.Exp(-ride.Settings.LocalPoseSmoothing*Time.deltaTime);
                m_smoothedLocal=Vector3.Lerp(m_smoothedLocal,m_localPosition.Value,t);
                m_smoothedYaw=Mathf.LerpAngle(m_smoothedYaw,m_localYaw.Value,t);
                transform.SetPositionAndRotation(ride.transform.TransformPoint(m_smoothedLocal),ride.transform.rotation*Quaternion.Euler(0,m_smoothedYaw,0));
            }
        }
    }
}
