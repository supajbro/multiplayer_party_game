using CouchGuys.CameraSystem;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Feedback
{
    /// <summary>Owner-only camera/audio/UI presentation. Gameplay transforms are never animated.</summary>
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    public sealed partial class PlayerGameFeel : MonoBehaviour
    {
        [SerializeField] private GameFeelSettings m_settings;
        [SerializeField] private Transform m_cameraMotion;
        [SerializeField] private Camera m_camera;
        [SerializeField] private UnityEngine.Rendering.Volume m_rideVolume;
        private FlameCouchSettings m_rideSettings;
        private float m_rideFade;
        private NetworkObject m_network;
        private ThirdPersonCameraController m_orbit;
        private ThirdPersonPlayerController m_motor;
        private PlayerTruckInteractor m_truck;
        private PlayerHoverboardInteractor m_board;
        private PlayerHealth m_health;
        private RobotHoverVFX m_hover;
        private GameFeelView m_view;
        private Vector3 m_angles, m_angleVelocity;
        private float m_lift, m_liftVelocity, m_fovOffset, m_lastFov;
        private bool m_fovApplied, m_airborne;
        private float m_airTime, m_fallSpeed, m_driveIntensity, m_streakIntensity, m_previousSpeed;
        private GameObject m_previousVehicle;
        private float m_driverZoom;
        private bool DynamicFovEnabled => !UI.GameSettings.ReducedMotion &&
            UI.GameSettings.Enabled(UI.SettingKey.DynamicFov) && CanReact;

        public GameObject CurrentVehicle
        {
            get
            {
                if (m_truck != null && m_truck.CurrentTruck != null) return m_truck.CurrentTruck.gameObject;
                if (m_truck != null && m_truck.CurrentFlameCouch != null) return m_truck.CurrentFlameCouch.gameObject;
                var board = m_board != null ? m_board.CurrentBoard ?? m_board.RidingBoard : null;
                return board != null ? board.gameObject : null;
            }
        }

        private bool IsLocal => m_network != null && m_network.IsOwner && m_settings != null;

        private void Awake()
        {
            m_network = GetComponent<NetworkObject>();
            m_motor = GetComponent<ThirdPersonPlayerController>();
            m_truck = GetComponent<PlayerTruckInteractor>();
            m_board = GetComponent<PlayerHoverboardInteractor>();
            m_health = GetComponent<PlayerHealth>();
            m_hover = GetComponent<RobotHoverVFX>();
            m_orbit = GetComponentInChildren<ThirdPersonCameraController>(true);
            if (m_orbit != null) m_orbit.BeforeDispatcherFocus += PrepareForFocus;
            if (m_camera == null) m_camera = GetComponentInChildren<Camera>(true);
            InitialiseActions();
        }

        private GameFeelView View()
        {
            if (!IsLocal) return null;
            if (m_view == null && m_settings.OverlayPrefab != null)
            {
                m_view = Instantiate(m_settings.OverlayPrefab);
                m_view.Configure(m_settings);
            }
            return m_view;
        }

        public void Damage(float healthFraction, Vector3 sourceDirection)
        {
            if (!CanReact) return;
            float strength = Mathf.Clamp01(healthFraction * 3f);
            Vector3 forward = Vector3.ProjectOnPlane(m_camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) forward = transform.forward;
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up)) * sourceDirection;
            if (local.sqrMagnitude < .001f) local = Vector3.forward;
            View()?.Damage(local, strength);
            Kick(new Vector3(-1f, -local.x * .35f, -local.x * .3f) *
                (m_settings.DamageKickDegrees * Mathf.Lerp(.3f, 1f, strength)));
        }

        public void Takeoff()
        {
            if (!CanReact) return;
            m_liftVelocity += m_settings.JumpLift * 32f;
        }

        public void ResetTraversal()
        {
            RemoveFov();
            ResetMotion();
        }


        public static void VehicleCrash(GameObject vehicle, Vector3 normal, float strength)
        {
            var local = NetworkPlayerOwnership.LocalPlayer;
            if (local == null || !local.TryGetComponent(out PlayerGameFeel feel) ||
                !feel.CanReact || feel.CurrentVehicle != vehicle) return;
            Vector3 direction = feel.m_camera.transform.InverseTransformDirection(normal);
            feel.Kick(new Vector3(-1f, direction.x * .35f, -direction.x * .6f) *
                (feel.m_settings.CrashKickDegrees * Mathf.Lerp(.3f, 1f, strength)));
            feel.m_liftVelocity -= feel.m_settings.MaximumLandingDip * 18f * strength;
        }

        private void Kick(Vector3 angles)
        {
            m_angleVelocity = Vector3.ClampMagnitude(m_angleVelocity + angles * 32f, 180f);
        }

        private void Update()
        {
            RemoveFov();
            if (!IsLocal)
            {
                if (m_view != null) Destroy(m_view.gameObject);
                ResetMotion();
                return;
            }
            View();
            UpdateLanding();
            UpdateDriving(Time.deltaTime);
            UpdateTraversal(Time.deltaTime);
        }

        private void UpdateLanding()
        {
            if (m_motor == null || !m_motor.enabled || m_motor.ExternalControlPaused ||
                CurrentVehicle != null || m_health == null || !m_health.IsAlive || m_health.IsKnockedDown)
            {
                m_airborne = false;
                m_airTime = m_fallSpeed = 0f;
                return;
            }
            if (!m_motor.IsGrounded)
            {
                m_airborne = true;
                m_airTime += Time.deltaTime;
                m_fallSpeed = Mathf.Max(m_fallSpeed, -m_motor.VerticalSpeed);
                return;
            }
            if (m_airborne && m_airTime > .08f && m_fallSpeed >= m_settings.MinimumLandingSpeed)
            {
                float strength = Mathf.InverseLerp(m_settings.MinimumLandingSpeed,
                    Mathf.Max(m_settings.MinimumLandingSpeed + .1f, m_settings.FullLandingSpeed), m_fallSpeed);
                m_liftVelocity -= m_settings.MaximumLandingDip * Mathf.Lerp(.3f, 1f, strength) * 32f;
                Kick(Vector3.right * Mathf.Lerp(.15f, .9f, strength));
                m_hover?.NotifyLanding(Mathf.Lerp(.3f, 1f, strength));
                View()?.PlayImpact(m_settings.LandingClip, Mathf.Lerp(.2f, .7f, strength));
            }
            m_airborne = false;
            m_airTime = m_fallSpeed = 0f;
        }

        private void UpdateDriving(float dt)
        {
            GameObject vehicle = CurrentVehicle;
            var ride = m_truck != null ? m_truck.CurrentFlameCouch : null;
            m_rideSettings = ride != null ? ride.Settings : null;
            UpdateRideFade(ride);
            float speed = 0f, maximum = 1f;
            if (vehicle != null && m_health != null && m_health.IsAlive)
            {
                if (m_rideSettings != null)
                { speed = ride.CameraSpeed; maximum = m_rideSettings.MaximumSpeed; }
                else if (vehicle.TryGetComponent(out TruckController truck) && !truck.IsDestroyed && truck.Settings != null)
                { speed = truck.SpeedKph / 3.6f; maximum = truck.Settings.MaxForwardSpeed / 3.6f; }
                else if (vehicle.TryGetComponent(out MagneticHoverboardController board) && !board.IsDestroyed && board.Settings != null)
                { speed = board.Speed; maximum = board.Settings.MaximumForwardSpeed; }
            }
            float fraction = Mathf.Clamp01(speed / Mathf.Max(1f, maximum));
            float acceleration = vehicle == m_previousVehicle && dt > 0f
                ? Mathf.Max(0f, speed - m_previousSpeed) / dt : 0f;
            m_previousSpeed = speed;
            m_previousVehicle = vehicle;
            float cruising = Mathf.InverseLerp(m_settings.SpeedFeedbackStart, 1f, fraction);
            float accelerating = Mathf.Clamp01(acceleration / Mathf.Max(.1f, m_settings.FullAcceleration)) * .35f;
            float target = vehicle != null ? Mathf.Clamp01(cruising + accelerating) : 0f;
            // Replicated speeds arrive in steps. Differentiating them makes the camera pulse.
            if (m_rideSettings != null)
                target = Mathf.InverseLerp(m_rideSettings.DepotSpeed, maximum, speed);
            float blend = 1f - Mathf.Exp(-m_settings.DrivingResponse * dt);
            m_driveIntensity = Mathf.Lerp(m_driveIntensity, target, blend);
            m_streakIntensity = Mathf.Lerp(m_streakIntensity,
                Mathf.InverseLerp(m_settings.StreakStart, 1f, fraction), blend);
            bool focus = m_orbit != null && m_orbit.DispatcherCameraActive;
            if (focus) m_driveIntensity = m_streakIntensity = 0f;
            if (m_rideVolume != null)
                m_rideVolume.weight = m_rideSettings != null && !UI.GameSettings.ReducedMotion ? m_driveIntensity : 0f;
            // Keep the boom and extra FOV independent of replicated acceleration spikes.
            bool driving = (m_truck != null && m_truck.IsDriver) || (m_board != null && m_board.CurrentBoard != null);
            m_driverZoom = driving && DynamicFovEnabled ? Mathf.Lerp(m_driverZoom, cruising, blend) : 0f;
            if (m_orbit != null) m_orbit.VehiclePullbackFraction = m_driverZoom * m_settings.DriverPullbackFraction;
            View()?.SetDriving(m_driveIntensity, m_streakIntensity);
        }

        private void UpdateRideFade(FlameCouchController ride)
        {
            if (m_rideSettings != null && ride.Phase == FlameCouchRidePhase.Climbing)
            {
                m_rideFade = Mathf.Max(m_rideFade, m_rideSettings.RideFade(ride.DistanceToRideEnd));
            }
            else if (m_rideSettings != null && ride.IsTransferring)
            {
                m_rideFade = ride.Phase == FlameCouchRidePhase.LoadingWater ? 1f :
                    1f - Mathf.SmoothStep(0f, 1f, ride.ArrivalSeconds / .35f);
            }
            else m_rideFade = 0f;
        }

        private void OnGUI()
        {
            if (m_rideFade <= 0f || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color color = GUI.color;
            GUI.depth = -10000;
            GUI.color = new Color(0f, 0f, 0f, m_rideFade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.depth = depth;
        }

        private void LateUpdate()
        {
            if (!IsLocal || m_camera == null || m_cameraMotion == null) return;
            StepMotion(Time.deltaTime);
            StepCombatMotion(Time.deltaTime);
            bool focus = m_orbit != null && m_orbit.DispatcherCameraActive;
            float gain = focus || !CanReact ? 0f : MotionGain;
            ApplyMotion(gain);
            if (!focus)
            {
                bool dynamicFov = DynamicFovEnabled;
                float boost = m_rideSettings != null ? m_rideSettings.SpeedFovBoost : m_settings.MaximumFovIncrease;
                m_fovOffset = dynamicFov ? Mathf.Max(m_driveIntensity * boost + m_driverZoom * m_settings.DriverExtraFov,
                    m_traversalIntensity * m_settings.TraversalFovIncrease) : 0f;
                if (dynamicFov && m_heavyShot && m_shotPeak > 0f)
                    m_fovOffset += m_settings.HeavyShotFov * gain * (m_shotWeight / m_shotPeak);
                m_camera.fieldOfView += m_fovOffset;
                m_lastFov = m_camera.fieldOfView;
                m_fovApplied = true;
            }
        }

        private void StepMotion(float deltaTime)
        {
            // Small substeps keep the damped spring stable during long frames.
            float remaining = Mathf.Min(deltaTime, .1f);
            while (remaining > 0f)
            {
                float dt = Mathf.Min(remaining, 1f / 120f);
                m_angleVelocity += (-24f * 24f * m_angles - 34f * m_angleVelocity) * dt;
                m_angles += m_angleVelocity * dt;
                m_liftVelocity += (-24f * 24f * m_lift - 34f * m_liftVelocity) * dt;
                m_lift += m_liftVelocity * dt;
                m_bumpVelocity += (-24f * 24f * m_bump - 34f * m_bumpVelocity) * dt;
                m_bump += m_bumpVelocity * dt;
                m_bumpVelocity = Vector3.ClampMagnitude(m_bumpVelocity, 6f);
                remaining -= dt;
            }
        }

        private void ApplyMotion(float scale)
        {
            if (scale <= 0f)
            {
                ResetCombatMotion();
                m_angles = m_angleVelocity = m_bump = m_bumpVelocity = Vector3.zero;
                m_lift = m_liftVelocity = 0f;
                m_deliveryAge = 100f;
            }
            float delivery = Mathf.Clamp01(m_deliveryAge / Mathf.Max(.1f, m_settings.DeliveryCameraDuration));
            float pullback = Mathf.Sin(delivery * Mathf.PI);
            Vector3 offset = m_bump + Vector3.up * m_lift + Vector3.back * (pullback * pullback * m_settings.DeliveryPullback);
            offset += Vector3.back * (m_settings.WeaponBump * m_shotWeight);
            if (m_weapons != null && m_weapons.RailgunFiring)
                offset += new Vector3(Mathf.Sin(Time.time * 103f), Mathf.Sin(Time.time * 127f), 0f) * m_settings.RailgunVibration;
            m_cameraMotion.localPosition = m_motionBasePosition + Vector3.ClampMagnitude(offset * scale, m_settings.MaximumPositionOffset);
            Vector3 angles = m_angles + Vector3.left * (m_settings.WeaponKickDegrees * m_shotWeight);
            if (m_rumble > 0f)
            {
                float t = Time.time * 55f;
                float amplitude = m_settings.ExplosionRumbleDegrees * m_rumble * m_rumble;
                angles.x += amplitude * (.7f * Mathf.Sin(t) + .3f * Mathf.Sin(1.73f * t));
                angles.y += amplitude * .25f * Mathf.Sin(1.31f * t);
            }
            angles = Vector3.ClampMagnitude(angles * scale, m_settings.MaximumAngleOffset);
            if (m_rideSettings != null)
            {
                float t = Time.time * 17f;
                float shake = scale * m_rideSettings.ShakeDegrees * m_driveIntensity * m_driveIntensity;
                angles.x += shake * (2f * Mathf.PerlinNoise(t, 7f) - 1f);
                angles.y += shake * (2f * Mathf.PerlinNoise(13f, t) - 1f);
            }
            angles.z = 0f; // Keep the horizon level.
            m_cameraMotion.localRotation = m_motionBaseRotation * Quaternion.Euler(angles);
        }

        private void RemoveFov()
        {
            if (m_fovApplied && m_camera != null && Mathf.Approximately(m_camera.fieldOfView, m_lastFov))
                m_camera.fieldOfView -= m_fovOffset;
            m_fovApplied = false;
        }

        private void PrepareForFocus()
        {
            RemoveFov();
            ResetMotion();
            if (m_view != null) m_view.SetDriving(0f, 0f);
        }

        private void OnDestroy()
        {
            if (m_orbit != null) m_orbit.BeforeDispatcherFocus -= PrepareForFocus;
        }

        private void ResetMotion()
        {
            ResetCombatMotion();
            m_driverZoom = 0f;
            if (m_orbit != null) m_orbit.VehiclePullbackFraction = 0f;
            if (m_rideVolume != null) m_rideVolume.weight = 0f;
            m_rideSettings = null;
            m_rideFade = 0f;
            if (m_cameraMotion != null) m_cameraMotion.SetLocalPositionAndRotation(m_motionBasePosition, m_motionBaseRotation);
            m_bump = m_bumpVelocity = Vector3.zero;
            m_hasPosition = false;
            m_traversalIntensity = 0f;
            m_deliveryAge = 100f;
            m_angles = m_angleVelocity = Vector3.zero;
            m_lift = m_liftVelocity = m_driveIntensity = m_streakIntensity = 0f;
            m_airborne = false;
            m_airTime = m_fallSpeed = 0f;
            m_previousVehicle = null;
        }

        private void OnDisable()
        {
            RemoveFov();
            ResetMotion();
            if (m_view != null) Destroy(m_view.gameObject);
        }
    }
}
