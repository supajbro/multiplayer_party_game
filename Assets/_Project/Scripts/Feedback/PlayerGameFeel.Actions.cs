using CouchGuys.Gameplay.Weapons;
using CouchGuys.Networking;
using CouchGuys.Player;
using CouchGuys.UI;
using UnityEngine;

namespace CouchGuys.Feedback
{
    public sealed partial class PlayerGameFeel
    {
        private PlayerWeaponController m_weapons;
        private PlayerSpeedBoost m_boost;
        private Vector3 m_bump, m_bumpVelocity, m_lastPosition;
        private bool m_hasPosition;
        private float m_traversalIntensity, m_deliveryAge = 100f, m_nextCouchImpact;
        private Vector3 m_motionBasePosition;
        private Quaternion m_motionBaseRotation = Quaternion.identity;
        private float m_shotAge, m_shotStart, m_shotPeak, m_shotWeight, m_shotDuration;
        private bool m_heavyShot;
        private float m_rumble;

        private bool CanReact => IsLocal && isActiveAndEnabled && m_camera != null &&
            m_camera.isActiveAndEnabled && Time.timeScale > 0f &&
            (m_health == null || m_health.IsAlive) &&
            (m_orbit == null || !m_orbit.DispatcherCameraActive);
        private float MotionGain => GameSettings.ReducedMotion ? 0f :
            m_settings.CameraMotion * GameSettings.Get(SettingKey.CameraShake);

        private void InitialiseActions()
        {
            m_weapons = GetComponent<PlayerWeaponController>();
            m_boost = GetComponent<PlayerSpeedBoost>();
            if (m_cameraMotion != null)
            {
                m_motionBasePosition = m_cameraMotion.localPosition;
                m_motionBaseRotation = m_cameraMotion.localRotation;
            }
        }

        public void WeaponShot(WeaponDefinition weapon)
        {
            if (!CanReact || weapon == null || weapon.CameraShake <= 0f) return;
            // Sustained railgun feedback is sampled continuously, never kicked per damage tick.
            if (weapon.Type == PlayerWeaponType.GnomeRailgun) return;
            bool rocket = weapon.Type == PlayerWeaponType.RocketLauncher;
            m_heavyShot = rocket || weapon.Type == PlayerWeaponType.Shotgun;
            m_shotDuration = rocket ? .28f : m_heavyShot ? .22f : weapon.Automatic ? .115f : .16f;
            // Restart from the current displacement. Bursts never add successive peaks.
            m_shotAge = 0f;
            m_shotStart = m_shotWeight;
            m_shotPeak = Mathf.Min(weapon.CameraShake / .045f * (rocket ? 1.15f : 1f),
                weapon.Automatic ? .65f : 3f);
        }

        private void StepCombatMotion(float dt)
        {
            m_rumble = Mathf.Max(0f, m_rumble - dt / Mathf.Max(.1f, m_settings.ExplosionRumbleSeconds));
            if (m_shotPeak <= 0f) return;
            m_shotAge += dt;
            float attack = m_heavyShot ? .04f : .025f;
            m_shotWeight = m_shotAge < attack
                ? Mathf.SmoothStep(m_shotStart, m_shotPeak, m_shotAge / attack)
                : Mathf.SmoothStep(m_shotPeak, 0f, (m_shotAge - attack) / (m_shotDuration - attack));
            if (m_shotAge >= m_shotDuration) m_shotPeak = m_shotWeight = 0f;
        }

        private void ResetCombatMotion()
        {
            m_shotPeak = m_shotWeight = m_rumble = 0f;
        }

        private static PlayerGameFeel LocalFeel()
        {
            var player = NetworkPlayerOwnership.LocalPlayer;
            return player != null ? player.GetComponent<PlayerGameFeel>() : null;
        }

        public static void CouchImpact(Vector3 position, float strength)
        {
            var feel = LocalFeel();
            if (feel == null || !feel.CanReact || Time.time < feel.m_nextCouchImpact) return;
            float falloff = feel.Falloff(position, feel.m_settings.CouchImpactRange);
            if (falloff <= 0f) return;
            feel.m_nextCouchImpact = Time.time + feel.m_settings.CouchImpactCooldown;
            feel.m_liftVelocity -= feel.m_settings.CouchImpactBump *
                Mathf.Lerp(.2f, 1f, Mathf.Clamp01(strength)) * falloff * 32f;
        }

        public static void Explosion(Vector3 position, float radius)
        {
            var feel = LocalFeel();
            if (feel == null || !feel.CanReact) return;
            float strength = feel.Falloff(position, Mathf.Max(1f, radius) * feel.m_settings.ExplosionRangeMultiplier);
            if (strength <= 0f) return;
            // Squared decay retains the distance falloff and caps overlapping blasts.
            feel.m_rumble = Mathf.Max(feel.m_rumble, Mathf.Sqrt(strength));
            Vector3 away = feel.m_camera.transform.InverseTransformDirection(feel.transform.position - position);
            if (away.sqrMagnitude < .001f) away = Vector3.back;
            feel.m_bumpVelocity += away.normalized * (strength * feel.m_settings.ExplosionBump * 32f);
            feel.Kick(new Vector3(-1f, Mathf.Clamp(away.x, -1f, 1f) * .35f, 0f) *
                (strength * feel.m_settings.ExplosionKickDegrees));
        }

        public static void DeliverySuccess(Vector3 position)
        {
            var feel = LocalFeel();
            if (feel != null && feel.CanReact && feel.Falloff(position, feel.m_settings.DeliveryCameraRange) > 0f)
                feel.m_deliveryAge = 0f;
        }

        private float Falloff(Vector3 position, float range)
        {
            float t = Mathf.Clamp01(1f - Vector3.Distance(transform.position, position) / Mathf.Max(.1f, range));
            return t * t;
        }

        private void UpdateTraversal(float dt)
        {
            Vector3 displacement = transform.position - m_lastPosition;
            m_lastPosition = transform.position;
            float speed = m_hasPosition && dt > .0001f ? displacement.magnitude / dt : 0f;
            m_hasPosition = true;
            // Ignore teleports and reset traversal while seated, dead, or externally controlled.
            bool active = CanReact && CurrentVehicle == null && speed < 50f &&
                m_motor != null && m_motor.enabled && !m_motor.ExternalControlPaused &&
                (m_health == null || !m_health.IsKnockedDown) &&
                ((m_weapons != null && m_weapons.InteractionGrappleAttached) ||
                 (m_boost != null && m_boost.Remaining > 0f));
            float target = active ? Mathf.InverseLerp(m_settings.TraversalStartSpeed,
                Mathf.Max(m_settings.TraversalStartSpeed + .1f, m_settings.TraversalFullSpeed), speed) : 0f;
            m_traversalIntensity = Mathf.Lerp(m_traversalIntensity, target, 1f - Mathf.Exp(-m_settings.DrivingResponse * dt));
            m_deliveryAge += dt;
        }

        // Central aim ray excludes cosmetic motion but retains the saved camera offset.
        public static Ray AimRay(Camera camera, PlayerGameFeel feel)
        {
            // NetworkPlayerOwnership detaches CameraRig, so its ancestors no longer include the player.
            if (feel == null || feel.m_camera != camera || feel.m_cameraMotion == null ||
                camera.transform.parent != feel.m_cameraMotion || feel.m_cameraMotion.parent == null)
                return camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            Transform rig = feel.m_cameraMotion.parent;
            Vector3 origin = rig.TransformPoint(feel.m_motionBasePosition +
                feel.m_motionBaseRotation * Vector3.Scale(camera.transform.localPosition, feel.m_cameraMotion.localScale));
            Vector3 forward = rig.rotation * feel.m_motionBaseRotation * camera.transform.localRotation * Vector3.forward;
            return new Ray(origin + forward * camera.nearClipPlane, forward);
        }
    }
}
