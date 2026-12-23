using System.Collections.Generic;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Single server Rigidbody motor. Input is independent of player input devices.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
    [RequireComponent(typeof(VehicleDestruction))]
    public sealed partial class MagneticHoverboardController : NetworkBehaviour
    {
        private PhysicsQueryBuffer m_queries;
        public static readonly HashSet<MagneticHoverboardController> ActiveBoards = new();
        [SerializeField] private MagneticHoverboardSettings m_settings;
        [SerializeField] private VehicleSkidMarks m_skidMarks = new();
        [SerializeField] private Rigidbody m_body;
        [SerializeField] private VehicleAudioEmitter m_engineAudio;
        [SerializeField] private Transform m_visual;
        [SerializeField, Range(0f, .08f)] private float m_crashSquash = .04f;
        private readonly Feedback.VisualSquash m_crashShape = new();
        [SerializeField] private Transform m_driverAnchor;
        [SerializeField] private Transform m_couchAnchor;
        [SerializeField] private Transform m_cameraTarget;
        [SerializeField] private Transform[] m_hoverProbes;
        [SerializeField] private Transform m_leftArm;
        [SerializeField] private Transform m_rightArm;
        [SerializeField] private Transform m_leftGrip;
        [SerializeField] private Transform m_rightGrip;
        [SerializeField] private BoxCollider m_cargoCollider;
        [SerializeField] private BoxCollider m_chassisCollider;
        [SerializeField] private BoxCollider m_deckCollider;
        [SerializeField] private Transform[] m_loadingPoints;
        [SerializeField] private bool m_placeNearDepot;
        private readonly SyncVar<NetworkObject> m_driver = new();
        private readonly SyncVar<NetworkObject> m_couch = new();
        private readonly SyncVar<float> m_steering = new();
        private readonly SyncVar<float> m_health = new();
        private readonly SyncVar<bool> m_destroyed = new();
        private readonly Dictionary<int, float> m_nextCharacterImpactTime = new();
        private readonly CouchGuys.Gameplay.Weapons.BaseballBatVehicleLaunch m_batLaunch = new();
        private float m_nextCollisionDamageTime;
        private Vector2 m_input;
        private bool m_lookSteering;
        private Vector3 m_lookHeading;
        private float m_lastInput, m_turn, m_armProgress;
        private bool m_ready;
        private Vector3 m_previousEnginePosition;
        private Vector3 m_visualPosition;
        private Quaternion m_visualRotation, m_leftClosed, m_rightClosed;
        private PhysicsMaterial m_contactMaterial;
        public MagneticHoverboardSettings Settings => m_settings;
        // Capture changes the rider and weapon only; health, damage resistance and handling stay intact.
        public MagneticHoverboardSettings DriverSettings =>
            TryGetComponent(out HoverboardRaider raider) && raider.CapturedPlayerSettings != null
                ? raider.CapturedPlayerSettings : m_settings;
        public float Health => m_health.Value;
        public float HealthFraction => m_settings != null ? Mathf.Clamp01(Health / Mathf.Max(1f, m_settings.MaximumHealth)) : 0f;
        public event System.Action HealthChanged;
        public bool IsDestroyed => m_destroyed.Value;
        public NetworkObject Driver => m_driver.Value;
        public bool HasThiefDriver => Driver != null && Driver.TryGetComponent<ThiefNavigator>(out _);
        internal bool HasPlayerDriver => Driver != null && Driver.TryGetComponent<PlayerHoverboardInteractor>(out _);
        internal bool AllowsPlayerDriving => !TryGetComponent(out HoverboardRaider raider) || raider.AllowsPlayerDriving;
        internal Vector3 CombatAimPoint => m_chassisCollider != null ? m_chassisCollider.bounds.center : transform.position;
        public CouchCarryController Couch => m_couch.Value != null ? m_couch.Value.GetComponent<CouchCarryController>() : null;
        public Transform CouchAnchor => m_couchAnchor;
        public Transform DriverAnchor => m_driverAnchor;
        public Transform CameraTarget => m_cameraTarget;
        public Transform LeftGrip => m_leftGrip;
        public Transform RightGrip => m_rightGrip;
        public bool AllowsCouchMounting => m_settings != null && m_settings.AllowCouchMounting;
        public bool AllowsDeckRiders => m_settings != null && m_settings.AllowDeckRiders && m_deckCollider != null && !IsDestroyed && Couch == null;
        internal Vector3 RearDeckPoint => m_deckCollider.transform.TransformPoint(m_deckCollider.center +
            new Vector3(0f, m_deckCollider.size.y * .5f, -m_deckCollider.size.z * .28f));
        public Vector3 DeckVelocity => m_body != null ? m_body.linearVelocity : Vector3.zero;
        public bool ContainsDeckFeet(Vector3 feet, float extraTolerance = 0f)
        {
            if (!AllowsDeckRiders || !m_deckCollider.enabled || !gameObject.activeInHierarchy) return false;
            Vector3 local = m_deckCollider.transform.InverseTransformPoint(feet) - m_deckCollider.center;
            Vector3 half = m_deckCollider.size * .5f;
            return Mathf.Abs(local.x) <= half.x + .08f + extraTolerance && Mathf.Abs(local.z) <= half.z + .08f + extraTolerance &&
                Mathf.Abs(local.y - half.y) <= m_settings.DeckContactTolerance + extraTolerance;
        }
        public float Speed => m_body != null ? m_body.linearVelocity.magnitude : 0f;
        public Vector3 MountPosition => transform.TransformPoint(DriverSettings.DriverPositionOffset);
        public bool IsInMountRange(Vector3 playerRoot)
        {
            if (m_settings == null || !float.IsFinite(playerRoot.x) ||
                !float.IsFinite(playerRoot.y) || !float.IsFinite(playerRoot.z)) return false;
            return m_settings.UseBoardingArea
                ? m_settings.BoardingArea.Contains(transform.InverseTransformPoint(playerRoot))
                : Vector3.Distance(playerRoot, MountPosition) <= m_settings.MountRange;
        }
        public Vector3 MagnetPosition => m_couchAnchor != null ? m_couchAnchor.position : transform.position;

        private void Awake()
        {
            m_body ??= GetComponent<Rigidbody>();
            m_chassisCollider ??= GetComponent<BoxCollider>();
            m_body.isKinematic = true;
            if (m_settings == null) { enabled = false; return; }
            m_body.mass = m_settings.Mass;
            m_body.useGravity = true;
            m_body.interpolation = RigidbodyInterpolation.Interpolate;
            m_body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            m_body.angularDamping = 5f;
            m_body.maxAngularVelocity = 4f;
            m_contactMaterial = new PhysicsMaterial("Hoverboard contact") {
                dynamicFriction = m_settings.CollisionFriction, staticFriction = m_settings.CollisionFriction,
                bounciness = m_settings.CollisionRestitution,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.sharedMaterial = m_contactMaterial;
            m_visualPosition = m_visual.localPosition; m_visualRotation = m_visual.localRotation;
            if (m_leftArm != null) m_leftClosed = m_leftArm.localRotation;
            if (m_rightArm != null) m_rightClosed = m_rightArm.localRotation;
            ApplyDriverSettings();
            if (m_couchAnchor != null)
            {
                m_couchAnchor.localPosition = m_settings.AttachmentPositionOffset;
                m_couchAnchor.localRotation = Quaternion.Euler(m_settings.AttachmentRotationOffset);
            }
            m_couch.OnChange += OnCargoChanged;
            m_health.OnChange += OnHealthChanged;
            m_destroyed.OnChange += OnDestroyedChanged;
        }
        private readonly VehicleContactCache m_trafficContacts = new();
        internal VehicleContactCache TrafficContacts => m_trafficContacts.Refresh(m_body, true);

        private void OnTransformChildrenChanged() => m_trafficContacts.Invalidate();

        private void OnEnable()
        {
            m_trafficContacts.Invalidate();
            ActiveBoards.Add(this);
        }
        public void ApplyDriverSettings()
        {
            if (m_driverAnchor == null || DriverSettings == null) return;
            m_driverAnchor.localPosition = DriverSettings.DriverPositionOffset;
            m_driverAnchor.localRotation = Quaternion.Euler(DriverSettings.DriverRotationOffset);
        }
        private void OnDisable()
        {
            m_skidMarks.Clear();
            m_crashShape.Stop();
            ActiveBoards.Remove(this);
        }
        private void OnDestroy()
        {
            ClearBlastVisuals();
            StopSpinSound();
            m_couch.OnChange -= OnCargoChanged;
            m_health.OnChange -= OnHealthChanged;
            m_destroyed.OnChange -= OnDestroyedChanged;
            if (m_contactMaterial != null) Destroy(m_contactMaterial);
        }
        private void OnHealthChanged(float previous, float next, bool asServer) => HealthChanged?.Invoke();

        private void OnCargoChanged(NetworkObject previous, NetworkObject next, bool asServer)
        {
            if (m_cargoCollider == null) return;
            m_cargoCollider.enabled = next != null && AllowsCouchMounting;
            CouchCarryController couch = Couch;
            if (couch == null) return;
            Bounds cargo = couch.CargoBounds;
            m_cargoCollider.center = transform.InverseTransformPoint(m_couchAnchor.TransformPoint(cargo.center));
            m_cargoCollider.size = new Vector3(cargo.size.z,cargo.size.y,cargo.size.x);
        }
        public override void OnStartServer()
        {
            base.OnStartServer();
            m_health.Value = m_settings.MaximumHealth;
            m_destroyed.Value = false;
            m_nextCharacterImpactTime.Clear();
            m_nextCollisionDamageTime = 0f;
            m_ready = !m_placeNearDepot;
            if (m_placeNearDepot) { m_body.isKinematic = true; StartCoroutine(PlaceNearDepot()); }
            else m_body.isKinematic = false;
        }
        private System.Collections.IEnumerator PlaceNearDepot()
        {
            var generator = FindFirstObjectByType<CouchGuys.ProceduralGeneration.NeighbourhoodGenerator>();
            while (generator != null && !generator.HasGeneratedNeighbourhood) yield return null;
            if (!IsServerInitialized || IsDestroyed) yield break;
            Transform marker = generator != null ? generator.GeneratedStartingArea.RoadConnection : transform;
            bool placed = false;
            for (int ring=0; ring<5 && !placed; ring++) foreach (float side in new[] {1f,-1f})
            {
                Vector3 candidate=marker.position+marker.forward*(5f+ring*2f)+marker.right*side*3f;
                if (!TryGround(candidate+Vector3.up*10f,30f,out RaycastHit ground)) continue;
                Quaternion rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(marker.forward,Vector3.up));
                Vector3 position=ground.point+Vector3.up*m_settings.HoverHeight;
                if (Physics.CheckBox(position+Vector3.up,new Vector3(.85f,1f,2.3f),rotation,~0,QueryTriggerInteraction.Ignore)) continue;
                transform.SetPositionAndRotation(position,rotation); m_body.position=position; m_body.rotation=rotation;
                GetComponent<FishNet.Component.Transforming.NetworkTransform>()?.Teleport(); placed=true; break;
            }
            if (!placed) Debug.LogWarning("Hoverboard: depot placement obstructed; using authored scene position.",this);
            m_ready=true; m_body.isKinematic=false;
        }
        public override void OnStartClient()
        {
            base.OnStartClient();
            m_previousEnginePosition = transform.position;
            if (!IsServerInitialized) m_body.isKinematic = true;
            m_armProgress = Couch != null ? 1f : 0f;
            OnCargoChanged(null,m_couch.Value,false);
            OnDestroyedChanged(false, IsDestroyed, false);
        }
        public override void OnStopClient()
        {
            m_skidMarks.Clear();
            ClearBlastVisuals();
            StopSpinSound();
            if (m_engineAudio != null) m_engineAudio.StopLocal();
            base.OnStopClient();
        }
        public override void OnStopServer()
        {
            if (Driver != null && Driver.TryGetComponent(out PlayerHoverboardInteractor p)) p.ReleaseServer(true);
            if (Driver != null && Driver.TryGetComponent(out ThiefNavigator thief)) thief.ReleaseHoverboardServer();
            if (Couch != null) Couch.ReleaseHoverboardServer(transform.position + Vector3.up * 1.5f, transform.rotation);
            m_couch.Value = null;
            base.OnStopServer();
        }

        [Server] public bool TryMountServer(PlayerHoverboardInteractor player)
        {
            if (!AllowsPlayerDriving) return false;
            if (!IsServerInitialized || IsDestroyed || player == null || Driver != null || !player.CanMount || Speed > m_settings.MagnetMaximumSpeed ||
                !IsInMountRange(player.transform.position)) return false;
            m_driver.Value = player.NetworkObject;
            if (TryGetComponent(out HoverboardRaider raider)) raider.NotifyPlayerMountedServer();
            ResetWeaponLook();
            m_input = Vector2.zero; m_lastInput = Time.time;
            return true;
        }
        [Server] internal bool TryMountThiefServer(ThiefNavigator thief)
        {
            if (!IsServerInitialized || IsDestroyed || Driver != null || Couch == null ||
                Couch.IsCargoTransitioning || thief == null || !thief.CanStealHoverboard ||
                Speed > m_settings.MagnetMaximumSpeed ||
                (thief.transform.position - MountPosition).sqrMagnitude > m_settings.MountRange * m_settings.MountRange)
                return false;
            m_driver.Value = thief.NetworkObject;
            ResetWeaponLook();
            m_input = Vector2.zero; m_lastInput = Time.time;
            return true;
        }
        [Server] public void ReleaseDriverServer(NetworkObject player)
        {
            if (Driver != player) return;
            ProtectExitingRiderServer(player);
            m_driver.Value = null; m_input = Vector2.zero;
            ResetWeaponLook();
        }

        [Server]
        internal void ProtectExitingRiderServer(NetworkObject rider)
        {
            if (rider == null || m_settings.DamageSettings == null || !rider.TryGetComponent(out PlayerHealth health)) return;
            int id = health.GetInstanceID();
            m_nextCharacterImpactTime.TryGetValue(id, out float next);
            m_nextCharacterImpactTime[id] = Mathf.Max(next, Time.time + m_settings.DamageSettings.ExitImpactGracePeriod);
        }

        [Server] internal bool TryMountCombatDriverServer(ThiefNavigator thief)
        {
            if (!IsServerInitialized || IsDestroyed || Driver != null || thief == null ||
                !thief.IsCombatOnly || !thief.IsRidingHoverboard || thief.CombatSquad == null ||
                thief.CombatSquad.Board != this) return false;
            m_driver.Value = thief.NetworkObject;
            m_input = Vector2.zero; m_lastInput = Time.time;
            return true;
        }
        [Server] public void SetInputServer(NetworkObject source, Vector2 input)
        {
            if (IsDestroyed || source == null || source != Driver || !float.IsFinite(input.x) || !float.IsFinite(input.y)) return;
            m_input = Vector2.ClampMagnitude(input, 1f); m_lastInput = Time.time;
            ResetWeaponLook();
        }

        [Server] public void SetLookInputServer(NetworkObject source, float throttle, Vector3 lookDirection)
        {
            if (IsDestroyed || source == null || source != Driver || !float.IsFinite(throttle) ||
                !float.IsFinite(lookDirection.x) || !float.IsFinite(lookDirection.y) || !float.IsFinite(lookDirection.z) ||
                lookDirection.sqrMagnitude < .001f || !float.IsFinite(lookDirection.sqrMagnitude)) return;
            lookDirection.Normalize();
            Vector3 heading = Vector3.ProjectOnPlane(lookDirection, Vector3.up);
            if (heading.sqrMagnitude < .001f) return;
            m_input = new Vector2(0f, Mathf.Clamp(throttle, -1f, 1f));
            m_lookHeading = heading.normalized;
            m_lookSteering = true;
            m_weaponLook.Value = lookDirection;
            m_lastInput = Time.time;
            ApplyWeaponLook();
        }

        private void FixedUpdate()
        {
            if (IsServerInitialized && m_spinning) TickMinigunServer();
            if (CouchGuys.Gameplay.Weapons.BalloonLiftEffect.IsLifted(this)) return;
            if (IsServerInitialized && !IsDestroyed && !m_ready) { m_body.isKinematic = true; return; }
            if (!IsServerInitialized || IsDestroyed || m_settings == null || m_body.isKinematic) return;
            if (m_batLaunch.Tick(m_body)) return;
            if (Driver != null && (!Driver.IsSpawned || (!HasThiefDriver && !Driver.Owner.IsActive &&
                !(Driver.TryGetComponent(out DebugCouchBotController bot) && bot.IsAiTeammate)) ||
                Driver.TryGetComponent(out ThiefHealth thiefHealth) && (!thiefHealth.IsAlive || thiefHealth.IsBeingKnockedBack) ||
                Driver.TryGetComponent(out PlayerHealth h) && (!h.IsAlive || h.IsKnockedDown)))
            {
                if (Driver.TryGetComponent(out PlayerHoverboardInteractor p)) p.ReleaseServer(true);
                else if (Driver.TryGetComponent(out ThiefNavigator thief)) thief.ReleaseHoverboardServer();
                else { m_driver.Value = null; m_input = Vector2.zero; }
            }
            Vector2 input = Driver != null && Time.time - m_lastInput < m_settings.InputTimeout ? m_input : Vector2.zero;
            bool lookSteering = m_lookSteering && Driver != null && Time.time - m_lastInput < m_settings.InputTimeout;
            Vector3 normal = Vector3.zero; float groundDistance = 0f; int grounded = 0;
            foreach (Transform probe in m_hoverProbes)
            {
                if (!TryGround(probe.position + Vector3.up * .5f, m_settings.GroundDetectionDistance, out RaycastHit hit)) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > m_settings.MaximumSlopeAngle) continue;
                normal += hit.normal; groundDistance += hit.distance - .5f; grounded++;
            }
            float dt = Time.fixedDeltaTime;
            float headingError = lookSteering ? Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), m_lookHeading, Vector3.up) : 0f;
            float steering = lookSteering ? Mathf.Clamp(headingError / 45f, -1f, 1f) : input.x;
            m_turn = Mathf.Lerp(m_turn, steering, 1f - Mathf.Exp(-m_settings.TurningResponsiveness * dt));
            m_steering.Value = m_turn;
            if (grounded == 0) return;
            normal.Normalize(); groundDistance /= grounded;
            float lift = (m_settings.HoverHeight - groundDistance) * m_settings.HoverSpringStrength -
                Vector3.Dot(m_body.linearVelocity, Vector3.up) * m_settings.HoverDamping - Physics.gravity.y;
            m_body.AddForce(Vector3.up * Mathf.Clamp(lift, -20f, 65f), ForceMode.Acceleration);
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal).normalized;
            float speed = Vector3.Dot(m_body.linearVelocity, forward);
            float target = input.y * (input.y < 0 ? m_settings.ReverseSpeed : Couch != null ? m_settings.LoadedSpeed : m_settings.MaximumForwardSpeed);
            float rate = Mathf.Abs(input.y) < .01f ? m_settings.Deceleration : speed * input.y < -.1f ? m_settings.BrakingStrength : m_settings.Acceleration;
            float change = Mathf.MoveTowards(speed, target, rate * dt) - speed;
            m_body.AddForce(forward * (change / dt), ForceMode.Acceleration);
            Vector3 lateral = Vector3.ProjectOnPlane(m_body.linearVelocity, normal) - forward * speed;
            m_body.AddForce(-lateral * m_settings.LateralGrip, ForceMode.Acceleration);
            // Cancel downhill gravity while supported; there are no wheel forces.
            m_body.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, normal), ForceMode.Acceleration);
            // Mouse heading remains direct in reverse and can turn the hovering board at rest.
            float yaw = lookSteering
                ? Mathf.Clamp(headingError * m_settings.TurningResponsiveness, -m_settings.TurningSpeed, m_settings.TurningSpeed) * dt
                : m_turn * m_settings.TurningSpeed * Mathf.Clamp(speed / 3f, -1f, 1f) * dt;
            Quaternion aligned = Quaternion.Slerp(m_body.rotation, Quaternion.LookRotation(forward, normal), 1f - Mathf.Exp(-m_settings.GroundAlignment * dt));
            m_body.MoveRotation(Quaternion.AngleAxis(yaw, normal) * aligned);
            m_body.angularVelocity = Vector3.zero;
        }

        // Ignore our own body, players and loose cargo when finding drivable ground.
        internal bool TryGround(Vector3 origin, float distance, out RaycastHit ground)
        {
            ground = default; float closest = float.PositiveInfinity;
            foreach (RaycastHit hit in m_queries.Raycast(origin, Vector3.down, distance, m_settings.GroundMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= closest || hit.collider.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<CouchGuys.Gameplay.Traffic.TrafficVehicleController>() is { IsOrdinaryTraffic: true } ||
                    hit.collider.GetComponentInParent<CouchCarryController>() != null || hit.collider.GetComponentInParent<PlayerHealth>() != null ||
                    hit.collider.GetComponentInParent<PedestrianController>() != null || hit.collider.GetComponentInParent<ThiefHealth>() != null) continue;
                ground = hit; closest = hit.distance;
            }
            return closest < float.PositiveInfinity;
        }
        private void LateUpdate()
        {
            if (IsClientInitialized && IsSpawned)
                m_skidMarks.Update(transform, !IsDestroyed && !m_batLaunch.Active, Time.deltaTime);
            if (IsClientInitialized && m_engineAudio != null && m_settings != null)
                UpdateEngineAudio(Time.deltaTime);
            if (m_settings == null || IsDestroyed) return;
            float blend = 1f - Mathf.Exp(-m_settings.BankingSmoothing * Time.deltaTime);
            m_visual.localPosition = m_visualPosition + Vector3.up * (Mathf.Sin(Time.time * m_settings.BobbingFrequency * Mathf.PI * 2f) * m_settings.BobbingAmplitude);
            m_visual.localRotation = Quaternion.Slerp(m_visual.localRotation, m_visualRotation *
                Quaternion.Euler(0,0,-m_steering.Value * m_settings.BankingAngle), blend);
            m_armProgress = Mathf.MoveTowards(m_armProgress, Couch != null ? 1f : 0f, m_settings.ArmAnimationSpeed * Time.deltaTime);
            if (m_leftArm != null) m_leftArm.localRotation = m_leftClosed * Quaternion.Euler((1-m_armProgress) * m_settings.ArmOpenAngle,0,0);
            if (m_rightArm != null) m_rightArm.localRotation = m_rightClosed * Quaternion.Euler(-(1-m_armProgress) * m_settings.ArmOpenAngle,0,0);
            ApplyWeaponLook();
        }

        private void UpdateEngineAudio(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Vector3 position = transform.position;
            // Spectators use the smoothed network pose because their board is kinematic.
            Vector3 velocity = IsServerInitialized ? m_body.linearVelocity : (position - m_previousEnginePosition) / deltaTime;
            m_previousEnginePosition = position;
            velocity.y = 0f;
            float speedFraction = Mathf.Clamp01(velocity.magnitude / m_settings.MaximumForwardSpeed);
            m_engineAudio.UpdateEngineLoop(Driver != null && !IsDestroyed, speedFraction, deltaTime);
        }

        public bool IsNearMagnet(Vector3 bodyPosition, CouchCarryController carriedCouch = null)
        {
            if (!AllowsCouchMounting) return false;
            // A carrier stands beyond the couch, rather than inside it. Include
            // its half-size in reach while still validating the couch at the point.
            float reach=m_settings.LoadingPointRange;
            if(carriedCouch!=null)
                reach+=Vector3.Scale(carriedCouch.CargoBounds.extents,carriedCouch.transform.lossyScale).magnitude;
            if (m_loadingPoints == null || m_loadingPoints.Length == 0)
                return Vector3.Distance(bodyPosition,MagnetPosition) <= reach + .7f;
            foreach (Transform point in m_loadingPoints)
                if (point != null && Vector3.Distance(bodyPosition,point.position) <= reach) return true;
            return false;
        }
        public bool IsCouchInLoadingRange(CouchCarryController couch)
        {
            if(!AllowsCouchMounting || couch == null) return false;
            if(m_loadingPoints == null || m_loadingPoints.Length == 0)
                return Vector3.Distance(couch.transform.TransformPoint(couch.CargoBounds.center),MagnetPosition) <= m_settings.AttachmentRange;
            foreach(Transform point in m_loadingPoints)
            {
                if(point == null) continue;
                Vector3 nearest=couch.transform.TransformPoint(couch.CargoBounds.ClosestPoint(couch.transform.InverseTransformPoint(point.position)));
                if(Vector3.Distance(nearest,point.position) <= m_settings.AttachmentRange) return true;
            }
            return false;
        }
        public CouchCarryController FindAvailableCouch()
        {
            if (!AllowsCouchMounting || IsDestroyed || Couch != null || Speed > m_settings.MagnetMaximumSpeed) return null;
            CouchCarryController closest = null; float distance = float.PositiveInfinity;
            foreach (Collider c in m_queries.OverlapSphere(MagnetPosition, m_settings.AttachmentRange + m_settings.LoadingPointRange, ~0, QueryTriggerInteraction.Ignore))
            {
                CouchCarryController couch = c.GetComponentInParent<CouchCarryController>();
                if (couch == null || !couch.IsSpawned || couch.IsSled || couch.IsLoaded || !couch.IsPickupAvailable || couch.ActiveCarrierCount > 0 || !IsCouchInLoadingRange(couch)) continue;
                float d = (couch.transform.TransformPoint(couch.CargoBounds.center) - MagnetPosition).sqrMagnitude;
                if (d < distance) { distance = d; closest = couch; }
            }
            return closest;
        }
        [Server] public bool InteractMagnetServer(PlayerHoverboardInteractor player)
            => InteractMagnetServer(player,out _);
        [Server] public bool InteractMagnetServer(PlayerHoverboardInteractor player, out string reason)
        {
            reason="Stop and dismount the hoverboard before loading";
            if (!AllowsCouchMounting) { reason = "Couches cannot be mounted on this hoverboard"; return false; }
            if (!IsServerInitialized || IsDestroyed || player == null || !player.CanUseMagnet || Speed > m_settings.MagnetMaximumSpeed || Driver != null) return false;
            var carrier=player.GetComponent<PlayerCouchCarrier>();
            var carried=carrier != null ? carrier.CarriedCouch : null;
            reason="Move closer to either side loading point";
            if(!IsNearMagnet(player.LoadingOrigin,carried)) return false;
            if (Couch != null)
            {
                reason="Release your carried couch before unloading";
                if(carried != null)return false;
                CouchCarryController couch = Couch;
                reason="Clear the space behind the hoverboard to release the couch";
                if (couch.IsCargoTransitioning || !TryGetCouchExit(couch, out Vector3 position, out Quaternion rotation)) return false;
                couch.ReleaseHoverboardServer(position, rotation); m_couch.Value = null;
                return true;
            }
            CouchCarryController candidate = carried != null ? carried : FindAvailableCouch();
            reason="Bring an available couch to either side loading point";
            if(candidate == null || !IsCouchInLoadingRange(candidate))return false;
            reason="Clear the platform and the path from the couch";
            if(!HasMagnetClearance(candidate,carried != null ? carrier : null))return false;
            reason="This couch is not available for loading";
            if(!candidate.MountOnHoverboardServer(this,carried != null ? carrier : null)) return false;
            m_couch.Value = candidate.NetworkObject;
            return true;
        }
        internal bool TryAutoLoadCouchServer(CouchCarryController couch, bool mount)
        {
            if (!AllowsCouchMounting || !IsServerInitialized || !IsSpawned || !m_ready || IsDestroyed || m_settings == null ||
                Driver != null || Couch != null || Speed > m_settings.MagnetMaximumSpeed ||
                couch == null || !couch.IsSpawned || couch.IsSled || couch.IsLoaded ||
                !couch.IsPickupAvailable || couch.IsCargoTransitioning || !IsCouchInLoadingRange(couch) ||
                !HasMagnetClearance(couch)) return false;
            if (!mount) return true;
            if (!couch.MountOnHoverboardServer(this)) return false;
            m_couch.Value = couch.NetworkObject;
            return true;
        }
        internal void ForgetCouchServer(CouchCarryController couch)
        {
            if (IsServerInitialized && Couch == couch) m_couch.Value = null;
        }
        private bool HasMagnetClearance(CouchCarryController couch, PlayerCouchCarrier loader = null)
        {
            Bounds bounds=couch.CargoBounds;
            Vector3 start=couch.transform.TransformPoint(bounds.center), end=m_couchAnchor.TransformPoint(bounds.center);
            foreach(RaycastHit hit in m_queries.Raycast(start,(end-start).normalized,Vector3.Distance(start,end),~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.transform.IsChildOf(transform) && !hit.collider.transform.IsChildOf(couch.transform) &&
                    !couch.IsCarrierColliderServer(hit.collider) &&
                    (loader == null || !hit.collider.transform.IsChildOf(loader.transform))) return false;
            foreach(Collider hit in Physics.OverlapBox(end,Vector3.Scale(bounds.extents,couch.transform.lossyScale),m_couchAnchor.rotation,~0,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(couch.transform) &&
                    !couch.IsCarrierColliderServer(hit))return false;
            return true;
        }
        private bool TryGetCouchExit(CouchCarryController couch, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.right, Vector3.up));
            Bounds bounds = couch.CargoBounds;
            Vector3 scale = couch.transform.lossyScale;
            Vector3 extents = Vector3.Scale(bounds.extents, new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
            Vector3 offset = Vector3.Scale(bounds.center, scale);
            for (int ring=0; ring<3; ring++)
                foreach (float side in new[] {0f,1f,-1f})
                {
                    Vector3 target = transform.position - transform.forward * (m_settings.DetachmentDistance + ring) + transform.right * side * 1.5f;
                    if (!TryGround(target + Vector3.up * 4f, 8f, out RaycastHit ground) || Vector3.Angle(ground.normal,Vector3.up)>m_settings.MaximumSlopeAngle) continue;
                    Vector3 candidate = ground.point + Vector3.up * (extents.y + .08f) - rotation * offset;
                    bool blocked = false;
                    foreach (Collider hit in Physics.OverlapBox(candidate + rotation * offset, extents + Vector3.one * .025f, rotation, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.transform.IsChildOf(couch.transform)) { blocked = true; break; }
                    if (!blocked) { position=candidate; return true; }
                }
            return false;
        }
        public bool TryGetDriverExit(CharacterController capsule, out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.Euler(0,transform.eulerAngles.y,0);
            for (int ring=0; ring<3; ring++) foreach (float side in new[] {1f,-1f})
            {
                Vector3 target = MountPosition + transform.right * side * (m_settings.DismountDistance + ring * .7f);
                if (!TryGround(target+Vector3.up*3f, 7f, out RaycastHit ground) || ground.normal.y < .75f) continue;
                float radius = capsule.radius; float height = Mathf.Max(capsule.height, radius*2);
                Vector3 p = ground.point + Vector3.up * .08f - rotation * capsule.center + Vector3.up * (height*.5f);
                Vector3 centre = p + rotation * capsule.center;
                bool blocked = false;
                foreach (Collider hit in Physics.OverlapCapsule(centre+Vector3.up*(height*.5f-radius),centre-Vector3.up*(height*.5f-radius),radius,~0,QueryTriggerInteraction.Ignore))
                    if (hit!=capsule) { blocked=true; break; }
                if (!blocked) { position=p; return true; }
            }
            return false;
        }
        [Header("Crash presentation")]
        [SerializeField] private CouchGuys.Feedback.GameFeelSettings m_gameFeel;
        private float m_nextCrashFeedback;

        private void SendCrashFeedback(Collision collision)
        {
            if (m_gameFeel == null || Time.time < m_nextCrashFeedback) return;
            float speed = 0f;
            ContactPoint contact = collision.GetContact(0);
            for (int i = 0; i < collision.contactCount; i++)
            {
                var candidate = collision.GetContact(i);
                // Ignore road seams, slope transitions, and ordinary suspension contacts.
                if (Mathf.Abs(candidate.normal.y) > .65f) continue;
                float approach = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, candidate.normal));
                if (approach > speed) { speed = approach; contact = candidate; }
            }
            if (speed < m_gameFeel.MinimumCrashSpeed) return;
            m_nextCrashFeedback = Time.time + Mathf.Max(.05f, m_gameFeel.CrashCooldown);
            CrashFeedbackObserversRpc(contact.point, contact.normal, Mathf.InverseLerp(
                m_gameFeel.MinimumCrashSpeed, Mathf.Max(m_gameFeel.MinimumCrashSpeed + .1f, m_gameFeel.FullCrashSpeed), speed));
        }

        [ObserversRpc]
        private void CrashFeedbackObserversRpc(Vector3 point, Vector3 normal, float strength)
        {
            if (m_gameFeel == null) return;
            m_crashShape.Play(m_visual, normal, -m_crashSquash * Mathf.Lerp(.3f, 1f, strength), .26f);
            CouchGuys.Feedback.GameFeelWorldEffect.Play(m_gameFeel.CrashPrefab, point + normal * .03f, normal, strength);
            CouchGuys.Feedback.PlayerGameFeel.VehicleCrash(gameObject, normal, strength);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServerInitialized || IsDestroyed || m_body.isKinematic || collision.contactCount == 0) return;
            if (collision.collider.GetComponentInParent<PlayerHealth>() == null &&
                collision.collider.GetComponentInParent<ThiefHealth>() == null &&
                collision.collider.GetComponentInParent<PedestrianController>() == null)
                SendCrashFeedback(collision);
            var car = collision.collider.GetComponentInParent<TrafficVehicleController>();
            if (car != null && car.TryResolveRogueRamServer(this)) return;
            Vector3 velocity = Vector3.ProjectOnPlane(m_body.linearVelocity, Vector3.up);
            Vector3 approach = Vector3.ProjectOnPlane(collision.relativeVelocity, Vector3.up);
            if (approach.sqrMagnitude > velocity.sqrMagnitude) velocity = approach;
            var pedestrian = collision.collider.GetComponentInParent<PedestrianController>();
            if (pedestrian != null)
            {
                pedestrian.ApplyVehicleImpactServer(velocity.magnitude, collision.GetContact(0).point, velocity.normalized, offender: Driver);
                return;
            }
            var player = collision.collider.GetComponentInParent<PlayerHealth>();
            var thief = collision.collider.GetComponentInParent<ThiefHealth>();
            if (player != null || thief != null)
            {
                if (player != null && player.TryGetComponent(out PlayerHoverboardInteractor passenger) &&
                    (passenger.RidingBoard == this || ContainsDeckFeet(passenger.DeckFeet))) return;
                if (player == null || player.NetworkObject != Driver)
                    ApplyCharacterImpactServer(player, thief, velocity, collision.GetContact(0).point);
                return;
            }
            if (Mathf.Abs(collision.GetContact(0).normal.y)<.5f)
                m_body.linearVelocity *= 1f-m_settings.CollisionBraking;
            if (Time.time < m_nextCollisionDamageTime || TruckController.IsGroundSurface(collision.collider)) return;
            float speed = 0f;
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 normal = collision.GetContact(i).normal;
                if (Mathf.Abs(normal.y) > .65f) continue;
                speed = Mathf.Max(speed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)));
            }
            float damage = m_settings.CollisionDamage(speed);
            var streetlight = collision.collider.GetComponentInParent<CouchGuys.ProceduralGeneration.StreetlightPlaceholder>();
            if (streetlight != null) damage *= streetlight.TruckCollisionDamageMultiplier;
            if (damage <= 0f) return;
            m_nextCollisionDamageTime = Time.time + m_settings.DamageSettings.CollisionDamageCooldown;
            ApplyDamageServer(damage);
        }

        [Server]
        private void ApplyCharacterImpactServer(PlayerHealth player, ThiefHealth thief, Vector3 velocity, Vector3 point)
        {
            var rules = m_settings.DamageSettings;
            if (rules == null || velocity.magnitude < .1f) return;
            int id = (player != null ? (Object)player : thief).GetInstanceID();
            if (m_nextCharacterImpactTime.TryGetValue(id, out float next) && Time.time < next) return;
            m_nextCharacterImpactTime[id] = Time.time + rules.CollisionDamageCooldown;
            float damage = Mathf.Max(0f, velocity.magnitude - rules.MinimumCharacterImpactSpeed) * rules.CharacterImpactDamageMultiplier;
            float scale = Mathf.Lerp(.2f, 1.5f, Mathf.InverseLerp(0f,
                Mathf.Max(rules.MinimumCharacterImpactSpeed + .1f, rules.MaxForwardSpeed / 3.6f), velocity.magnitude));
            float force = rules.CharacterKnockbackForce * scale;
            float lift = rules.CharacterKnockbackUpwardForce * scale;
            if (player != null) player.ApplyVehicleImpactServer(damage, velocity.normalized, force, lift);
            else thief.ApplyVehicleImpactServer(Driver != null ? thief.CurrentHealth : damage,
                velocity.normalized, Mathf.Max(force, velocity.magnitude), lift, impactPosition: point);
        }

        [Server]
        internal void ApplyRogueRamDamageServer(float healthFraction)
        {
            ApplyDamageServer(m_settings.MaximumHealth * Mathf.Clamp01(healthFraction));
        }

        [Server]
        public void ApplyBulletDamageServer(float rawDamage, PlayerHealth attacker = null)
        {
            if (IsServerInitialized && m_settings != null && float.IsFinite(rawDamage))
            {
                if (!IsDestroyed && TryGetComponent(out HoverboardRaider raider))
                    raider.RecordDamageServer(attacker, Mathf.Min(Health, Mathf.Max(0, m_settings.BulletDamage(rawDamage))));
                ApplyDamageServer(m_settings.BulletDamage(rawDamage));
            }
        }

        [Server]
        public void ApplyBatLaunchServer(Vector3 velocity, Vector3 spin)
        {
            if (IsServerInitialized && !IsDestroyed) m_batLaunch.Launch(m_body, velocity, spin);
        }

        private void OnDestroyedChanged(bool previous, bool next, bool asServer)
        {
            if (!next || m_visual == null) return;
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in m_visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_BaseColor", new Color(.18f, .18f, .18f));
                properties.SetColor("_Color", new Color(.18f, .18f, .18f));
                properties.SetColor("_EmissionColor", Color.black);
                renderer.SetPropertyBlock(properties);
            }
        }

        [Server]
        internal void DestroyByFlameCouchServer() => ApplyDamageServer(m_health.Value);

        [Server]
        private void ApplyDamageServer(float damage)
        {
            if (!IsServerInitialized || IsDestroyed || damage <= 0f) return;
            m_health.Value = Mathf.Max(0f, Health - damage);
            if (Health > 0f) return;
            m_destroyed.Value = true;
            if (TryGetComponent(out HoverboardRaider raider)) raider.ReleaseCrewServer();
            m_input = Vector2.zero;
            m_steering.Value = 0f;
            if (Driver != null && Driver.TryGetComponent(out PlayerHoverboardInteractor rider)) rider.ReleaseServer(true);
            if (Driver != null && Driver.TryGetComponent(out ThiefNavigator thief)) thief.ReleaseHoverboardServer();
            m_driver.Value = null;
            var couch = Couch;
            if (couch != null)
            {
                if (!TryGetCouchExit(couch, out Vector3 position, out Quaternion rotation))
                {
                    position = couch.transform.position + Vector3.up * 1.5f;
                    rotation = couch.transform.rotation;
                }
                couch.ReleaseHoverboardServer(position, rotation);
            }
            m_couch.Value = null;
            GetComponent<VehicleDestruction>().DestroyServer(m_settings.Destruction);
        }
    }
}
