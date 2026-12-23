using UnityEngine;
using CouchGuys.Gameplay.Weapons;

namespace CouchGuys.Player
{
    /// <summary>
    /// Converts replicated player state into Animator parameters. Movement is measured
    /// from the transform so the same component animates local players, remote players,
    /// and server-driven debug bots without sending separate animation messages.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(175)]
    public sealed partial class CouchGuyAnimationDriver : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int CarryingHash = Animator.StringToHash("IsCarrying");
        private static readonly int HoldingItemHash = Animator.StringToHash("HoldingItem");
        private static readonly int PointingHash = Animator.StringToHash("Pointing");
        private static readonly int PickupHash = Animator.StringToHash("Pickup");
        private static readonly int DropHash = Animator.StringToHash("Drop");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int EquippedWeaponHash = Animator.StringToHash("EquippedWeapon");
        private static readonly int WeaponShootHash = Animator.StringToHash("WeaponShoot");
        private static readonly int WeaponAimHash = Animator.StringToHash("WeaponAim");
        private static readonly int ReloadProgressHash = Animator.StringToHash("ReloadProgress");

        [Header("References")]
        [SerializeField] private Animator m_animator;
        [SerializeField] private ThirdPersonPlayerController m_playerController;
        [SerializeField] private PlayerCouchCarrier m_couchCarrier;

        [Header("Movement Animation")]
        [SerializeField, Min(0.1f)] private float m_fullMoveSpeed = 3.5f;
        [SerializeField, Min(0f)] private float m_movementDampTime = 0.12f;
        [SerializeField, Min(1f)] private float m_teleportSpeed = 15f;
        [SerializeField, Min(1f)] private float m_maximumAnimatedSpeed = 1.75f;

        private Vector3 m_previousPosition;
        private bool m_wasCarrying;
        private bool m_holdingItem;
        private bool m_pointing;
        private bool m_hasPositionSample;
        private bool m_hasWeaponParameters;
        private bool m_hasWeaponAimParameter;
        private int m_equippedWeapon;
        private float m_weaponAimUntil;
        private PlayerWeaponType m_recoilWeapon;
        [Header("Animation Rig")]
        [SerializeField] private Transform m_rigRoot;
        [SerializeField] private Transform m_torsoBone;
        [SerializeField] private Transform m_headBone;
        [SerializeField] private Transform m_upperArmLeft;
        [SerializeField] private Transform m_lowerArmLeft;
        [SerializeField] private Transform m_upperArmRight;
        [SerializeField] private Transform m_lowerArmRight;
        [SerializeField] private Transform m_weaponHand;
        [SerializeField] private PlayerWeaponController m_weaponController;
        private bool m_wasReloading;
        private int m_reloadWeapon = -1;
        private float m_recoilAmount;
        private float m_recoilRecovery = 12f;
        private float m_recoilRoll;
        private int m_recoilDirection = 1;
        private float m_punchUntil;
        private int m_punchLayer = -1;
        private int m_batLayer = -1;
        private bool m_batEquipped;
        private float m_batSwingUntil;
        private bool m_batWasSwinging;
        private PlayerHealth m_batHealth;
        private bool m_vehicleSeated;
        private bool m_vehicleStanding;
        private bool IsInVehicle => m_vehicleSeated || m_vehicleStanding;
        private bool m_vehicleDriver;
        private Transform m_hoverLeftGrip, m_hoverRightGrip;
        [SerializeField] private Transform m_handLeft, m_handRight;
        private Transform m_turretLeftGrip, m_turretRightGrip;

        public void SetTurretGrips(Transform left, Transform right)
        {
            m_turretLeftGrip = left;
            m_turretRightGrip = right;
        }

        private Transform m_trolleyLeftGrip, m_trolleyRightGrip;
        public void SetTrolleyGrips(Transform left, Transform right) { m_trolleyLeftGrip=left; m_trolleyRightGrip=right; }
        public void SetHoverboardGrips(Transform left, Transform right)
        { m_hoverLeftGrip=left; m_hoverRightGrip=right; }
        private Transform m_weaponSupportGrip;
        public void SetWeaponSupportGrip(Transform grip) => m_weaponSupportGrip = grip;
        public void PresentWeaponCharge(bool charging)
        { if (charging) m_weaponAimUntil = Mathf.Max(m_weaponAimUntil, Time.time + .15f); }

        public Animator Animator => m_animator;
        public float NormalizedMovementSpeed { get; private set; }

        private void Awake()
        {
            m_visualAwake = true;
            if (GetComponent<RobotFaceExpressionController>() == null)
            {
                gameObject.AddComponent<RobotFaceExpressionController>();
            }
            if (GetComponent<RobotHoverVFX>() == null)
            {
                gameObject.AddComponent<RobotHoverVFX>();
            }
            CacheReferences();
        }

        private void OnEnable()
        {
            CacheReferences();
            ResetBodyMotion();
            m_previousPosition = transform.position;
            m_hasPositionSample = true;
            m_wasCarrying = m_couchCarrier != null && (m_couchCarrier.IsCarrying || m_couchCarrier.HoldingTeammate);

            if (m_animator != null)
            {
                CacheWeaponParameterSupport();
                m_animator.SetBool(CarryingHash, m_wasCarrying);
                m_animator.SetBool(HoldingItemHash, m_holdingItem);
                m_animator.SetBool(PointingHash, m_pointing);
            }
        }

        private void Update()
        {
            UpdateReloadLayer();
            UpdateBaseballBatLayer();
            if (m_animator != null && m_punchLayer >= 0)
            {
                m_batHealth ??= GetComponent<PlayerHealth>();
                bool punching = Time.time < m_punchUntil && m_equippedWeapon == 0 && !IsInVehicle && !m_holdingItem &&
                    (m_batHealth == null || m_batHealth.IsAlive && !m_batHealth.IsKnockedDown) &&
                    !(m_couchCarrier != null && m_couchCarrier.HandsBusy);
                if (!punching) m_punchUntil = 0f;
                m_animator.SetLayerWeight(m_punchLayer, Mathf.MoveTowards(m_animator.GetLayerWeight(m_punchLayer),
                    punching ? 1f : 0f, Time.deltaTime * (punching ? 20f : 12f)));
            }
            if (m_animator == null || !m_hasWeaponAimParameter) return;
            bool aiming = m_equippedWeapon > 0 && !IsInVehicle &&
                !(m_couchCarrier != null && m_couchCarrier.HandsBusy) &&
                Time.time < m_weaponAimUntil;
            // Feed before Animator evaluation; all observers use the existing shot
            // callback and replicated movement, with no cosmetic RPC or SyncVar.
            m_animator.SetFloat(WeaponAimHash, aiming ? 1f : 0f,
                aiming ? 0.045f : 0.18f, Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (m_animator == null)
            {
                CacheReferences();
                if (m_animator == null)
                {
                    return;
                }
            }

            UpdateMovementParameters();
            UpdateCarryingParameters();
            if (m_animator.isActiveAndEnabled && Time.deltaTime > 0f)
                ApplyBodyMotion(Time.deltaTime);
            if(m_trolleyLeftGrip!=null && m_trolleyRightGrip!=null)
            {
                ReachGrip(m_upperArmLeft,m_lowerArmLeft,m_handLeft,m_trolleyRightGrip);
                ReachGrip(m_upperArmRight,m_lowerArmRight,m_handRight,m_trolleyLeftGrip);
            }
            else if (m_vehicleSeated && m_hoverLeftGrip != null && m_hoverRightGrip != null)
            {
                // Imported L bones are physically on the character's right side.
                ReachGrip(m_upperArmLeft,m_lowerArmLeft,m_handLeft,m_hoverRightGrip);
                ReachGrip(m_upperArmRight,m_lowerArmRight,m_handRight,m_hoverLeftGrip);
            }
            else if (IsInVehicle)
            {
                ApplyVehicleSeatPose();
                if (m_turretLeftGrip != null && m_turretRightGrip != null)
                {
                    ReachGrip(m_upperArmLeft, m_lowerArmLeft, m_handLeft, m_turretRightGrip);
                    ReachGrip(m_upperArmRight, m_lowerArmRight, m_handRight, m_turretLeftGrip);
                }
            }
            else
            {
                ApplyProceduralRecoil();
                if (m_weaponSupportGrip != null && m_equippedWeapon > 0 &&
                    !(m_couchCarrier != null && m_couchCarrier.HandsBusy))
                    ReachGrip(m_upperArmRight, m_lowerArmRight, m_handRight, m_weaponSupportGrip);
            }
        }

        public void SetVehicleSeated(bool seated, bool driver, bool standing = false)
        {
            if (m_vehicleSeated == seated && m_vehicleDriver == driver && m_vehicleStanding == standing) return;
            m_vehicleSeated = seated;
            m_vehicleStanding = standing;
            m_vehicleDriver = driver;
            m_recoilAmount = 0f;
            m_recoilRoll = 0f;
            m_hasPositionSample = false;
            if (m_animator == null) return;
            m_animator.SetFloat(MoveXHash, 0f);
            m_animator.SetFloat(MoveYHash, 0f);
            m_animator.SetFloat(SpeedHash, 0f);
            m_animator.SetBool(GroundedHash, true);
        }

        /// <summary>Allows weapon/gameplay code to enter and leave the pointing pose.</summary>
        public void SetPointing(bool pointing)
        {
            m_pointing = pointing;
            if (m_animator != null)
            {
                m_animator.SetBool(PointingHash, pointing);
            }
        }

        /// <summary>Uses the generic two-handed holding loop for non-couch objects.</summary>
        public void SetHoldingItem(bool holdingItem)
        {
            m_holdingItem = holdingItem;
            if (m_animator != null)
            {
                m_animator.SetBool(HoldingItemHash, holdingItem);
            }
        }

        /// <summary>Plays the authored hit reaction without affecting gameplay state.</summary>
        public void PlayHitReaction()
        {
            m_hitTime = Time.time;
            GetComponent<PlayerEmoteController>()?.RequestInterrupt();
            m_animator?.SetTrigger(HitHash);
        }

        public void SetEquippedWeapon(int weaponIndex)
        {
            if (m_equippedWeapon != weaponIndex)
            {
                m_weaponAimUntil = 0f;
                m_recoilAmount = 0f;
                m_recoilRoll = 0f;
            }
            m_equippedWeapon = weaponIndex;
            if (m_animator != null && m_hasWeaponParameters)
                m_animator.SetInteger(EquippedWeaponHash, weaponIndex);
        }

        public void SetBaseballBatEquipped(bool equipped)
        {
            m_batEquipped = equipped;
            if (!equipped) { m_batSwingUntil = 0f; m_batWasSwinging = false; }
            if (m_animator == null) return;
            m_batLayer = m_animator.GetLayerIndex("Baseball Bat");
            if (equipped && m_batLayer >= 0)
                m_animator.CrossFadeInFixedTime("Bat_Ready", .12f, m_batLayer, 0f);
        }

        public void PlayBaseballBatSwing(float age)
        {
            if (!m_batEquipped || m_animator == null || m_batLayer < 0) return;
            m_batSwingUntil = Time.time + BaseballBatAssets.SwingDuration - age;
            m_batWasSwinging = true;
            // One frame of blending preserves the anticipation in the short 12-frame clip.
            m_animator.CrossFadeInFixedTime("Bat_Swing", 1f / 60f, m_batLayer, age);
        }

        private void UpdateBaseballBatLayer()
        {
            if (m_animator == null || m_batLayer < 0) return;
            m_batHealth ??= GetComponent<PlayerHealth>();
            bool active = m_batEquipped && !IsInVehicle &&
                (m_batHealth == null || m_batHealth.IsAlive && !m_batHealth.IsKnockedDown) &&
                !(m_couchCarrier != null && m_couchCarrier.HandsBusy);
            if (!active) m_batSwingUntil = 0f;
            if (m_batWasSwinging && Time.time >= m_batSwingUntil)
            {
                m_batWasSwinging = false;
                m_animator.CrossFadeInFixedTime("Bat_Ready", 1f / 30f, m_batLayer, 0f);
            }
            m_animator.SetLayerWeight(m_batLayer, Mathf.MoveTowards(m_animator.GetLayerWeight(m_batLayer),
                active ? 1f : 0f, Time.deltaTime * 12f));
        }

        public void StopPunch() => m_punchUntil = 0f;

        public void PlayPunch(bool right, float age = 0f)
        {
            if (m_animator == null) return;
            m_punchLayer = m_animator.GetLayerIndex("Punches");
            if (m_punchLayer < 0) return;
            float duration = right ? PlayerWeaponController.CrossDuration : PlayerWeaponController.JabDuration;
            m_punchUntil = Time.time + Mathf.Max(0f, duration - age);
            m_animator.CrossFadeInFixedTime(right ? "Punch_Right" : "Punch_Left", 0.035f, m_punchLayer, age);
        }

        public void PlayWeaponShot(PlayerWeaponType weapon)
        {
            GetComponent<PlayerEmoteController>()?.RequestInterrupt();
            m_recoilWeapon = weapon;
            m_weaponAimUntil = Time.time + (weapon == PlayerWeaponType.Shotgun ? 0.55f :
                weapon == PlayerWeaponType.AssaultRifle ? 0.22f : 0.34f);
            if (m_animator != null && m_hasWeaponParameters)
                m_animator.SetInteger(EquippedWeaponHash, weapon == PlayerWeaponType.RocketLauncher ? 3 : (int)weapon + 1);

            float impulse;
            float maximum;
            switch (weapon)
            {
                case PlayerWeaponType.AssaultRifle:
                    impulse = 0.38f;
                    maximum = 1.05f;
                    m_recoilRecovery = 8.5f;
                    break;
                case PlayerWeaponType.Shotgun:
                case PlayerWeaponType.RocketLauncher:
                    impulse = 1.7f;
                    maximum = 1.7f;
                    m_recoilRecovery = 4.8f;
                    break;
                default:
                    impulse = 1f;
                    maximum = 1f;
                    m_recoilRecovery = 11.5f;
                    break;
            }

            m_recoilAmount = Mathf.Min(maximum, m_recoilAmount + impulse);
            m_recoilDirection = -m_recoilDirection;
            m_recoilRoll = m_recoilDirection * (weapon == PlayerWeaponType.Shotgun ? 1f : 0.45f);
        }

        private float m_observedFallSpeed, m_observedTakeoffUntil;

        private void UpdateMovementParameters()
        {
            Vector3 currentPosition = transform.position;
            float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);
            if (IsInVehicle)
            {
                m_observedFallSpeed = 0f;
                m_motionVelocity = Vector3.zero;
                m_previousPosition = currentPosition;
                m_hasPositionSample = true;
                NormalizedMovementSpeed = 0f;
                m_animator.SetFloat(MoveXHash, 0f);
                m_animator.SetFloat(MoveYHash, 0f);
                m_animator.SetFloat(SpeedHash, 0f);
                m_animator.SetBool(GroundedHash, true);
                return;
            }
            Vector3 worldVelocity = m_hasPositionSample
                ? (currentPosition - m_previousPosition) / deltaTime
                : Vector3.zero;
            m_previousPosition = currentPosition;
            m_hasPositionSample = true;

            if (worldVelocity.magnitude >= m_teleportSpeed)
            {
                worldVelocity = Vector3.zero;
                m_fastVelocity = m_slowVelocity = Vector3.zero;
            }
            // The airborne animator suppresses locomotion when held. Keep the real
            // horizontal velocity for the dangling arms and torso.
            m_motionVelocity = Vector3.ProjectOnPlane(worldVelocity, Vector3.up);

            bool isGrounded = m_playerController == null || !m_playerController.enabled
                ? Mathf.Abs(worldVelocity.y) < 0.15f
                : m_playerController.IsGrounded;
            if (m_couchCarrier != null && m_couchCarrier.HeldByTeammate)
            {
                isGrounded = false;
                worldVelocity = Vector3.zero;
            }
            // Remote motors are disabled. Infer the two visual beats from the same
            // replicated movement as the animator without sending jump RPCs.
            if (m_playerController != null && !m_playerController.enabled && m_batHealth != null &&
                m_batHealth.IsAlive && !m_batHealth.IsKnockedDown)
            {
                if (worldVelocity.y > 5f && Time.time >= m_observedTakeoffUntil)
                    m_batHealth.StretchOnTakeoff();
                if (worldVelocity.y > 1f) m_observedTakeoffUntil = Time.time + .25f;
                if (isGrounded && m_observedFallSpeed > 3f)
                    m_batHealth.SquashOnLanding(m_observedFallSpeed);
                m_observedFallSpeed = isGrounded || worldVelocity.y > 0f ? 0f :
                    Mathf.Max(m_observedFallSpeed, -worldVelocity.y);
            }
            else m_observedFallSpeed = 0f;
            worldVelocity = Vector3.ProjectOnPlane(worldVelocity, Vector3.up);

            Vector3 localVelocity = transform.InverseTransformDirection(worldVelocity);
            Vector2 normalizedMovement = Vector2.ClampMagnitude(
                new Vector2(localVelocity.x, localVelocity.z) / m_fullMoveSpeed,
                m_maximumAnimatedSpeed);
            NormalizedMovementSpeed = normalizedMovement.magnitude;

            m_animator.SetFloat(
                MoveXHash,
                normalizedMovement.x,
                m_movementDampTime,
                deltaTime);
            m_animator.SetFloat(
                MoveYHash,
                normalizedMovement.y,
                m_movementDampTime,
                deltaTime);
            m_animator.SetFloat(
                SpeedHash,
                normalizedMovement.magnitude,
                m_movementDampTime,
                deltaTime);
            m_animator.SetBool(GroundedHash, isGrounded);
        }

        private void UpdateCarryingParameters()
        {
            bool isCarrying = m_couchCarrier != null && (m_couchCarrier.IsCarrying || m_couchCarrier.HoldingTeammate);
            m_animator.SetBool(CarryingHash, isCarrying);

            if (isCarrying == m_wasCarrying)
            {
                return;
            }

            m_animator.ResetTrigger(isCarrying ? DropHash : PickupHash);
            m_animator.SetTrigger(isCarrying ? PickupHash : DropHash);
            m_wasCarrying = isCarrying;
        }

        private void CacheReferences()
        {
            m_playerController ??= GetComponent<ThirdPersonPlayerController>();
            m_batHealth ??= GetComponent<PlayerHealth>();
            m_couchCarrier ??= GetComponent<PlayerCouchCarrier>();
            m_animator ??= GetComponentInChildren<Animator>(true);
            m_weaponController ??= GetComponent<PlayerWeaponController>();
            if (m_animator != null)
            {
                // Mesh objects share these names with the bones. Recoil must act
                // on the animated skeleton, not accumulate on static mesh pivots.
                Transform skeleton = m_rigRoot ?? FindDescendant(m_animator.transform, "CouchGuy_Rig") ?? m_animator.transform;
                m_torsoBone ??= FindDescendant(skeleton, "Torso");
                m_headBone ??= FindDescendant(skeleton, "Head");
                m_upperArmLeft ??= FindDescendant(skeleton, "UpperArm_L");
                m_lowerArmLeft ??= FindDescendant(skeleton, "LowerArm_L");
                m_upperArmRight ??= FindDescendant(skeleton, "UpperArm_R");
                m_lowerArmRight ??= FindDescendant(skeleton, "LowerArm_R");
                m_handLeft ??= FindDescendant(skeleton, "Hand_L");
                m_handRight ??= FindDescendant(skeleton, "Hand_R");
                // Imported FBX Hand_L is on the player's physical right side.
                m_weaponHand ??= m_handLeft;
            }
        }

        private void UpdateReloadLayer()
        {
            if (m_animator == null || m_weaponController == null) return;
            int layer = m_animator.GetLayerIndex("Reloads");
            if (layer < 0) return;
            bool reloading = m_weaponController.IsReloading && !IsInVehicle &&
                !(m_couchCarrier != null && m_couchCarrier.HandsBusy);
            m_animator.SetFloat(ReloadProgressHash, m_weaponController.ReloadProgress);
            int weapon = (int)m_weaponController.EquippedWeapon;
            if (reloading && (!m_wasReloading || m_reloadWeapon != weapon))
            {
                string state = weapon == 0 ? "Pistol_Reload" : weapon == 1 ? "AssaultRifle_Reload" : "Shotgun_Reload";
                m_animator.CrossFadeInFixedTime(state, .08f, layer, 0f);
                m_reloadWeapon = weapon;
            }
            m_wasReloading = reloading;
            m_animator.SetLayerWeight(layer, Mathf.MoveTowards(m_animator.GetLayerWeight(layer),
                reloading ? 1f : 0f, Time.deltaTime * 12f));
        }

        private void ApplyProceduralRecoil()
        {
            if (m_recoilAmount <= 0.0001f || (m_couchCarrier != null && m_couchCarrier.HandsBusy))
            {
                m_recoilAmount = 0f;
                return;
            }

            float recoil = m_recoilAmount;
            ApplyAdditiveRotation(m_torsoBone, new Vector3(7.5f * recoil, 0f, 2.2f * m_recoilRoll * recoil));
            ApplyAdditiveRotation(m_headBone, new Vector3(-5.2f * recoil, 0f, -1.7f * m_recoilRoll * recoil));
            ApplyAdditiveRotation(m_upperArmLeft, new Vector3(10.5f * recoil, 0f, -1.8f * m_recoilRoll * recoil));
            ApplyAdditiveRotation(m_lowerArmLeft, new Vector3(6.5f * recoil, 0f, 0f));
            ApplyAdditiveRotation(m_upperArmRight, new Vector3(7.2f * recoil, 0f, 1.2f * m_recoilRoll * recoil));
            ApplyAdditiveRotation(m_lowerArmRight, new Vector3(4.5f * recoil, 0f, 0f));

            // Keep the existing per-weapon visual impulses and pistol wrist flick.
            // Backward shotgun travel already lives on the weapon's restored local
            // pose. Never translate the torso here: constant imported position
            // channels can be optimised out, allowing additive offsets to accumulate.
            if (m_weaponHand != null)
            {
                float kick = m_recoilWeapon == PlayerWeaponType.Pistol ? 11f :
                    m_recoilWeapon == PlayerWeaponType.AssaultRifle ? 2.5f : 4f;
                m_weaponHand.rotation = Quaternion.AngleAxis(-kick * recoil, transform.right) *
                    m_weaponHand.rotation;
            }
            m_recoilAmount = Mathf.MoveTowards(m_recoilAmount, 0f, m_recoilRecovery * Time.deltaTime);
            m_recoilRoll = Mathf.MoveTowards(m_recoilRoll, 0f, m_recoilRecovery * 0.75f * Time.deltaTime);
        }

        private void ApplyVehicleSeatPose()
        {
            if (m_vehicleDriver)
            {
                ApplyAdditiveRotation(m_upperArmLeft, new Vector3(22f, -12f, -18f));
                ApplyAdditiveRotation(m_lowerArmLeft, new Vector3(-48f, 0f, 0f));
                ApplyAdditiveRotation(m_upperArmRight, new Vector3(22f, 12f, 18f));
                ApplyAdditiveRotation(m_lowerArmRight, new Vector3(-48f, 0f, 0f));
            }
            else
            {
                ApplyAdditiveRotation(m_upperArmLeft, new Vector3(8f, -4f, -7f));
                ApplyAdditiveRotation(m_lowerArmLeft, new Vector3(-18f, 0f, 0f));
                ApplyAdditiveRotation(m_upperArmRight, new Vector3(8f, 4f, 7f));
                ApplyAdditiveRotation(m_lowerArmRight, new Vector3(-18f, 0f, 0f));
            }
        }

        private void ReachGrip(Transform upper, Transform lower, Transform hand, Transform grip)
        {
            if (upper==null || lower==null || hand==null || grip==null) return;
            Vector3 direction=grip.position-upper.position;
            float a=Vector3.Distance(upper.position,lower.position), b=Vector3.Distance(lower.position,hand.position);
            if(a<.001f || b<.001f || direction.sqrMagnitude<.001f)return;
            float d=Mathf.Clamp(direction.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 forward=direction.normalized;
            Vector3 bend=Vector3.ProjectOnPlane(-transform.up,forward).normalized;
            float along=(a*a+d*d-b*b)/(2*d);
            Vector3 elbow=upper.position+forward*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,grip.position-lower.position)*lower.rotation;
            hand.rotation=grip.rotation;
        }

        private static void ApplyAdditiveRotation(Transform bone, Vector3 euler)
        {
            if (bone != null)
                bone.localRotation *= Quaternion.Euler(euler);
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        private void CacheWeaponParameterSupport()
        {
            m_hasWeaponParameters = false;
            m_hasWeaponAimParameter = false;
            if (m_animator == null) return;
            bool hasEquipped = false;
            bool hasShoot = false;
            foreach (AnimatorControllerParameter parameter in m_animator.parameters)
            {
                hasEquipped |= parameter.nameHash == EquippedWeaponHash;
                hasShoot |= parameter.nameHash == WeaponShootHash;
                m_hasWeaponAimParameter |= parameter.nameHash == WeaponAimHash;
            }
            m_hasWeaponParameters = hasEquipped && hasShoot;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            m_fullMoveSpeed = Mathf.Max(0.1f, m_fullMoveSpeed);
            m_movementDampTime = Mathf.Max(0f, m_movementDampTime);
            m_teleportSpeed = Mathf.Max(1f, m_teleportSpeed);
            m_maximumAnimatedSpeed = Mathf.Max(1f, m_maximumAnimatedSpeed);
            CacheReferences();
        }
#endif
    }
}
