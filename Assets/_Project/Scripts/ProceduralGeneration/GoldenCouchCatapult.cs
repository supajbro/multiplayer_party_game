using System.Collections.Generic;
using CouchGuys.Player;
using CouchGuys.Gameplay.Couch;
using FishNet;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed partial class GoldenCouchCatapult : MonoBehaviour
    {
        [SerializeField] private GoldenCouchCatapultSettings m_settings;
        [Header("Spawn sections")]
        [Tooltip("Allow spawning in Easy delivery blocks. Disable every section to prevent spawning.")]
        [SerializeField] private bool m_spawnInEasy = true;
        [SerializeField] private bool m_spawnInMedium;
        [SerializeField] private bool m_spawnInHilly;
        [SerializeField] private bool m_spawnInOuter;
        [SerializeField] private GameObject m_model;
        [SerializeField] private Transform m_yaw;
        [SerializeField] private float m_headingOffset = 180f;
        [Header("Boarding position")]
        [Tooltip("Retracts the lifting assembly into the base housing while boarding.")]
        [SerializeField, Min(0f)] private float m_boardingLowering = 2.1f;
        [SerializeField] private Vector3 m_raisedYawLocalPosition = Vector3.zero;
        [SerializeField] private BoxCollider m_launchZone;
        [SerializeField] private Collider[] m_boardingColliders;
        [SerializeField] private AnimationClip m_angleClip;
        [SerializeField] private Renderer m_warningLight;
        [Header("Audio")]
        [Tooltip("Saved looping 3D source played during the warning phase and stopped at launch.")]
        [SerializeField] private AudioSource m_warningAudio;
        [Tooltip("Saved 3D source played once when the catapult launches.")]
        [SerializeField] private AudioSource m_launchAudio;
        private readonly Collider[] m_hits = new Collider[64];
        private readonly HashSet<ThirdPersonPlayerController> m_players = new();
        private readonly HashSet<CouchCarryController> m_couches = new();
        private MaterialPropertyBlock m_lightProperties;
        private uint m_seed, m_cycle;
        private uint m_lastFired = uint.MaxValue;
        private uint m_lastWarning = uint.MaxValue;
        private double m_cycleStart;
        private float m_heading;
        public GoldenCouchCatapultSettings Settings => m_settings;
        public bool HasEnabledSpawnSection => m_spawnInEasy || m_spawnInMedium || m_spawnInHilly || m_spawnInOuter;
        public bool CanSpawnInZone(SuburbZone zone) => zone switch
        {
            SuburbZone.Easy => m_spawnInEasy,
            SuburbZone.Medium => m_spawnInMedium,
            SuburbZone.Hilly => m_spawnInHilly,
            SuburbZone.Outer => m_spawnInOuter,
            _ => false
        };
        public BoxCollider LaunchZone => m_launchZone;
        public uint Cycle => m_cycle;
        public float Heading => m_heading;
        internal static double Clock
        {
            get
            {
                var tm=InstanceFinder.TimeManager;
                return tm!=null && (InstanceFinder.IsServerStarted || InstanceFinder.IsClientStarted)
                    ? tm.TicksToTime(tm.Tick) : Time.timeAsDouble;
            }
        }

        public void SetGenerationSeed(int seed)
        {
            m_seed=unchecked((uint)seed ^ 0x63B19F21u);
            m_cycle=0; m_cycleStart=0; m_lastFired=uint.MaxValue;
            m_lastWarning=uint.MaxValue;
            StopAudio();
            m_heading=0f;
        }
        private void Awake() { SetGenerationSeed(0); m_lightProperties=new MaterialPropertyBlock(); }
        private static float Noise(uint x)
        {
            unchecked { x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; x^=x>>16; }
            return (x & 0xffffff)/16777216f;
        }
        private float Idle(uint cycle) => Mathf.Lerp(m_settings.MinimumInterval,m_settings.MaximumInterval,Noise(m_seed+cycle*17u));
        private void Update()
        {
            if(m_settings==null || m_launchZone==null)return;
            double clock=Clock;
            if(clock<m_cycleStart){m_cycleStart=0;m_cycle=0;m_lastFired=uint.MaxValue;m_lastWarning=uint.MaxValue;StopAudio();}
            float idle=Idle(m_cycle), length=idle+m_settings.WarningSeconds+m_settings.LaunchSeconds+m_settings.ResetSeconds;
            while(clock-m_cycleStart>=length)
            {
                m_cycleStart+=length;m_cycle++;
                idle=Idle(m_cycle);length=idle+m_settings.WarningSeconds+m_settings.LaunchSeconds+m_settings.ResetSeconds;
            }
            float elapsed=(float)(clock-m_cycleStart), fire=idle+m_settings.WarningSeconds;
            if (ManualCycle(clock, elapsed, fire)) return;
            m_heading=Noise(m_seed+m_cycle*101u+31u)*360f;
            float angle=m_settings.Angle(Noise(m_seed+m_cycle*101u+41u));
            PresentCycle(elapsed,idle,angle,m_heading);
            PresentWarningAudio(elapsed,idle);
            if(elapsed>=fire && m_lastFired!=m_cycle)
            {
                m_lastFired=m_cycle;
                // Each peer presents audio on the same clock as the animation;
                // only the gameplay impulse below is server-authoritative.
                if(elapsed<fire+m_settings.LaunchSeconds && m_launchAudio!=null)
                    m_launchAudio.Play();
                if(elapsed<fire+m_settings.LaunchSeconds &&
                    (!Application.isPlaying || FishNet.Managing.NetworkManager.Instances.Count==0 || InstanceFinder.IsServerStarted))
                    LaunchPlayers(m_heading,angle,m_settings.Distance(Noise(m_seed+m_cycle*101u+53u)));
            }
        }
        private void PresentWarningAudio(float elapsed,float idle)
        {
            if(m_warningAudio==null)return;
            if(elapsed>=idle && elapsed<idle+m_settings.WarningSeconds)
            {
                if(m_lastWarning==m_cycle)return;
                m_lastWarning=m_cycle;
                m_warningAudio.Play();
            }
            else if(m_warningAudio.isPlaying)m_warningAudio.Stop();
        }
        private void StopAudio()
        {
            if(m_warningAudio!=null)m_warningAudio.Stop();
            if(m_launchAudio!=null)m_launchAudio.Stop();
        }
        internal void PresentCycle(float elapsed,float idle,float angle,float heading)
        {
            float fire=idle+m_settings.WarningSeconds;
            bool airborneVisual=elapsed>=fire && elapsed<fire+m_settings.LaunchSeconds+m_settings.ResetSeconds;
            // Boarding hulls stay still during warning. All moving collider hulls are disabled
            // once the single launch impulse is applied, so animation never shoves riders.
            if(m_boardingColliders!=null)foreach(var hull in m_boardingColliders)if(hull!=null)hull.enabled=!airborneVisual;
            float extension=0f;
            if(elapsed>=fire && elapsed<fire+m_settings.LaunchSeconds)
                extension=Mathf.SmoothStep(0,1,(elapsed-fire)/m_settings.LaunchSeconds);
            else if(airborneVisual)extension=1-Mathf.SmoothStep(0,1,(elapsed-fire-m_settings.LaunchSeconds)/m_settings.ResetSeconds);
            float elevation=angle*extension;
            if(m_angleClip!=null && m_model!=null)m_angleClip.SampleAnimation(m_model,m_angleClip.length*(elevation+15f)/75f);
            // Retain complete connected arm/piston transforms as the assembly stows in
            // its housing. Idle is the low boarding position; reset lowers it again.
            // Easing the shortest yaw arc in both directions avoids phase-boundary snaps.
            if(m_yaw!=null)
            {
                Vector3 lowering=transform.TransformVector(Vector3.up*(m_boardingLowering*(1-extension)));
                m_yaw.localPosition=m_raisedYawLocalPosition-m_yaw.parent.InverseTransformVector(lowering);
                float turn=Mathf.DeltaAngle(0,heading-transform.eulerAngles.y-m_headingOffset);
                Vector3 yawAxis=m_yaw.parent.InverseTransformDirection(transform.up).normalized;
                m_yaw.localRotation=Quaternion.AngleAxis(turn*extension,yawAxis);
            }
            if(m_warningLight!=null)
            {
                m_lightProperties??=new MaterialPropertyBlock();
                m_lightProperties.SetColor("_EmissionColor",elapsed>=idle && elapsed<fire
                    ? Color.Lerp(Color.cyan,Color.yellow,.5f+.5f*Mathf.Sin(elapsed*12))*3 : Color.cyan*2);
                m_warningLight.SetPropertyBlock(m_lightProperties);
            }
        }
        internal void LaunchPlayers(float heading,float angle,float distance)
        {
            m_players.Clear();m_couches.Clear();
            Vector3 centre=m_launchZone.transform.TransformPoint(m_launchZone.center);
            Vector3 half=Vector3.Scale(m_launchZone.size*.5f,m_launchZone.transform.lossyScale);
            int count=Physics.OverlapBoxNonAlloc(centre,half,m_hits,m_launchZone.transform.rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var player=m_hits[i].GetComponentInParent<ThirdPersonPlayerController>();
                // Remote replicas have their owner-only motor disabled on the server.
                // The server still detects them and dispatches takeoff to their owner.
                if(player==null || !player.gameObject.activeInHierarchy || player.gameObject.scene!=gameObject.scene || !m_players.Add(player))continue;
                float height=player.TryGetComponent(out CharacterController capsule)
                    ? Mathf.Max(0f,capsule.bounds.min.y-transform.position.y) : 0f;
                Vector3 velocity=GoldenCouchCatapultSettings.CalculateVelocity(distance,angle,heading,player.Gravity,height);
                float duration=2*velocity.y/Mathf.Max(.1f,-player.Gravity)+3f;
                var carrier=player.GetComponent<PlayerCouchCarrier>();var couch=carrier!=null?carrier.CarriedCouch:null;
                if(couch!=null && InstanceFinder.IsServerStarted)
                {
                    if(m_couches.Add(couch))couch.TryCatapultLaunchServer(velocity,player.Gravity,duration,m_settings.PlayerCooldown);
                }
                else if(player.TryGetComponent(out PlayerHealth health) && health.IsSpawned)
                    health.TryCatapultLaunchServer(velocity,duration,m_settings.PlayerCooldown);
                else player.TryLaunchFromCatapult(velocity,duration,m_settings.PlayerCooldown);
            }
        }
        private void OnDisable()
        {
            ResetControl();
            StopAudio();
            m_lastWarning=uint.MaxValue;
            if(m_boardingColliders!=null)foreach(var hull in m_boardingColliders)if(hull!=null)hull.enabled=true;
        }
    }
}
