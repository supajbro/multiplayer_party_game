using CouchGuys.ProceduralGeneration;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Connection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using CouchGuys.Networking;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Pedestrians
{
    [RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed partial class PedestrianController : NetworkBehaviour
    {
        public enum MovementState : byte { Idle, Walking, Frightened, Returning, Dead }
        private readonly SyncVar<MovementState> m_state = new SyncVar<MovementState>();
        private readonly SyncVar<bool> m_deliveryCompleted = new();
        private DeliveryManager m_deliveryManager;
        private bool m_celebrating;
        private readonly HashSet<NetworkConnection> m_viewers = new();
        private readonly HashSet<NetworkConnection> m_pendingViewers = new();
        private int m_viewQuery;
        private bool m_anyViewer;
        private float m_nextViewQuery;
        public bool IsAlive => m_state.Value != MovementState.Dead;
        private readonly List<Vector3> m_escapeTrail = new List<Vector3>(256);
        private readonly List<int> m_returnCandidates = new List<int>();
        private readonly List<Vector3> m_returnPath = new List<Vector3>();
        private readonly RaycastHit[] m_hits = new RaycastHit[12];
        private NavMeshPath m_navPath;
        [SerializeField] private Animator m_animator;
        [SerializeField] private PedestrianRagdoll m_ragdoll;
        private PedestrianManager m_manager;
        private SidewalkGraph m_graph;
        private PedestrianSettings m_settings;
        private Rigidbody m_body;
        private CapsuleCollider m_collider;
        private int m_previous, m_target, m_returnNode, m_returnIndex, m_trailHomeNode = -1;
        private int m_returnCandidateIndex;
        private float m_calmAt, m_despawnAt, m_nextThink;
        private Vector3 m_fleeDirection, m_fleeTarget;
        private Vector3 m_lastVisualPosition;
        private float m_lastMotionTime;
        private float m_health;
        internal float CurrentHealth => m_health;
        private float m_nextVehicleImpactTime;
        private bool m_initialised;
        private bool m_findingReturn;
        private Vector3 m_returnFrom;
        private NavMeshHit m_returnStart;
        private bool m_returnOnMesh;
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int DanceHash = Animator.StringToHash("Base Layer.Dance");

        private readonly SyncVar<Vector3> m_batImpulse = new();
        private readonly SyncVar<Vector3> m_batRecoveryPosition = new();
        private readonly SyncVar<bool> m_batAirborne = new();
        private float m_batRecoverAfter, m_batGroundedSince;
        private float m_batLastGroundContact;
        private Vector3 m_batGroundPoint;
        private bool m_grappleHeld;
        private Vector3 m_punchKnockbackVelocity;
        private float m_punchResumeAt;
        private readonly SyncVar<Vector3> m_punchSpin = new();
        private readonly SyncVar<bool> m_punchKnockdown = new();

        [Server]
        public void ApplyPunchImpactServer(float damage, Vector3 direction, float force, bool cross, float lift, Component offender = null)
        {
            if (!m_initialised || !IsAlive || (!cross && damage <= 0f)) return;
            Vector3 impulse = NpcImpactPhysics.Impulse(direction, force, cross ? lift : 0f);
            bool wasFallen = m_batAirborne.Value;
            // Set the death impulse before health callbacks enter the permanent ragdoll.
            if (damage >= m_health)
            {
                m_punchDeathImpulse.Value = impulse * (cross ? 1f : NpcImpactPhysics.DamageRagdollImpulseScale);
                m_punchSpin.Value = impulse.y > .5f || wasFallen
                    ? NpcImpactPhysics.CreateAirborneSpin(impulse, transform.forward, NpcImpactPhysics.AirborneFlipSpeed)
                    : Vector3.zero;
                m_punchDeath.Value = true;
                m_batAirborne.Value = true;
            }
            ApplyBulletDamageServer(damage, offender);
            if (!IsAlive) return;
            if (!cross && !wasFallen)
            {
                m_punchKnockbackVelocity += impulse;
                m_punchResumeAt = Time.time + NpcImpactPhysics.KnockbackDuration;
                FrightenServer(transform.position - impulse);
                return;
            }
            if (!cross)
            {
                PunchLaunchObserversRpc(impulse * NpcImpactPhysics.DamageRagdollImpulseScale, Vector3.zero);
                return;
            }
            m_grappleHeld = false;
            m_punchKnockdown.Value = true;
            m_punchSpin.Value = wasFallen ? Vector3.zero :
                NpcImpactPhysics.CreateAirborneSpin(impulse, transform.forward, NpcImpactPhysics.AirborneFlipSpeed);
            m_punchKnockbackVelocity = Vector3.zero;
            m_batImpulse.Value = impulse;
            // Thieves wait .2s for a new airborne transition, 1s for a hit while fallen.
            m_batRecoverAfter = Time.time + (wasFallen ? 1f : .2f);
            m_batGroundedSince = 0f;
            m_batLastGroundContact = float.NegativeInfinity;
            m_batAirborne.Value = true;
            PunchLaunchObserversRpc(m_batImpulse.Value, m_punchSpin.Value);
        }

        private readonly SyncVar<bool> m_punchDeath = new();
        private readonly SyncVar<Vector3> m_punchDeathImpulse = new();
        private bool m_deathReactionApplied, m_deathSpinApplied;
        private Vector3 m_appliedDeathImpulse;

        private void PunchDeathChanged(bool previous, bool next, bool asServer) => ApplyState();
        private void PunchDeathImpulseChanged(Vector3 previous, Vector3 next, bool asServer) => ApplyState();

        [ObserversRpc(RunLocally = true)]
        private void PunchLaunchObserversRpc(Vector3 impulse, Vector3 spin)
        {
            ApplyRagdollLaunch(impulse);
            m_ragdoll?.AddTumble(spin);
        }

        [Server]
        internal void SetGrappledServer(bool held)
        {
            if (held && !m_batAirborne.Value) ApplyBatImpactServer(0f, Vector3.zero);
            m_grappleHeld = held;
            m_batGroundedSince = 0f;
            m_batRecoverAfter = Time.time + .6f;
        }

        [Server]
        internal void ApplyGrapplePullServer(Vector3 direction, float acceleration, float speed, float deltaTime)
        {
            if (IsAlive && m_grappleHeld && m_ragdoll != null && m_ragdoll.IsFallen)
                m_ragdoll.Pull(direction, acceleration, speed, deltaTime);
        }

        [Server]
        internal void ApplyGrappleThrowServer(Vector3 impulse, float maximumSpeed)
        {
            if (!IsAlive || m_ragdoll == null || !m_ragdoll.IsFallen) return;
            m_ragdoll.AddImpulse(Vector3.ClampMagnitude(m_ragdoll.Body.linearVelocity + impulse, maximumSpeed) - m_ragdoll.Body.linearVelocity);
            m_batRecoverAfter = Time.time + .6f;
        }

        [Server]
        public void ApplyBatImpactServer(float damage, Vector3 impulse, Component offender = null)
        {
            if (!m_initialised || !IsAlive) return;
            m_punchKnockdown.Value = false;
            m_punchKnockbackVelocity = Vector3.zero;
            ApplyBulletDamageServer(damage, offender);
            m_batImpulse.Value = impulse;
            m_batRecoverAfter = Time.time + .6f;
            m_batGroundedSince = 0f;
            m_batLastGroundContact = float.NegativeInfinity;
            m_batAirborne.Value = true;
            BatLaunchObserversRpc(impulse);
        }

        [ObserversRpc(RunLocally = true)]
        private void BatLaunchObserversRpc(Vector3 impulse) => ApplyRagdollLaunch(impulse);

        private void ApplyRagdollLaunch(Vector3 impulse)
        {
            if (m_ragdoll == null) return;
            m_collider.enabled = false;
            if (!IsAlive && m_ragdoll.IsFallen) m_ragdoll.AddImpulse(impulse);
            else m_ragdoll.Fall(impulse, !IsAlive);
        }

        private void BatAirborneChanged(bool previous, bool next, bool asServer)
        {
            if (next || m_ragdoll == null || !IsAlive) return;
            m_ragdoll.RepositionRoot(transform, m_batRecoveryPosition.Value);
            m_ragdoll.Recover();
            m_collider.enabled = IsServerInitialized;
        }

        internal bool CanBalloonLift => m_initialised && IsAlive && m_ragdoll != null;

        [Server]
        internal void BeginBalloonLiftServer()
        {
            if (!CanBalloonLift) return;
            // Use the existing replicated living ragdoll without applying damage.
            if (!m_batAirborne.Value) ApplyBatImpactServer(0f, Vector3.zero);
            m_batGroundedSince = 0f;
        }

        private bool UpdateBatFlight()
        {
            if (!m_batAirborne.Value || m_ragdoll == null) return false;
            m_ragdoll.FollowRoot(transform, IsServerInitialized);
            if (IsServerInitialized && IsAlive && !m_grappleHeld &&
                !CouchGuys.Gameplay.Weapons.BalloonLiftEffect.IsLifted(this) && Time.time >= m_batRecoverAfter)
            {
                if (m_ragdoll.TryGround(out Vector3 ground))
                {
                    m_batLastGroundContact = Time.time;
                    m_batGroundPoint = ground;
                    if (m_batGroundedSince == 0f) m_batGroundedSince = Time.time;
                }
                else
                {
                    if (Time.time > m_batLastGroundContact + (m_punchKnockdown.Value ? .25f : .2f)) m_batGroundedSince = 0f;
                    if (m_punchKnockdown.Value) return IsAlive;
                }
                float recoveryDuration = m_punchKnockdown.Value ? NpcImpactPhysics.GroundedRecoveryDuration : .4f;
                if (m_batGroundedSince > 0f && Time.time >= m_batGroundedSince + recoveryDuration)
                {
                    Vector3 position = new Vector3(m_ragdoll.Body.position.x, m_batGroundPoint.y, m_ragdoll.Body.position.z);
                    if (NavMesh.SamplePosition(position, out NavMeshHit nav, 2f, NavMesh.AllAreas))
                        position = nav.position;
                    if (m_punchKnockdown.Value)
                    {
                        if (!TryPunchRecoveryPosition(position, out position)) return true;
                        m_punchResumeAt = Time.time + .4f;
                    }
                    m_batRecoveryPosition.Value = position;
                    m_batAirborne.Value = false;
                    if (m_deliveryManager == null) FrightenServer(position - m_batImpulse.Value);
                }
            }
            return m_batAirborne.Value && IsAlive;
        }

        private bool TryPunchRecoveryPosition(Vector3 candidate, out Vector3 position)
        {
            if (NpcImpactPhysics.TryStandingPosition(transform, m_collider, candidate, out position) ||
                NpcImpactPhysics.TryStandingPosition(transform, m_collider, m_batGroundPoint, out position)) return true;
            for (int ring = 1; ring <= 3; ring++)
            for (int step = 0; step < 8; step++)
            {
                float angle = step * Mathf.PI / 4f;
                Vector3 point = m_batGroundPoint + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (4f * ring / 3f);
                if (NpcImpactPhysics.TryStandingPosition(transform, m_collider, point, out position)) return true;
            }
            return false;
        }

        // Zero is a street pedestrian or recipient. The other values encode model and prop
        // for observers, including clients joining while a gathering is already running.
        private readonly SyncVar<byte> m_yardActivity = new();
        internal bool IsYardResident => m_yardActivity.Value != 0;
        private YardBreak.Resident m_yardPose;
        private readonly SyncVar<int> m_yardPartner = new(-1);
        private YardPresentation.Conversation m_conversation;
        private YardPresentation m_yardSettings;

        internal void PairWith(PedestrianController other)
        {
            m_yardPartner.Value = other.ObjectId;
            other.m_yardPartner.Value = ObjectId;
        }

        internal void InitialiseYardServer(PedestrianManager manager, SidewalkGraph graph,
            PedestrianSettings settings, int model, bool smoke)
        {
            m_manager = manager;
            m_graph = graph;
            m_settings = settings;
            m_health = Mathf.Max(1f, settings.MaximumHealth);
            m_initialised = true;
            m_state.Value = MovementState.Idle;
            m_yardActivity.Value = (byte)(1 + model * 2 + (smoke ? 1 : 0));
        }

        private void StopYardPose()
        {
            StopConversation();
            m_yardPose?.Remove();
            m_yardPose = null;
        }

        private void StopConversation()
        {
            m_conversation?.Remove();
            m_conversation = null;
        }

        private void LateUpdate()
        {
            UpdateStreetReaction();
            if (!IsYardResident || !IsClientInitialized || m_state.Value != MovementState.Idle ||
                m_batAirborne.Value || !m_animator || !m_animator.enabled)
            {
                if (m_yardPose != null) StopYardPose();
                return;
            }
            if (m_yardPose == null)
            {
                int code = m_yardActivity.Value - 1;
                bool smoke = (code & 1) != 0;
                m_yardSettings = Resources.Load<YardPresentation>("YardBreak/Presentation");
                Transform item = Instantiate(smoke ? m_yardSettings.cigarette : m_yardSettings.lager, transform, false);
                m_yardPose = new YardBreak.Resident(transform, item, smoke, code / 2, (ObjectId % 37) * .21f, m_yardSettings.puffSize);
            }
            m_yardPose.Pose((float)TimeManager.TicksToTime(TimeManager.Tick));

            // The lower network ID drives both lines. Never borrow a nearby unrelated pedestrian.
            Transform listener = null;
            int partner = m_yardPartner.Value;
            if (partner >= 0)
            {
                if (partner < ObjectId || !ClientManager.Objects.Spawned.TryGetValue(partner, out var obj) ||
                    !obj.TryGetComponent(out PedestrianController other) || other.m_yardPartner.Value != ObjectId ||
                    other.m_yardPose == null || !other.isActiveAndEnabled)
                {
                    StopConversation();
                    return;
                }
                listener = other.m_yardPose.Head;
            }
            m_conversation ??= new YardPresentation.Conversation(m_yardSettings, ObjectId);
            m_conversation.Tick(m_yardPose.Head, listener, Time.time);
        }

        private void Awake()
        {
            m_batAirborne.OnChange += BatAirborneChanged;
            m_punchDeath.OnChange += PunchDeathChanged;
            m_punchDeathImpulse.OnChange += PunchDeathImpulseChanged;
            m_punchSpin.OnChange += PunchDeathImpulseChanged;
            m_body = GetComponent<Rigidbody>();
            m_collider = GetComponent<CapsuleCollider>();
            // Navigation owns this kinematic root. A solid collider would give it
            // infinite effective mass and let one pedestrian stop a moving truck.
            m_collider.isTrigger = true;
            m_lastVisualPosition = transform.position;
            m_lastMotionTime = Time.time;
            m_state.OnChange += StateChanged;
            m_deliveryCompleted.OnChange += DeliveryCompletedChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            s_localPedestrians.Add(this);
            if (!IsServerInitialized) m_collider.enabled = false;
            ApplyState();
            if (m_batAirborne.Value && m_ragdoll != null)
            {
                m_collider.enabled = false;
                if (IsAlive)
                {
                    m_ragdoll.Fall(m_batImpulse.Value, false);
                    if (m_punchKnockdown.Value) m_ragdoll.AddTumble(m_punchSpin.Value);
                }
            }
            ApplyCelebration();
        }

        public override void OnStopClient()
        {
            s_localPedestrians.Remove(this);
            ClearStreetReaction();
            base.OnStopClient();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            m_collider.enabled = true;
        }

        public override void OnStopNetwork()
        {
            m_grappleHeld = false;
            m_initialised = false;
            m_blocked = m_touching = false;
            m_nextGreeting = m_nextBump = 0f;
            StopYardPose();
            base.OnStopNetwork();
        }

        internal void InitialiseServer(PedestrianManager manager, SidewalkGraph graph,
            PedestrianSettings settings, int previous, int target)
        {
            m_manager = manager;
            m_graph = graph;
            m_settings = settings;
            m_health = Mathf.Max(1f, settings.MaximumHealth);
            m_previous = previous;
            m_target = target;
            m_initialised = true;
            m_nextThink = Time.time + Random.value * Mathf.Max(0.05f, settings.ThinkInterval);
            m_state.Value = MovementState.Walking;
        }

        internal void InitialiseRecipientServer(DeliveryManager manager, PedestrianSettings settings)
        {
            m_deliveryManager = manager;
            m_settings = settings;
            m_health = Mathf.Max(1f, settings.MaximumHealth);
            m_initialised = true;
            m_state.Value = MovementState.Idle;
        }

        internal void CompleteDeliveryServer()
        {
            if (!IsServerInitialized || !IsAlive) return;
            m_deliveryCompleted.Value = true;
            m_nextViewQuery = Time.time + 0.5f;
        }

        private void DeliveryCompletedChanged(bool previous, bool next, bool asServer) => ApplyCelebration();

        private void ApplyCelebration()
        {
            if (!m_deliveryCompleted.Value || !IsAlive || m_animator == null ||
                m_animator.runtimeAnimatorController == null || m_celebrating ||
                !m_animator.HasState(0, DanceHash)) return;
            m_celebrating = true;
            m_animator.CrossFadeInFixedTime(DanceHash, 0.2f, 0);
        }

        private void OnDestroy()
        {
            m_batAirborne.OnChange -= BatAirborneChanged;
            m_punchDeath.OnChange -= PunchDeathChanged;
            m_punchDeathImpulse.OnChange -= PunchDeathImpulseChanged;
            m_punchSpin.OnChange -= PunchDeathImpulseChanged;
            m_state.OnChange -= StateChanged;
            m_deliveryCompleted.OnChange -= DeliveryCompletedChanged;
        }

        public void FrightenServer(Vector3 origin)
        {
            if (!IsServerInitialized || !m_initialised || m_deliveryManager != null || m_state.Value == MovementState.Dead) return;
            bool entering = m_state.Value != MovementState.Frightened;
            if (m_state.Value == MovementState.Walking || m_state.Value == MovementState.Idle)
            {
                m_escapeTrail.Clear();
                m_escapeTrail.Add(transform.position);
                m_trailHomeNode = -1;
            }
            else if (m_state.Value == MovementState.Returning && !m_findingReturn)
            {
                // Preserve the remaining safe route if shooting interrupts recovery.
                m_escapeTrail.Clear();
                for (int i = m_returnPath.Count - 1; i >= m_returnIndex; i--)
                    m_escapeTrail.Add(m_returnPath[i]);
                m_escapeTrail.Add(transform.position);
                m_trailHomeNode = m_returnNode;
            }
            m_findingReturn = false;
            // Refresh the timer for every nearby shot; change direction at the AI rate.
            m_calmAt = Time.time + Mathf.Max(0.1f, m_settings.FrightenedDuration);
            if (entering || Time.time >= m_nextThink)
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - origin, Vector3.up);
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                m_fleeDirection = Quaternion.Euler(0f, Random.Range(-55f, 55f), 0f) * away.normalized;
                m_fleeTarget = transform.position;
                m_nextThink = Time.time + Random.value * Mathf.Max(0.05f, m_settings.ThinkInterval);
            }
            m_state.Value = MovementState.Frightened;
            if (entering && m_settings.ScreamClips != null && m_settings.ScreamClips.Length > 0)
                PlayScreamObserversRpc(Random.Range(0, m_settings.ScreamClips.Length));
        }

        // Unbuffered: observers hear each new fright once, without replaying it on late join.
        [ObserversRpc]
        private void PlayScreamObserversRpc(int clipIndex)
        {
            var settings = m_settings != null ? m_settings :
                Resources.Load<PedestrianSettings>("Pedestrians/PedestrianSettings");
            if (settings == null || settings.ScreamVoicePrefab == null || settings.ScreamClips == null ||
                clipIndex < 0 || clipIndex >= settings.ScreamClips.Length) return;
            AudioClip clip = settings.ScreamClips[clipIndex];
            if (clip == null) return;
            Transform model = m_animator != null ? m_animator.transform : transform;
            AudioSource voice = Instantiate(settings.ScreamVoicePrefab, model, false);
            voice.PlayOneShot(clip);
            Destroy(voice.gameObject, clip.length / Mathf.Max(0.01f, Mathf.Abs(voice.pitch)) + 0.1f);
        }

        public bool ApplyVehicleImpactServer(float speed, Vector3? impactPosition = null, Vector3? direction = null,
            float? minimumSpeed = null, Component offender = null)
        {
            if (!IsServerInitialized || !m_initialised || m_state.Value == MovementState.Dead ||
                speed < Mathf.Max(0.01f, minimumSpeed ?? Mathf.Max(0.1f, m_settings.LethalVehicleSpeed))) return false;
            PlayBloodObserversRpc(impactPosition ?? transform.position + Vector3.up * 0.7f,
                Vector3.up + (direction ?? Vector3.zero) * 0.35f, true);
            DieServer(offender);
            return true;
        }

        public void ApplyBulletDamageServer(float damage, Component offender = null)
        {
            if (!IsServerInitialized || !m_initialised || m_state.Value == MovementState.Dead || damage <= 0f) return;
            m_health = Mathf.Max(0f, m_health - damage);
            if (m_health <= 0f) DieServer(offender);
            else
            {
                FrightenServer(transform.position - transform.forward);
                PedestrianManager.ReportInjuryServer(transform.position, this);
            }
        }

        public void ApplyBulletDamageServer(float damage, Vector3 position, Vector3 direction, Component offender = null)
        {
            if (!IsServerInitialized || !m_initialised || !IsAlive || damage <= 0f) return;
            PlayBloodObserversRpc(position, direction, false);
            ApplyBulletDamageServer(damage, offender);
        }

        [ObserversRpc]
        private void PlayBloodObserversRpc(Vector3 position, Vector3 direction, bool vehicle) =>
            CouchGuys.Gameplay.Weapons.BloodBurst.Play(position, direction, vehicle);

        private void DieServer(Component offender)
        {
            m_state.Value = MovementState.Dead;
            Delivery.DeliveryManager.DropCashServer(this, Delivery.CashTier.Civilian);
            Traffic.TrafficManager.ReportCasualty(offender, false, transform.position);
            PedestrianManager.ReportInjuryServer(transform.position, this);
            PlayDeathAudioObserversRpc(transform.position);
            m_despawnAt = Time.time + Mathf.Max(0.1f, m_settings.CorpseDuration);
            m_deliveryManager?.RecipientDiedServer(this);
        }

        [ObserversRpc]
        private void PlayDeathAudioObserversRpc(Vector3 position) => NpcDeathAudioSettings.Play(position);

        private void OnTriggerEnter(Collider other) => TryVehicleImpact(other);

        private void OnTriggerStay(Collider other) => TryVehicleImpact(other);

        private void TryVehicleImpact(Collider other)
        {
            if (!IsServerInitialized || !m_initialised || m_state.Value == MovementState.Dead ||
                Time.time < m_nextVehicleImpactTime || other.isTrigger) return;
            Rigidbody vehicleBody = other.attachedRigidbody;
            if (vehicleBody == null || vehicleBody.isKinematic) return;
            var truck = other.GetComponentInParent<CouchGuys.Gameplay.Vehicles.TruckController>();
            var car = other.GetComponentInParent<CouchGuys.Gameplay.Traffic.TrafficVehicleController>();
            var board = other.GetComponentInParent<CouchGuys.Gameplay.Vehicles.MagneticHoverboardController>();
            if ((truck == null || truck.IsDestroyed) && (car == null || car.IsDestroyed) &&
                (board == null || board.IsDestroyed)) return;
            Vector3 velocity = Vector3.ProjectOnPlane(vehicleBody.linearVelocity, Vector3.up);
            float speed = velocity.magnitude;
            if (speed < 0.1f) return;
            m_nextVehicleImpactTime = Time.time + 0.5f;
            if (truck != null || board != null)
            {
                // A human-sized impulse gives the truck a bump, capped at 8% speed loss.
                float impactMass = Mathf.Min(75f, vehicleBody.mass * 0.08f);
                vehicleBody.AddForceAtPosition(-velocity * impactMass,
                    transform.position + Vector3.up * 0.7f, ForceMode.Impulse);
            }
            Vector3 position = other.ClosestPoint(transform.position + Vector3.up * 0.7f);
            if (ApplyVehicleImpactServer(speed, position, velocity.normalized, offender: truck != null ? truck.TrafficOffender : board != null ? board.Driver : null))
            {
                if (truck != null) truck.PlaySplatServer(position);
                else if (car != null) car.PlaySplatServer(position);
            }
        }

        public static bool IsBulletHit(Collider collider)
        {
            if (collider == null) return false;
            if (!collider.isTrigger) return true;
            var pedestrian = collider.GetComponentInParent<PedestrianController>();
            return pedestrian != null && pedestrian.m_state.Value != MovementState.Dead;
        }

        private void FixedUpdate()
        {
            if (UpdateBatFlight()) return;
            if (!IsServerInitialized || !m_initialised) return;
            if (m_deliveryCompleted.Value)
            {
                UpdateRecipientVisibilityServer();
                return;
            }
            if (m_state.Value == MovementState.Dead)
            {
                if (Time.time >= m_despawnAt)
                {
                    if (m_manager != null) m_manager.Despawn(this);
                    else Despawn(NetworkObject);
                }
                return;
            }
            if (Time.time < m_punchResumeAt) return;
            if (m_state.Value == MovementState.Frightened && Time.time >= m_calmAt && Time.time >= m_nextThink)
                BeginReturn();
            if (m_state.Value == MovementState.Walking)
            {
                if (!YieldToPlayers()) Walk(Time.fixedDeltaTime);
            }
            else if (m_state.Value == MovementState.Frightened)
            {
                if (Time.time >= m_nextThink)
                {
                    m_nextThink = Time.time + Mathf.Max(0.05f, m_settings.ThinkInterval);
                    ChooseFleeStep();
                }
                Move(m_fleeTarget, Mathf.Max(0.1f, m_settings.RunningSpeed) * Time.fixedDeltaTime);
            }
            else if (m_state.Value == MovementState.Returning) Return(Time.fixedDeltaTime);
        }

        private void UpdateRecipientVisibilityServer()
        {
            if (Time.time < m_nextViewQuery) return;
            m_pendingViewers.RemoveWhere(connection => !connection.IsActive);
            if (m_viewQuery > 0)
            {
                bool allReported = m_pendingViewers.Count == 0;
                foreach (var player in PlayerHealth.Instances)
                    if (IsActiveViewer(player) && !m_viewers.Contains(player.Owner)) allReported = false;
                if (allReported && !m_anyViewer)
                {
                    Despawn(NetworkObject);
                    return;
                }
                // Missing replies keep the recipient alive; retry stalled rounds.
                if (m_pendingViewers.Count > 0 && Time.time < m_nextViewQuery + 2.5f) return;
            }
            m_viewQuery++;
            m_anyViewer = false;
            m_viewers.Clear();
            m_pendingViewers.Clear();
            foreach (var player in PlayerHealth.Instances)
                if (IsActiveViewer(player)) m_viewers.Add(player.Owner);
            foreach (var connection in m_viewers) m_pendingViewers.Add(connection);
            m_nextViewQuery = Time.time + 0.5f;
            foreach (var connection in m_viewers) QueryVisibilityTargetRpc(connection, m_viewQuery);
        }

        private static bool IsActiveViewer(PlayerHealth player) => player != null &&
            player.IsSpawned && player.IsAlive && !player.IsAiTeammate && player.Owner.IsActive;

        [TargetRpc]
        private void QueryVisibilityTargetRpc(NetworkConnection connection, int query)
        {
            bool visible = false;
            bool foundCamera = false;
            Bounds bounds = new Bounds(transform.position + Vector3.up * 0.9f, new Vector3(1.2f, 2f, 1.2f));
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
            foreach (var player in PlayerHealth.Instances)
            {
                if (!player.IsOwner || !player.IsAlive || player.IsAiTeammate) continue;
                var ownership = player.GetComponent<NetworkPlayerOwnership>();
                Camera camera = ownership != null ? ownership.PlayerCamera : null;
                if (camera == null || !camera.isActiveAndEnabled) continue;
                foundCamera = true;
                if (GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), bounds))
                    visible = true;
            }
            ReportVisibilityServerRpc(query, visible || !foundCamera);
        }

        [ServerRpc(RequireOwnership = false)]
        private void ReportVisibilityServerRpc(int query, bool visible, NetworkConnection sender = null)
        {
            if (!m_deliveryCompleted.Value || query != m_viewQuery || sender == null ||
                !m_pendingViewers.Remove(sender)) return;
            m_anyViewer |= visible;
        }

        private void Walk(float dt)
        {
            float budget = Mathf.Max(0.1f, m_settings.WalkingSpeed) * dt;
            for (int step = 0; step < 16 && budget > 0f; step++)
            {
                Vector3 target = m_graph.Nodes[m_target].Position;
                float distance = Vector3.Distance(transform.position, target);
                Move(target, budget);
                budget -= distance;
                if (budget < 0f) break;
                int next = m_graph.ChooseNext(m_target, m_previous);
                if (next < 0) { m_state.Value = MovementState.Idle; return; }
                m_previous = m_target;
                m_target = next;
            }
        }

        private void Move(Vector3 target, float distance)
        {
            Vector3 position = Vector3.MoveTowards(transform.position, target, distance);
            Vector3 direction = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
            // Position follows the exact polyline. Rotation alone is smoothed so bends
            // cannot steer a pedestrian off the sidewalk or cut a building corner.
            if (direction.sqrMagnitude > 0.000001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 540f * Time.fixedDeltaTime);
            transform.position = position;
        }

        private void ChooseFleeStep()
        {
            m_fleeTarget = transform.position;
            if (m_escapeTrail.Count >= 255) return; // Retain a bounded, traversable fallback home.
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Vector3 direction = Quaternion.Euler(0f, attempt == 0 ? 0f : Random.Range(-30f, 30f), 0f)
                    * m_fleeDirection;
                float stride = Mathf.Max(0.1f, m_settings.RunningSpeed) * Mathf.Max(0.05f, m_settings.ThinkInterval);
                Vector3 candidate = transform.position + direction * stride;
                if (!TryGround(candidate, out candidate) ||
                    Mathf.Abs(candidate.y - transform.position.y) > 0.8f || !ClearSegment(transform.position, candidate)) continue;
                if ((transform.position - m_escapeTrail[m_escapeTrail.Count - 1]).sqrMagnitude > 0.1f)
                    m_escapeTrail.Add(transform.position);
                m_fleeTarget = candidate;
                break;
            }
        }

        private bool TryGround(Vector3 position, out Vector3 grounded)
        {
            grounded = position;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 1.5f, Vector3.down,
                m_hits, 3f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_hits[i];
                if (hit.collider.attachedRigidbody != null || hit.normal.y < 0.65f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                grounded = hit.point + Vector3.up * 0.06f;
            }
            return nearest < float.PositiveInfinity;
        }

        private bool ClearSegment(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            if (offset.sqrMagnitude < 0.0001f) return true;
            int count = Physics.CapsuleCastNonAlloc(from + Vector3.up * 0.4f,
                from + Vector3.up * 1.35f, 0.25f, offset.normalized, m_hits,
                offset.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (m_hits[i].collider.attachedRigidbody != m_body &&
                    !m_hits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        private void BeginReturn()
        {
            m_navPath ??= new NavMeshPath();
            m_returnPath.Clear();
            m_returnCandidates.Clear();
            // Yard residents start off the sidewalk graph. Retrace their escape route
            // back into the garden rather than walking toward an unassigned street node.
            if (!IsYardResident) m_returnCandidates.AddRange(m_graph.SpawnNodes);
            Vector3 from = transform.position;
            m_returnCandidates.Sort((a, b) => (m_graph.Nodes[a].Position - from).sqrMagnitude
                .CompareTo((m_graph.Nodes[b].Position - from).sqrMagnitude));
            m_returnFrom = from;
            m_returnCandidateIndex = 0;
            // Reuse the region's existing NavMesh only for recovery. Search closest
            // candidates first, spreading unreachable-path work over AI updates.
            m_returnOnMesh = NavMesh.SamplePosition(from, out m_returnStart, 1f, NavMesh.AllAreas);
            m_findingReturn = true;
            m_state.Value = MovementState.Returning;
            FindReturnStep();
        }

        private void FindReturnStep()
        {
            m_nextThink = Time.time + Mathf.Max(0.05f, m_settings.ThinkInterval);
            Vector3 from = m_returnFrom;
            float knownHomeDistance = m_escapeTrail.Count > 0
                ? (m_escapeTrail[0] - from).sqrMagnitude : float.PositiveInfinity;
            for (int attempt = 0; attempt < 2 && m_returnCandidateIndex < m_returnCandidates.Count; attempt++)
            {
                int node = m_returnCandidates[m_returnCandidateIndex++];
                Vector3 end = m_graph.Nodes[node].Position;
                // The stored trail already proves this sidewalk point is reachable.
                // More distant candidates cannot improve the closest return location.
                if ((end - from).sqrMagnitude > knownHomeDistance + 0.6f)
                {
                    m_returnCandidateIndex = m_returnCandidates.Count;
                    break;
                }
                if (DirectGroundPath(from, end)) m_returnPath.Add(end);
                else if (m_returnOnMesh && NavMesh.SamplePosition(end, out NavMeshHit finish, 0.5f, NavMesh.AllAreas) &&
                    ClearSegment(from, m_returnStart.position) && ClearSegment(finish.position, end) &&
                    NavMesh.CalculatePath(m_returnStart.position, finish.position, NavMesh.AllAreas, m_navPath) &&
                    m_navPath.status == NavMeshPathStatus.PathComplete)
                {
                    m_returnPath.AddRange(m_navPath.corners);
                    m_returnPath.Add(end);
                }
                else continue;
                m_returnNode = node;
                StartReturning();
                return;
            }
            if (m_returnCandidateIndex < m_returnCandidates.Count) return;
            // No NavMesh required: retrace the validated escape trail to the sidewalk.
            for (int i = m_escapeTrail.Count - 1; i >= 0; i--) m_returnPath.Add(m_escapeTrail[i]);
            m_returnNode = m_trailHomeNode;
            StartReturning();
        }

        private bool DirectGroundPath(Vector3 from, Vector3 end)
        {
            if (!ClearSegment(from, end)) return false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, end) / 0.75f));
            Vector3 previous = from;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 sample = Vector3.Lerp(from, end, i / (float)steps);
                if (!TryGround(sample, out Vector3 ground) || Mathf.Abs(ground.y - sample.y) > 0.3f ||
                    Mathf.Abs(ground.y - previous.y) > 0.8f) return false;
                previous = ground;
            }
            return true;
        }

        private void StartReturning()
        {
            m_findingReturn = false;
            m_returnIndex = 0;
            m_state.Value = MovementState.Returning;
        }

        private void Return(float dt)
        {
            if (m_findingReturn)
            {
                if (Time.time >= m_nextThink) FindReturnStep();
                return;
            }
            if (m_returnIndex < m_returnPath.Count)
            {
                Vector3 target = m_returnPath[m_returnIndex];
                Move(target, Mathf.Max(0.1f, m_settings.RunningSpeed) * dt);
                if ((transform.position - target).sqrMagnitude < 0.0001f) m_returnIndex++;
                return;
            }
            if (m_returnNode >= 0)
            {
                m_previous = m_returnNode;
                m_target = m_graph.ChooseNext(m_returnNode, -1);
            }
            m_escapeTrail.Clear();
            m_state.Value = IsYardResident ? MovementState.Idle : MovementState.Walking;
        }

        private void StateChanged(MovementState oldState, MovementState next, bool asServer)
        {
            if (next != MovementState.Walking) m_blocked = m_touching = false;
            if (next != MovementState.Idle) StopYardPose();
            if (next == MovementState.Frightened) m_lastMotionTime = Time.time;
            ApplyState();
        }

        private void ApplyState()
        {
            if (m_state.Value != MovementState.Dead) return;
            m_collider.enabled = false;
            if (m_ragdoll == null) return;
            Vector3 impulse = m_punchDeath.Value ? m_punchDeathImpulse.Value : transform.forward * 2f + Vector3.up;
            if (!m_deathReactionApplied)
            {
                m_ragdoll.Fall(impulse, true);
                m_deathReactionApplied = true;
            }
            else if ((impulse - m_appliedDeathImpulse).sqrMagnitude > .000001f)
                m_ragdoll.AddImpulse(impulse - m_appliedDeathImpulse);
            m_appliedDeathImpulse = impulse;
            // SyncVar callbacks may arrive before or after the dead state. Correct
            // the impulse once all values arrive without adding the default death shove.
            if (m_punchDeath.Value && !m_deathSpinApplied && m_punchSpin.Value.sqrMagnitude > .001f)
            {
                m_ragdoll.AddTumble(m_punchSpin.Value);
                m_deathSpinApplied = true;
            }
        }

        private void Update()
        {
            if (IsServerInitialized && m_initialised && IsAlive && !m_batAirborne.Value && Time.time < m_punchResumeAt)
                transform.position += NpcImpactPhysics.StepKnockback(ref m_punchKnockbackVelocity,
                    NpcImpactPhysics.KnockbackDamping, Time.deltaTime);
            if (m_animator == null || !m_animator.enabled || m_state.Value == MovementState.Dead) return;
            float speed = m_state.Value == MovementState.Walking ? 0.5f :
                m_state.Value == MovementState.Frightened || m_state.Value == MovementState.Returning ? 1f : 0f;
            if ((transform.position - m_lastVisualPosition).sqrMagnitude >= 0.000001f)
                m_lastMotionTime = Time.time;
            if (Time.time - m_lastMotionTime > 0.2f) speed = 0f;
            m_animator.SetFloat(SpeedHash, speed, 0.08f, Time.deltaTime);
            m_lastVisualPosition = transform.position;
        }
    }
}
