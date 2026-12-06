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
    public sealed class PlayerGameFeel : MonoBehaviour
    {
        [SerializeField] private GameFeelSettings m_settings;
        [SerializeField] private Transform m_cameraMotion;
        [SerializeField] private Camera m_camera;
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

        public GameObject CurrentVehicle
        {
            get
            {
                if (m_truck != null && m_truck.CurrentTruck != null) return m_truck.CurrentTruck.gameObject;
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
            if (!IsLocal || m_camera == null) return;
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
            if (!IsLocal) return;
            m_liftVelocity += m_settings.JumpLift * 32f;
        }

        public void ResetTraversal()
        {
            m_airborne = false;
            m_airTime = m_fallSpeed = 0f;
        }

        public void Delivery(int id, int reward) { if (IsLocal) View()?.Delivery(id, reward); }

        public static void VehicleCrash(GameObject vehicle, Vector3 normal, float strength)
        {
            var local = NetworkPlayerOwnership.LocalPlayer;
            if (local == null || !local.TryGetComponent(out PlayerGameFeel feel) ||
                !feel.IsLocal || feel.CurrentVehicle != vehicle || feel.m_camera == null) return;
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
            float speed = 0f, maximum = 1f;
            if (vehicle != null && m_health != null && m_health.IsAlive)
            {
                if (vehicle.TryGetComponent(out TruckController truck) && !truck.IsDestroyed && truck.Settings != null)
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
            float blend = 1f - Mathf.Exp(-m_settings.DrivingResponse * dt);
            m_driveIntensity = Mathf.Lerp(m_driveIntensity, target, blend);
            m_streakIntensity = Mathf.Lerp(m_streakIntensity,
                Mathf.InverseLerp(m_settings.StreakStart, 1f, fraction), blend);
            bool focus = m_orbit != null && m_orbit.DispatcherCameraActive;
            if (focus) m_driveIntensity = m_streakIntensity = 0f;
            View()?.SetDriving(m_driveIntensity, m_streakIntensity);
        }

        private void LateUpdate()
        {
            if (!IsLocal || m_camera == null || m_cameraMotion == null) return;
            // Small substeps keep the damped spring stable during long frames.
            float remaining = Mathf.Min(Time.deltaTime, .1f);
            while (remaining > 0f)
            {
                float dt = Mathf.Min(remaining, 1f / 120f);
                m_angleVelocity += (-24f * 24f * m_angles - 34f * m_angleVelocity) * dt;
                m_angles += m_angleVelocity * dt;
                m_liftVelocity += (-24f * 24f * m_lift - 34f * m_liftVelocity) * dt;
                m_lift += m_liftVelocity * dt;
                remaining -= dt;
            }
            bool focus = m_orbit != null && m_orbit.DispatcherCameraActive;
            float scale = focus ? 0f : m_settings.CameraMotion;
            m_cameraMotion.localPosition = Vector3.up * Mathf.Clamp(m_lift * scale, -.08f, .05f);
            m_cameraMotion.localRotation = Quaternion.Euler(Vector3.ClampMagnitude(m_angles * scale, 4f));
            if (!focus)
            {
                m_fovOffset = m_driveIntensity * m_settings.MaximumFovIncrease;
                m_camera.fieldOfView += m_fovOffset;
                m_lastFov = m_camera.fieldOfView;
                m_fovApplied = true;
            }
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
            if (m_cameraMotion != null) m_cameraMotion.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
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
