using System.Collections.Generic;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>One server-owned timed lift per target. The saved balloon child follows locally on every peer.</summary>
    [DefaultExecutionOrder(150)]
    public sealed class BalloonLiftEffect : NetworkBehaviour
    {
        [SerializeField] private BalloonGunSettings m_settings;
        [Tooltip("Saved InflatedBalloon instance; its string endpoint is the attachment pivot.")]
        [SerializeField] private Transform m_balloon;
        private readonly SyncVar<NetworkObject> m_target = new();
        private readonly SyncVar<BalloonTargetKind> m_kind = new();
        private readonly SyncVar<float> m_startY = new();
        private static readonly Dictionary<NetworkObject, BalloonLiftEffect> Active = new();
        private NetworkObject m_registered;
        private Rigidbody[] m_bodies;
        private Renderer[] m_renderers;
        private Transform m_head;
        private Renderer m_headRenderer;
        private float m_endsAt;
        public NetworkObject Target => m_target.Value;
        public BalloonTargetKind Kind => m_kind.Value;
        public float RemainingSeconds => Mathf.Max(0f, m_endsAt - Time.time);

        public static bool IsLifted(Component component) => Find(component) != null;
        private static BalloonLiftEffect Find(Component component)
        {
            if (component == null) return null;
            var target = component is NetworkBehaviour behaviour ? behaviour.NetworkObject :
                component.GetComponentInParent<NetworkObject>();
            return target != null && Active.TryGetValue(target, out var effect) && effect != null &&
                effect.isActiveAndEnabled && effect.IsSpawned ? effect : null;
        }

        public static bool TryGetRiseSpeed(Component component, out float speed)
        {
            var effect = Find(component);
            speed = effect != null ? effect.DesiredSpeed(component.transform.position.y) : 0f;
            return effect != null;
        }

        private float DesiredSpeed(float height)
        {
            var tuning = m_settings.For(m_kind.Value);
            return Mathf.Clamp((m_startY.Value + tuning.Height - height) * 2f, -tuning.RiseSpeed, tuning.RiseSpeed);
        }

        // Loaded couches lift their supporting vehicle/cargo assembly instead of
        // corrupting the existing cargo slots by detaching only a child transform.
        internal static NetworkObject ResolveTarget(Collider hit)
        {
            var target = hit != null ? hit.GetComponentInParent<NetworkObject>() : null;
            if (target != null && target.TryGetComponent(out CouchCarryController couch))
            {
                if (couch.LoadedTruckObject != null) return couch.LoadedTruckObject;
                if (couch.MountedHoverboardObject != null) return couch.MountedHoverboardObject;
                if (couch.MountedSled != null) return couch.MountedSled.NetworkObject;
            }
            return target;
        }

        internal static bool TryClassify(NetworkObject target, out BalloonTargetKind kind)
        {
            kind = default;
            if (target == null || !target.IsSpawned || !target.gameObject.activeInHierarchy) return false;
            if (target.TryGetComponent(out PlayerHealth player)) { kind=BalloonTargetKind.Player; return player.IsAlive && !player.IsKnockedDown; }
            if (target.TryGetComponent(out ThiefHealth thief)) { kind=BalloonTargetKind.Thief; return thief.IsAlive; }
            if (target.TryGetComponent(out PedestrianController pedestrian)) { kind=BalloonTargetKind.Pedestrian; return pedestrian.CanBalloonLift; }
            if (target.TryGetComponent(out CouchCarryController couch)) {kind=couch.IsSled ? BalloonTargetKind.Sled : BalloonTargetKind.Couch; return couch.IsPickupAvailable && !couch.IsLoaded;}
            if (target.TryGetComponent(out MagneticHoverboardController board)) {kind=BalloonTargetKind.Hoverboard; return !board.IsDestroyed;}
            if (target.TryGetComponent(out GetawayTruckController _)) {kind=BalloonTargetKind.GetawayTruck; return !target.GetComponent<TruckController>().IsDestroyed;}
            if (target.TryGetComponent(out RogueCar _)) {kind=BalloonTargetKind.RogueCar; return !target.GetComponent<TrafficVehicleController>().IsDestroyed;}
            if (target.TryGetComponent(out TrafficVehicleController traffic)) {kind=BalloonTargetKind.TrafficCar; return !traffic.IsDestroyed;}
            if (target.TryGetComponent(out TruckController truck)) {kind=BalloonTargetKind.Truck; return !truck.IsDestroyed;}
            return false;
        }

        public static bool TryApplyServer(Collider hit, NetworkObject shooter, BalloonGunSettings settings)
        {
            if (!InstanceFinder.IsServerStarted || settings == null || settings.LiftPrefab == null) return false;
            var target = ResolveTarget(hit);
            if (target == shooter || !TryClassify(target, out var kind)) return false;
            if (Active.TryGetValue(target, out var existing) && existing != null && existing.IsSpawned)
            {
                existing.m_endsAt = Time.time + existing.m_settings.For(existing.m_kind.Value).Seconds;
                return true;
            }
            if (target.TryGetComponent(out PlayerHealth _))
            {
                target.GetComponent<PlayerCouchCarrier>()?.ReleaseForDamageServer();
                var truck = target.GetComponent<PlayerTruckInteractor>();
                if (truck != null && truck.CurrentTruck != null) truck.ForceExitServer(truck.CurrentTruck);
                target.GetComponent<PlayerHoverboardInteractor>()?.ReleaseServer(true);
            }
            if (target.TryGetComponent(out CouchCarryController couch)) couch.ReleaseAllOccupantsServer();
            if (target.TryGetComponent(out ThiefHealth thief)) thief.BeginBalloonLiftServer();
            if (target.TryGetComponent(out PedestrianController pedestrian)) pedestrian.BeginBalloonLiftServer();
            if (target.TryGetComponent(out TrafficVehicleController traffic)) traffic.BeginBalloonLiftServer();
            // A kinematic body is still owned by cargo, placement or another transition.
            var body = target.GetComponent<Rigidbody>();
            if (kind != BalloonTargetKind.Player && kind != BalloonTargetKind.Thief && kind != BalloonTargetKind.Pedestrian && (body == null || body.isKinematic)) return false;
            var effect = Instantiate(settings.LiftPrefab, target.transform.position, Quaternion.identity);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect.gameObject, target.gameObject.scene);
            effect.m_settings = settings;
            effect.m_target.Value = target; effect.m_kind.Value = kind;
            effect.m_startY.Value = target.transform.position.y;
            effect.m_endsAt = Time.time + settings.For(kind).Seconds;
            InstanceFinder.ServerManager.Spawn(effect.NetworkObject);
            return true;
        }

        public override void OnStartServer() { base.OnStartServer(); Register(); }
        public override void OnStartClient() { base.OnStartClient(); Register(); }
        private void Register()
        {
            if (m_registered == m_target.Value || m_target.Value == null) return;
            Unregister(); m_registered=m_target.Value; Active[m_registered]=this;
            m_renderers=m_registered.GetComponentsInChildren<Renderer>(true);
            m_bodies=m_registered.GetComponentsInChildren<Rigidbody>(true);
            m_head=null; m_headRenderer=null;
            if (Kind == BalloonTargetKind.Player || Kind == BalloonTargetKind.Thief || Kind == BalloonTargetKind.Pedestrian)
            {
                foreach (var renderer in m_renderers)
                    if (renderer.name.IndexOf("head",System.StringComparison.OrdinalIgnoreCase)>=0 && renderer is MeshRenderer)
                    { m_headRenderer=renderer; break; }
                foreach (var bone in m_registered.GetComponentsInChildren<Transform>(true))
                    if (bone.name.Equals("Head",System.StringComparison.OrdinalIgnoreCase) ||
                        bone.name.EndsWith(":Head",System.StringComparison.OrdinalIgnoreCase))
                    { m_head=bone; break; }
            }
        }
        private void Unregister()
        {
            if (!ReferenceEquals(m_registered,null) && Active.TryGetValue(m_registered,out var effect) && effect==this)
                Active.Remove(m_registered);
            m_registered=null;
        }
        public override void OnStopNetwork() {Unregister();base.OnStopNetwork();}
        private void OnDestroy() => Unregister();

        private void FixedUpdate()
        {
            if (!IsServerInitialized) return;
            Register();
            if (Time.time >= m_endsAt || !TryClassify(m_target.Value,out _) ||
                (Kind == BalloonTargetKind.Player && m_target.Value.GetComponent<ThirdPersonPlayerController>() == null))
            { Despawn(); return; }
            if (Kind == BalloonTargetKind.Player) return; // Existing owner-authoritative CharacterController.
            var tuning = m_settings.For(Kind);
            foreach (var body in m_bodies)
            {
                if (body == null || body.isKinematic || !body.gameObject.activeInHierarchy) continue;
                float speed = DesiredSpeed(m_target.Value.transform.position.y);
                float acceleration = Mathf.Clamp((speed-body.linearVelocity.y)/Time.fixedDeltaTime,-tuning.Acceleration,tuning.Acceleration);
                body.AddForce(Vector3.up*(acceleration-(body.useGravity ? Physics.gravity.y : 0f)),ForceMode.Acceleration);
            }
        }

        private void LateUpdate()
        {
            Register();
            if (m_target.Value == null || m_balloon == null || m_settings == null) return;
            bool found=false; var bounds=new Bounds(m_target.Value.transform.position,Vector3.zero);
            foreach (var renderer in m_renderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                if (!found) bounds=renderer.bounds; else bounds.Encapsulate(renderer.bounds);
                found=true;
            }
            Vector3 anchor=found ? new Vector3(bounds.center.x,bounds.max.y,bounds.center.z) : m_target.Value.transform.position+Vector3.up;
            if (m_headRenderer != null && m_headRenderer.enabled)
            {
                Bounds head=m_headRenderer.bounds;anchor=new Vector3(head.center.x,head.max.y,head.center.z);
            }
            else if (m_head != null) anchor=m_head.position+Vector3.up*m_settings.HeadAttachmentOffset;
            transform.SetPositionAndRotation(anchor+Vector3.up*m_settings.AnchorClearance,Quaternion.identity);
            m_balloon.localScale=Vector3.one*m_settings.For(Kind).BalloonScale;
        }
    }
}
