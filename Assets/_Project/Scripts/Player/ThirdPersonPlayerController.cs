using CouchGuys.Input;
using CouchGuys.Gameplay.Couch;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>
    /// Converts player intent into camera-relative CharacterController movement.
    /// The class contains no device polling so authority can be replaced for networking later.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    [DisallowMultipleComponent]
    public sealed partial class ThirdPersonPlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader m_input;
        [SerializeField] private Transform m_cameraTransform;
        [SerializeField] private PlayerStamina m_stamina;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float m_walkSpeed = 3.5f;
        [SerializeField, Min(0f)] private float m_runSpeed = 6f;
        [SerializeField, Min(0f)] private float m_speedChangeRate = 12f;

        [Header("Rotation")]
        [Tooltip("Maximum horizontal turning speed in degrees per second.")]
        [SerializeField, Min(0f)] private float m_rotationSpeed = 720f;
        [Tooltip("Time taken to smooth the player toward the camera-facing direction.")]
        [SerializeField, Min(0.01f)] private float m_rotationSmoothTime = 0.1f;

        [Header("Uphill Movement")]
        [Tooltip("Inclines at or below this angle do not slow the player.")]
        [SerializeField, Range(0f, 89f)] private float m_minimumUphillSlopeAngle = 4f;
        [Tooltip("Inclines at or above this angle receive the full uphill slowdown.")]
        [SerializeField, Range(0f, 89f)] private float m_maximumUphillSlopeAngle = 40f;
        [Tooltip("The maximum portion of speed removed while moving directly uphill.")]
        [SerializeField, Range(0f, 0.95f)] private float m_uphillSlowdownStrength = 0.45f;

        [Header("Jumping And Gravity")]
        [SerializeField, Min(0f)] private float m_jumpHeight = 1.2f;
        [SerializeField] private float m_gravity = -25f;
        [SerializeField, Min(0f)] private float m_groundedForce = 2f;
        [SerializeField, Min(0f)] private float m_terminalVelocity = 50f;

        [Header("Jump Audio")]
        [SerializeField] private AudioSource m_jumpAudioSource;
        [SerializeField] private AudioClip m_jumpClip;
        [SerializeField, Range(0f, 1f)] private float m_jumpVolume = 1f;
        [SerializeField, Range(0f, 0.5f)] private float m_jumpPitchVariation = 0.15f;

        [Header("External Impacts")]
        [SerializeField, Min(0f)] private float m_knockbackDamping = 8f;

        private const float CouchBounceHeight = 2.7f;
        private const float MinimumCouchLandingSpeed = 1.5f;
        private const float CouchBounceCooldown = 0.22f;
        private const float MaximumBounceUpwardSpeed = 13f;

        private Gameplay.Weapons.PlayerWeaponController m_jetpackInventory;
        private bool m_jetpackWasFlying;
        private CharacterController m_characterController;
        private PlayerSpeedBoost m_speedBoost;
        private float BoostSpeed => m_speedBoost != null ? m_speedBoost.SpeedMultiplier : 1f;
        private float BoostJump => m_speedBoost != null ? m_speedBoost.JumpHeightMultiplier : 1f;
        private float m_currentSpeed;
        private float m_verticalVelocity;
        private float m_rotationVelocity;
        private float m_externalSpeedMultiplier = 1f;
        private Transform m_resistanceAnchor;
        private Transform m_facingTarget;
        private float m_minimumResistanceDistance;
        private float m_comfortableResistanceDistance;
        private float m_maximumResistanceDistance;
        private float m_inwardResistanceSpeedMultiplier = 1f;
        private Vector3 m_resistanceOutwardDirection;
        // CharacterController supplies this through its normal collision callback;
        // retaining it avoids an additional ground raycast every frame.
        private Vector3 m_groundNormal = Vector3.zero;
        private Vector3 m_externalVelocity;
        private float m_vehicleImpactUntil;
        private bool m_movementLocked;
        private bool m_externalControlPaused;
        private bool m_externalRotationLocked;
        private float m_nextCouchBounceTime;
        private float m_nextPillowBounceTime;
        private double m_nextFountainLaunchTime;
        private bool m_fountainTakeoffPending;

        // Upward travel along an incline can omit CharacterController's Below flag
        // even while its lower capsule remains in contact with the ground.
        public bool IsGrounded => m_characterController != null &&
            (m_characterController.isGrounded || (m_verticalVelocity <= 0f && m_groundNormal.y > 0f));
        public Vector3 MovementIntent { get; private set; }
        public bool MovementLocked => m_movementLocked;
        public bool ExternalControlPaused => m_externalControlPaused;
        public bool IsSprinting { get; private set; }
        public float WalkSpeed { get => m_walkSpeed; set => m_walkSpeed = Mathf.Clamp(value, 0f, 30f); }
        public float RunSpeed { get => m_runSpeed; set => m_runSpeed = Mathf.Clamp(value, 0f, 50f); }
        public float JumpHeight { get => m_jumpHeight; set => m_jumpHeight = Mathf.Clamp(value, 0f, 15f); }
        public float Gravity => m_gravity;
        public float VerticalSpeed => m_verticalVelocity;

        internal bool TryLaunchFromFountain(float height, float cooldown)
        {
            if (!isActiveAndEnabled || m_externalControlPaused || m_movementLocked ||
                m_gravity >= 0f || Time.timeAsDouble < m_nextFountainLaunchTime)
                return false;

            if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
            m_grappleFlightUntil = 0f;
            m_nextFountainLaunchTime = Time.timeAsDouble + cooldown;
            m_fountainTakeoffPending = true;
            ApplyVerticalBounce(height);
            return true;
        }

        private void ApplyVerticalBounce(float height)
        {
            m_verticalVelocity = Mathf.Sqrt(2f * -m_gravity * height);
            m_externalVelocity.y = 0f;
        }

        public void SetMovementLocked(bool locked)
        {
            m_movementLocked = locked;
            m_currentSpeed = 0f;
            MovementIntent = Vector3.zero;
        }

        public void SetExternalControlPaused(bool paused)
        {
            if (paused) ClearSledPlatform();
            m_externalControlPaused = paused;
            m_groundNormal = Vector3.zero;
            m_currentSpeed = 0f;
            m_verticalVelocity = 0f;
            MovementIntent = Vector3.zero;
        }

        public void ApplyExternalImpulse(Vector3 impulse, bool vehicleImpact = false)
        {
            if (vehicleImpact)
            {
                // A vehicle establishes a new travel direction; old impulses and
                // opposing input must not cancel it during the initial impact.
                m_externalVelocity = impulse;
                m_currentSpeed = 0f;
                m_vehicleImpactUntil = Time.time + 0.25f;
            }
            else m_externalVelocity += impulse;
        }

        internal void ApplyGrapplePull(Vector3 direction, float acceleration, float speed, float deltaTime)
        {
            float increase = Mathf.Min(acceleration * deltaTime,
                Mathf.Max(0f, speed - Vector3.Dot(m_externalVelocity, direction)));
            m_externalVelocity += direction * increase;
        }

        private float m_grappleFlightUntil;
        private float m_grappleFlightDrag;
        private float m_grappleFlightGravity = 1f;

        private bool m_worldGrappleActive;
        private Vector3 m_worldGrapplePoint;
        private float m_worldRopeLength;
        private float m_worldGrappleRefreshedAt;
        private Gameplay.Weapons.GrappleGunSettings m_worldGrappleSettings;

        internal void SetWorldGrapple(bool active, Vector3 point, Gameplay.Weapons.GrappleGunSettings settings)
        {
            active &= settings != null && !m_movementLocked && !m_externalControlPaused;
            if (active && !m_worldGrappleActive)
            {
                m_worldRopeLength = Vector3.Distance(transform.position, point);
                m_externalVelocity += MovementIntent.normalized * m_currentSpeed;
                Vector3 launchDirection = (point - transform.position).normalized;
                Vector3 velocity = m_externalVelocity + Vector3.up * m_verticalVelocity;
                float launchSpeed = Mathf.Min(settings.PlayerLaunchSpeed, settings.PlayerMaximumSpeed);
                velocity += launchDirection * Mathf.Max(0f, launchSpeed - Vector3.Dot(velocity, launchDirection));
                m_externalVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
                m_verticalVelocity = velocity.y;
                m_currentSpeed = 0f;
            }
            else if (!active && m_worldGrappleActive)
            {
                m_externalVelocity *= m_worldGrappleSettings.ReleaseMomentum;
                m_verticalVelocity *= m_worldGrappleSettings.ReleaseMomentum;
                m_grappleFlightUntil = Time.time + m_worldGrappleSettings.MomentumDuration;
                m_grappleFlightDrag = m_worldGrappleSettings.AirDrag;
                m_grappleFlightGravity = m_worldGrappleSettings.GravityMultiplier;
            }
            m_worldGrappleActive = active;
            if (active) m_worldGrappleRefreshedAt = Time.time;
            m_worldGrapplePoint = point;
            if (settings != null) m_worldGrappleSettings = settings;
        }

        private void UpdateWorldGrapple()
        {
            Vector3 offset = m_worldGrapplePoint - transform.position;
            float distance = offset.magnitude;
            if (m_movementLocked || m_externalControlPaused || Time.time > m_worldGrappleRefreshedAt + .15f ||
                distance <= m_worldGrappleSettings.ArrivalDistance ||
                distance > m_worldGrappleSettings.BreakDistance)
            {
                SetWorldGrapple(false, default, null);
                return;
            }
            Vector3 direction = offset / distance;
            Vector3 velocity = m_externalVelocity + Vector3.up * m_verticalVelocity;
            Vector3 steering = CalculateCameraRelativeDirection(Vector2.ClampMagnitude(m_input.Move, 1f));
            velocity = CalculateWorldGrappleVelocity(velocity, direction, steering,
                distance >= m_worldRopeLength - 0.1f, m_worldGrappleSettings, Time.deltaTime);
            m_worldRopeLength = Mathf.Min(m_worldRopeLength, distance);
            m_externalVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
            m_verticalVelocity = velocity.y;
        }

        internal static Vector3 CalculateWorldGrappleVelocity(Vector3 velocity, Vector3 direction,
            Vector3 steering, bool taut, Gameplay.Weapons.GrappleGunSettings settings, float deltaTime)
        {
            float speedLimit = Mathf.Max(velocity.magnitude, settings.PlayerMaximumSpeed);
            // Tension removes outward radial velocity, leaving the tangential swing intact.
            if (taut) velocity -= direction * Mathf.Min(0f, Vector3.Dot(velocity, direction));
            Vector3 tangent = Vector3.ProjectOnPlane(velocity, direction);
            velocity -= tangent * (1f - Mathf.Exp(-settings.TrajectoryCorrection * deltaTime));
            velocity += (direction * settings.PlayerPullAcceleration +
                Vector3.ProjectOnPlane(steering, direction) * settings.SwingStrength) * deltaTime;
            return Vector3.ClampMagnitude(velocity, speedLimit);
        }

        internal void ApplyEnemyGrappleThrow(Vector3 velocity, float duration, float drag)
        {
            m_externalVelocity = Vector3.zero;
            m_verticalVelocity = 0f;
            m_currentSpeed = 0f;
            ApplyGrappleFlick(velocity, velocity.magnitude, duration, drag, 1f);
        }

        internal void ApplyBatLaunch(Vector3 velocity)
        {
            ApplyEnemyGrappleThrow(velocity, 1.25f, 2f);
            // Reuse the vehicle impact input lock while retaining gravity and collision movement.
            m_vehicleImpactUntil = Mathf.Max(m_vehicleImpactUntil, Time.time + .5f);
        }

        internal void ApplyGrappleFlick(Vector3 impulse, float maximumSpeed, float duration, float drag, float gravity)
        {
            // Put upward momentum in the motor's gravity-integrated velocity,
            // rather than letting impact damping erase it during takeoff.
            Vector3 velocity = m_externalVelocity + MovementIntent.normalized * m_currentSpeed +
                Vector3.up * Mathf.Max(0f, m_verticalVelocity);
            velocity = Vector3.ClampMagnitude(velocity + impulse, maximumSpeed);
            m_externalVelocity = Vector3.ProjectOnPlane(velocity, Vector3.up);
            m_verticalVelocity = velocity.y;
            m_grappleFlightUntil = Time.time + duration;
            m_grappleFlightDrag = drag;
            m_grappleFlightGravity = gravity;
            m_currentSpeed = 0f;
        }

        /// <summary>
        /// Applies a gameplay speed modifier without coupling movement to the carrying system.
        /// </summary>
        public void SetExternalSpeedMultiplier(float multiplier)
        {
            m_externalSpeedMultiplier = Mathf.Max(0f, multiplier);
        }

        /// <summary>
        /// Keeps movement within a horizontal band around an external anchor.
        /// </summary>
        public void SetExternalMovementResistance(
            Transform anchor,
            Vector3 outwardDirection,
            float minimumDistance,
            float comfortableDistance,
            float maximumDistance,
            float inwardSpeedMultiplier)
        {
            m_resistanceAnchor = anchor;
            Vector3 horizontalOutward = Vector3.ProjectOnPlane(outwardDirection, Vector3.up);
            if (horizontalOutward.sqrMagnitude < 0.0001f && anchor != null)
            {
                horizontalOutward = Vector3.ProjectOnPlane(
                    transform.position - anchor.position,
                    Vector3.up);
            }
            m_resistanceOutwardDirection = horizontalOutward.sqrMagnitude > 0.0001f
                ? horizontalOutward.normalized
                : transform.forward;
            m_maximumResistanceDistance = Mathf.Max(0f, maximumDistance);
            m_minimumResistanceDistance = Mathf.Clamp(
                minimumDistance,
                0f,
                m_maximumResistanceDistance);
            m_comfortableResistanceDistance = Mathf.Clamp(
                comfortableDistance,
                m_minimumResistanceDistance,
                m_maximumResistanceDistance);
            m_inwardResistanceSpeedMultiplier = Mathf.Clamp01(inwardSpeedMultiplier);
        }

        public void ClearExternalMovementResistance()
        {
            m_resistanceAnchor = null;
        }

        public void SetExternalFacingTarget(Transform target)
        {
            m_facingTarget = target;
        }

        public void ClearExternalFacingTarget()
        {
            m_facingTarget = null;
        }

        public void SetExternalRotationLocked(bool locked)
        {
            if (m_externalRotationLocked == locked)
            {
                return;
            }

            m_externalRotationLocked = locked;
            m_rotationVelocity = 0f;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            ClearSledPlatform();
            GetComponent<CouchGuys.Feedback.PlayerGameFeel>()?.ResetTraversal();
            if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
            bool wasEnabled = m_characterController != null && m_characterController.enabled;
            if (wasEnabled)
            {
                m_characterController.enabled = false;
            }

            transform.SetPositionAndRotation(position, rotation);
            m_groundNormal = Vector3.zero;
            m_verticalVelocity = 0f;
            m_externalVelocity = Vector3.zero;
            m_grappleFlightUntil = 0f;
            m_currentSpeed = 0f;
            MovementIntent = Vector3.zero;

            if (wasEnabled)
            {
                m_characterController.enabled = true;
            }
        }

        private PlayerCouchCarrier m_teammateCarrier;
        private bool m_wasHeld;
        private PlayerShoppingTrolleyInteractor m_trolleyInteractor;
        private PlayerHoverboardInteractor m_hoverboardInteractor;
        private Vector3 m_hoverboardDisplacement;
        private void Awake()
        {
            m_teammateCarrier = GetComponent<PlayerCouchCarrier>();
            m_trolleyInteractor=GetComponent<PlayerShoppingTrolleyInteractor>();
            m_hoverboardInteractor=GetComponent<PlayerHoverboardInteractor>();
            m_characterController = GetComponent<CharacterController>();
            m_speedBoost = GetComponent<PlayerSpeedBoost>();
            m_jetpackInventory = GetComponent<Gameplay.Weapons.PlayerWeaponController>();

            if (m_input == null)
            {
                m_input = GetComponent<PlayerInputReader>();
            }

            m_stamina ??= GetComponent<PlayerStamina>();
        }

        private void Update()
        {
            if (m_externalControlPaused)
            {
                m_catapultPending = false;
                if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
                return;
            }
            if (m_teammateCarrier != null && m_teammateCarrier.HeldByTeammate)
            {
                if (!m_wasHeld)
                {
                    ClearSledPlatform();
                    if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
                    MovementIntent = Vector3.zero;
                    m_currentSpeed = m_verticalVelocity = 0f;
                    m_externalVelocity = Vector3.zero;
                    m_grappleFlightUntil = 0f;
                }
                m_wasHeld = true;
                m_teammateCarrier.MoveHeldTeammate();
                return;
            }
            m_wasHeld = false;
            if (WaitForCatapultTakeoff()) return;
            if (m_input.AimingCouch && !CatapultInFlight)
            {
                MovementIntent = Vector3.zero;
                m_currentSpeed = 0f;
                m_verticalVelocity = 0f;
                m_externalVelocity = Vector3.zero;
                IsSprinting = false;
                transform.rotation = Quaternion.Euler(0f, m_input.CouchHeading, 0f);
                return;
            }
            UpdateVerticalMovement();
            m_hoverboardDisplacement = m_hoverboardInteractor != null
                ? m_hoverboardInteractor.ConsumeDeckDisplacement(m_verticalVelocity > 0f) : Vector3.zero;
            if (m_worldGrappleActive) UpdateWorldGrapple();
            if (m_movementLocked || Time.time < m_vehicleImpactUntil)
            {
                UpdateLockedMovement();
            }
            else
            {
                UpdateHorizontalMovement();
            }

            m_externalVelocity = Vector3.MoveTowards(
                m_externalVelocity,
                Vector3.zero,
                (CatapultInFlight || m_worldGrappleActive ? 0f : Time.time < m_grappleFlightUntil ? m_grappleFlightDrag : m_knockbackDamping) * Time.deltaTime);
        }

        private void UpdateVerticalMovement()
        {
            if (!CatapultInFlight && Gameplay.Weapons.BalloonLiftEffect.TryGetRiseSpeed(this, out float balloonRiseSpeed))
            {
                if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
                m_verticalVelocity = balloonRiseSpeed;
                m_externalVelocity.y = 0f;
                m_grappleFlightUntil = 0f;
                m_fountainTakeoffPending = false;
                return;
            }
            if (!m_movementLocked && !IsGrounded && m_input.JumpPressedThisFrame)
                m_jetpackInventory?.TryToggleJetpackInAir();
            bool flying = !CatapultInFlight && m_jetpackInventory != null && m_jetpackInventory.JetpackActive &&
                m_jetpackInventory.CanFlyWithJetpack;
            if (flying)
            {
                if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
                m_grappleFlightUntil = 0f;
                m_verticalVelocity = m_jetpackInventory.JetpackRiseSpeed;
                m_externalVelocity.y = 0f;
                m_fountainTakeoffPending = false;
                m_jetpackWasFlying = true;
                return;
            }
            if (m_jetpackWasFlying)
            {
                m_verticalVelocity = Mathf.Min(0f, m_verticalVelocity);
                m_jetpackWasFlying = false;
            }
            if (IsGrounded && m_verticalVelocity < 0f)
            {
                m_verticalVelocity = -m_groundedForce;
                m_grappleFlightUntil = 0f;
            }

            if (!m_fountainTakeoffPending && !m_movementLocked && IsGrounded && m_input.JumpPressedThisFrame)
            {
                m_verticalVelocity = Mathf.Sqrt(m_jumpHeight * BoostJump * -2f * m_gravity);
                GetComponent<CouchGuys.Feedback.PlayerGameFeel>()?.Takeoff();
                if (m_jumpAudioSource != null && m_jumpClip != null)
                {
                    float variation = Mathf.Clamp(m_jumpPitchVariation, 0f, 0.5f);
                    m_jumpAudioSource.pitch = Random.Range(1f - variation, 1f + variation);
                    m_jumpAudioSource.PlayOneShot(m_jumpClip, m_jumpVolume);
                }
            }

            m_fountainTakeoffPending = false;
            if (m_verticalVelocity > -m_terminalVelocity)
            {
                m_verticalVelocity += m_gravity * (Time.time < m_grappleFlightUntil ? m_grappleFlightGravity : 1f) * Time.deltaTime;
            }
        }

        private void UpdateHorizontalMovement()
        {
            if (CatapultInFlight)
            {
                MovementIntent = Vector3.zero;
                MoveWithExitRestriction((m_externalVelocity + Vector3.up*m_verticalVelocity)*Time.deltaTime);
                return;
            }
            Vector2 moveInput = Vector2.ClampMagnitude(m_input.Move, 1f);
            float inputMagnitude = moveInput.magnitude;
            IsSprinting = inputMagnitude > 0.05f && m_input.SprintHeld &&
                (m_stamina == null || m_stamina.CanSprint);
            float topSpeed = IsSprinting ? m_runSpeed : m_walkSpeed;
            Vector3 intendedMoveDirection = CalculateCameraRelativeDirection(moveInput);
            float uphillMultiplier = CalculateUphillSpeedMultiplier(intendedMoveDirection);
            bool jetpackFlying = m_jetpackInventory != null && m_jetpackInventory.JetpackActive &&
                m_jetpackInventory.CanFlyWithJetpack;
            // Powered flight has its own speed, including its configured carrying penalty.
            // Ground movement and sprint modifiers resume as soon as thrust stops.
            float targetSpeed = jetpackFlying
                ? m_jetpackInventory.JetpackHorizontalSpeed * inputMagnitude * BoostSpeed
                : topSpeed * inputMagnitude * m_externalSpeedMultiplier * uphillMultiplier * BoostSpeed;
            if (m_worldGrappleActive) targetSpeed = 0f;
            m_currentSpeed = Mathf.MoveTowards(m_currentSpeed, targetSpeed, m_speedChangeRate * Time.deltaTime);

            Vector3 moveDirection = intendedMoveDirection;
            Vector3 carryingMovementIntent = intendedMoveDirection;
            if (m_resistanceAnchor != null)
            {
                moveDirection = ApplyDirectionalResistance(
                    moveDirection,
                    transform.position + m_hoverboardDisplacement,
                    m_resistanceAnchor.position,
                    m_resistanceOutwardDirection,
                    m_minimumResistanceDistance,
                    m_comfortableResistanceDistance,
                    m_maximumResistanceDistance,
                    m_inwardResistanceSpeedMultiplier,
                    out carryingMovementIntent);
            }

            // Attachment resistance constrains only the Player's locomotion around
            // the grip point. The couch must receive the original world-space intent;
            // otherwise pushing inward is weakened and pulling at maximum separation
            // can lose all translational input purely because of grab geometry.
            MovementIntent = carryingMovementIntent * inputMagnitude;
            // Facing is independent from locomotion so backward and lateral input
            // backpedals/strafes instead of turning the player away from their aim.
            // External interactions may lock rotation while retaining free movement.
            if (!m_externalRotationLocked)
            {
                Vector3 facingDirection = CalculateFacingDirection();
                if (facingDirection.sqrMagnitude > 0.001f)
                {
                    float targetAngle = Mathf.Atan2(facingDirection.x, facingDirection.z) * Mathf.Rad2Deg;
                    float smoothedAngle = Mathf.SmoothDampAngle(
                        transform.eulerAngles.y,
                        targetAngle,
                        ref m_rotationVelocity,
                        m_rotationSmoothTime,
                        m_rotationSpeed,
                        Time.deltaTime);

                    transform.rotation = Quaternion.Euler(0f, smoothedAngle, 0f);
                }
            }

            Vector3 velocity = moveDirection * m_currentSpeed;
            if (IsGrounded && m_verticalVelocity <= 0f && m_groundNormal.y > 0f)
            {
                // Follow the contacted surface at walking speed. Horizontal-only
                // motion loses almost all progress against a very steep incline.
                Vector3 normal = m_groundNormal.normalized;
                velocity = CalculateGroundVelocity(moveDirection, normal, m_currentSpeed);
                // Press into the surface without adding a downhill gravity component.
                velocity -= normal * m_groundedForce;
            }
            else
            {
                velocity.y = m_verticalVelocity;
            }
            Vector3 displacement = (velocity + m_externalVelocity) * Time.deltaTime;
            Vector3 attachmentCorrection = m_resistanceAnchor != null
                ? CalculateAttachmentCorrection(
                    transform.position + m_hoverboardDisplacement + displacement,
                    m_resistanceAnchor.position,
                    m_resistanceOutwardDirection,
                    m_minimumResistanceDistance,
                    m_maximumResistanceDistance)
                : Vector3.zero;
            MoveWithExitRestriction(displacement + attachmentCorrection);
        }

        private static Vector3 CalculateGroundVelocity(Vector3 movement, Vector3 normal, float speed)
        {
            // Preserve grip resistance. At full extension only a tiny sideways
            // component may remain, and restoring full speed makes it overshoot.
            return Vector3.ProjectOnPlane(movement, normal).normalized * (speed * movement.magnitude);
        }

        private void UpdateLockedMovement()
        {
            MovementIntent = Vector3.zero;
            m_currentSpeed = 0f;
            Vector3 velocity = m_externalVelocity;
            velocity.y += m_verticalVelocity;
            MoveWithExitRestriction(velocity * Time.deltaTime);
        }

        private float m_exitSlideLimit = float.PositiveInfinity;

        private void MoveWithExitRestriction(Vector3 displacement)
        {
            displacement += ConsumeSledPlatformDisplacement();
            displacement += m_hoverboardDisplacement;
            m_hoverboardDisplacement = Vector3.zero;
            if(m_trolleyInteractor!=null)displacement+=m_trolleyInteractor.ConsumePlatformDisplacement();
            if (UphillExitRestriction.ConstrainPlayer(transform, displacement, m_characterController.radius,
                    Time.deltaTime, ref m_exitSlideLimit, out Vector3 destination))
            {
                if (m_worldGrappleActive) SetWorldGrapple(false, default, null);
                m_verticalVelocity = Mathf.Min(0f, m_verticalVelocity);
                m_externalVelocity = Vector3.zero;
                MovementIntent = Vector3.zero;
                displacement = destination - transform.position;
            }
            if (!CatapultInFlight && TryGetComponent(out PlayerCouchCarrier carrier))
                displacement = carrier.ConstrainJetpackCarryDisplacement(displacement);
            // Only contacts from this Move may carry the player on the next frame.
            // Walking off, jumping and collisions with ordinary ground release the sled.
            ClearSledPlatform();
            // Only supporting contacts from this Move may ground the next frame.
            m_groundNormal = Vector3.zero;
            m_characterController.Move(displacement);
        }

        private float CalculateUphillSpeedMultiplier(Vector3 movementDirection)
        {
            if (!IsGrounded || movementDirection.sqrMagnitude < 0.0001f)
            {
                return 1f;
            }

            float slopeAngle = Vector3.Angle(m_groundNormal, Vector3.up);
            Vector3 uphill = Vector3.ProjectOnPlane(Vector3.up, m_groundNormal);
            Vector3 horizontalUphill = Vector3.ProjectOnPlane(uphill, Vector3.up);
            if (horizontalUphill.sqrMagnitude < 0.0001f)
            {
                return 1f;
            }

            float uphillAmount = Mathf.Max(0f, Vector3.Dot(
                movementDirection.normalized,
                horizontalUphill.normalized));
            float slopeProgress = Mathf.InverseLerp(
                m_minimumUphillSlopeAngle,
                m_maximumUphillSlopeAngle,
                slopeAngle);
            if (slopeProgress <= 0f)
            {
                return 1f;
            }

            float slowdown = m_uphillSlowdownStrength * slopeProgress * uphillAmount;
            return 1f - slowdown;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            RecordSledPlatformContact(hit.collider, hit.normal);
            float supportHeight = m_characterController.center.y - m_characterController.height * 0.5f +
                m_characterController.radius + m_characterController.skinWidth;
            if (hit.normal.y > m_groundNormal.y &&
                transform.InverseTransformPoint(hit.point).y <= supportHeight)
            {
                m_groundNormal = hit.normal;
            }

            if (!TryBounceFromPillow(hit.collider, hit.normal)) TryBounceFromCouch(hit);
        }

        private bool TryBounceFromPillow(Collider surface, Vector3 normal)
        {
            if (surface == null || m_externalControlPaused || Time.time < m_nextPillowBounceTime)
                return false;
            JumpingPillow pillow = surface.GetComponentInParent<JumpingPillow>();
            if (pillow == null || pillow.SurfaceCollider != surface ||
                normal.y < pillow.MinimumUpNormal || m_verticalVelocity > -pillow.MinimumLandingSpeed ||
                m_gravity >= 0f)
                return false;

            pillow.NotifyPlayerLanding(transform.position, -m_verticalVelocity);
            ApplyVerticalBounce(pillow.BounceHeight);
            m_nextPillowBounceTime = Time.time + pillow.BounceCooldown;
            return true;
        }

        private void TryBounceFromCouch(ControllerColliderHit hit)
        {
            if (Time.time < m_nextCouchBounceTime || m_externalControlPaused ||
                hit.normal.y < 0.65f || m_verticalVelocity > -MinimumCouchLandingSpeed ||
                hit.collider == null)
            {
                return;
            }

            CouchCarryController couch = hit.collider.GetComponentInParent<CouchCarryController>();
            if (couch == null || couch.IsSled || couch.IsLoaded)
            {
                return;
            }

            float landingSpeed = -m_verticalVelocity;
            float bounceSpeed = Mathf.Sqrt(CouchBounceHeight * -2f * m_gravity);
            // Preserve a modest amount of upward couch motion without allowing a fast
            // tumbling couch to create an extreme player launch.
            float inheritedUpwardSpeed = Mathf.Clamp(couch.CurrentVelocity.y, 0f, 3f);
            m_verticalVelocity = Mathf.Min(
                Mathf.Max(m_verticalVelocity, bounceSpeed + inheritedUpwardSpeed),
                MaximumBounceUpwardSpeed);
            m_nextCouchBounceTime = Time.time + CouchBounceCooldown;

            if (TryGetComponent(out PlayerCouchCarrier carrier))
            {
                Vector3 playerVelocity = MovementIntent * m_currentSpeed + Vector3.down * landingSpeed;
                carrier.NotifyCouchBounce(couch, landingSpeed, playerVelocity);
            }
        }

        internal static Vector3 ApplyDirectionalResistance(
            Vector3 movement,
            Vector3 playerPosition,
            Vector3 anchorPosition,
            Vector3 outwardDirection,
            float minimumDistance,
            float comfortableDistance,
            float maximumDistance,
            float inwardSpeedMultiplier,
            out Vector3 movementIntent)
        {
            // The caller sends this unmodified world-space intent to the authoritative
            // couch simulation. Only the returned Player locomotion is constrained.
            movementIntent = movement;
            Vector3 horizontalOutward = Vector3.ProjectOnPlane(outwardDirection, Vector3.up);
            Vector3 awayFromAnchor = Vector3.ProjectOnPlane(
                playerPosition - anchorPosition,
                Vector3.up);
            float separation = awayFromAnchor.magnitude;
            if (horizontalOutward.sqrMagnitude < 0.0001f)
            {
                return movement;
            }

            horizontalOutward.Normalize();
            float inwardAmount = Vector3.Dot(movement, horizontalOutward);
            if (inwardAmount < 0f)
            {
                Vector3 resistedInwardMovement = movement - horizontalOutward * inwardAmount *
                    (1f - Mathf.Clamp01(inwardSpeedMultiplier));
                float outwardSeparation = Vector3.Dot(awayFromAnchor, horizontalOutward);
                movement = outwardSeparation <= minimumDistance
                    ? movement - horizontalOutward * inwardAmount
                    : resistedInwardMovement;
            }

            if (separation <= comfortableDistance || separation < 0.0001f)
            {
                return movement;
            }

            Vector3 awayDirection = awayFromAnchor / separation;
            float radialAmount = Vector3.Dot(movement, awayDirection);
            if (radialAmount <= 0f)
            {
                return movement;
            }

            float resistance = maximumDistance > comfortableDistance + 0.0001f
                ? Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(comfortableDistance, maximumDistance, separation))
                : 1f;
            Vector3 resistedMovement = movement - awayDirection * radialAmount * resistance;
            return resistedMovement;
        }

        internal static Vector3 CalculateAttachmentCorrection(
            Vector3 playerPosition,
            Vector3 anchorPosition,
            Vector3 outwardDirection,
            float minimumDistance,
            float maximumDistance)
        {
            Vector3 awayFromAnchor = Vector3.ProjectOnPlane(
                playerPosition - anchorPosition,
                Vector3.up);
            Vector3 horizontalOutward = Vector3.ProjectOnPlane(outwardDirection, Vector3.up);
            if (horizontalOutward.sqrMagnitude < 0.0001f)
            {
                horizontalOutward = awayFromAnchor;
            }
            if (horizontalOutward.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            horizontalOutward.Normalize();
            Vector3 correction = Vector3.zero;
            float outwardSeparation = Vector3.Dot(awayFromAnchor, horizontalOutward);
            if (outwardSeparation < minimumDistance)
            {
                correction = horizontalOutward * (minimumDistance - outwardSeparation);
                awayFromAnchor += correction;
            }

            float maximumDistanceSquared = maximumDistance * maximumDistance;
            float separationSquared = awayFromAnchor.sqrMagnitude;
            if (separationSquared <= maximumDistanceSquared)
            {
                return correction;
            }

            if (separationSquared < 0.0001f)
            {
                return correction;
            }

            float separation = Mathf.Sqrt(separationSquared);
            return correction - awayFromAnchor * ((separation - maximumDistance) / separation);
        }

        // W/S control travel along the mouse-controlled heading. Ignore lateral
        // input, including the normalized diagonal produced by W+A or W+D.
        public Vector3 TrolleyMovementIntent(Vector2 input) => Mathf.Abs(input.y) < .001f
            ? Vector3.zero : CalculateCameraRelativeDirection(Vector2.up) * Mathf.Sign(input.y);

        private Vector3 CalculateCameraRelativeDirection(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude < 0.001f)
            {
                return Vector3.zero;
            }

            Transform referenceTransform = m_cameraTransform != null ? m_cameraTransform : transform;
            Vector3 cameraForward = Vector3.ProjectOnPlane(referenceTransform.forward, Vector3.up).normalized;
            Vector3 cameraRight = Vector3.ProjectOnPlane(referenceTransform.right, Vector3.up).normalized;
            return (cameraForward * moveInput.y + cameraRight * moveInput.x).normalized;
        }

        private Vector3 CalculateFacingDirection()
        {
            if (m_facingTarget != null)
            {
                return Vector3.ProjectOnPlane(
                    m_facingTarget.position - transform.position,
                    Vector3.up);
            }

            Transform referenceTransform = m_cameraTransform != null ? m_cameraTransform : transform;
            return Vector3.ProjectOnPlane(referenceTransform.forward, Vector3.up);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            m_walkSpeed = Mathf.Max(0f, m_walkSpeed);
            m_runSpeed = Mathf.Max(m_walkSpeed, m_runSpeed);
            m_rotationSpeed = Mathf.Max(0f, m_rotationSpeed);
            m_rotationSmoothTime = Mathf.Max(0.01f, m_rotationSmoothTime);
            m_gravity = Mathf.Min(-0.01f, m_gravity);
            m_terminalVelocity = Mathf.Max(0f, m_terminalVelocity);
            m_knockbackDamping = Mathf.Max(0f, m_knockbackDamping);
            m_maximumUphillSlopeAngle = Mathf.Max(
                m_minimumUphillSlopeAngle + 0.01f,
                m_maximumUphillSlopeAngle);
        }
#endif
    }
}
