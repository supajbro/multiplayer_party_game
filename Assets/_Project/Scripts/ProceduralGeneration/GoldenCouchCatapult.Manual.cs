using System.Collections.Generic;
using CouchGuys.Player;
using FishNet;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class GoldenCouchCatapult
    {
        [Header("Manual launch")]
        [SerializeField] private GoldenCouchAimView m_aimPrefab;
        [SerializeField, Min(.1f)] private float m_chargeSeconds = 1.5f;
        [SerializeField, Min(1)] private float m_minRange = 8;
        [SerializeField, Min(1)] private float m_maxRange = 80;
        [SerializeField, Min(.01f)] private float m_sensitivity = .12f;
        [SerializeField] private BoxCollider m_seat;

        private static readonly Dictionary<Scene, GoldenCouchCatapult> s_stations = new();
        private GoldenCouchAimView m_view;
        private PlayerCouchCarrier m_operator;
        private double m_shotAt = double.NegativeInfinity;
        private Vector2 m_shot;
        private float m_idlePitch;
        private bool m_prompt;
        private uint m_skipCycle = uint.MaxValue;

        internal float ChargeSeconds => Mathf.Max(.1f, m_chargeSeconds);
        internal float Sensitivity => m_sensitivity;
        internal float InitialHeading => transform.eulerAngles.y + m_headingOffset;
        internal bool Available => m_operator == null && m_aimPrefab != null && m_seat != null && m_settings != null &&
            Clock - m_shotAt >= m_settings.LaunchSeconds + m_settings.ResetSeconds &&
            m_boardingColliders[0].enabled;

        private void OnEnable()
        {
            s_stations[gameObject.scene] = this;
            if (m_warningAudio != null) m_idlePitch = m_warningAudio.pitch;
        }

        internal static GoldenCouchCatapult ForScene(Scene scene) =>
            s_stations.TryGetValue(scene, out var station) ? station : null;

        private void ResetControl()
        {
            if (ForScene(gameObject.scene) == this) s_stations.Remove(gameObject.scene);
            Release(m_operator);
            Prompt(false, false);
            m_shotAt = double.NegativeInfinity;
        }

        internal bool OnDeck(Vector3 origin) => m_launchZone != null &&
            (m_launchZone.ClosestPoint(origin) - origin).sqrMagnitude < .01f;

        internal Vector3 SeatPosition(CharacterController body)
        {
            Vector3 seat = m_seat.bounds.center;
            seat.y = m_seat.bounds.max.y + .02f;
            return seat - body.transform.TransformVector(body.center - Vector3.up * (.5f * body.height));
        }

        private GoldenCouchAimView View => m_view != null ? m_view : m_view = Instantiate(m_aimPrefab, transform);
        internal void Prompt(bool show, bool pad)
        {
            if (show || (m_prompt && m_view != null)) View.ShowPrompt(show, pad);
            m_prompt = show;
        }

        internal bool OwnedBy(PlayerCouchCarrier player) => m_operator == player;
        internal bool Claim(PlayerCouchCarrier player)
        {
            if (m_operator != null && m_operator != player) return false;
            m_operator = player;
            Prompt(false, false);
            if (m_warningAudio != null) m_warningAudio.Stop();
            return true;
        }

        internal void Release(PlayerCouchCarrier player)
        {
            if (!OwnedBy(player)) return;
            m_operator = null;
            if (m_view != null) m_view.ClearAim();
            if (m_warningAudio != null)
            {
                m_warningAudio.Stop();
                m_warningAudio.pitch = m_idlePitch;
            }
            // Do not resume a warning partway through or fire immediately on exit.
            if (m_settings != null && Clock - m_cycleStart >= Idle(m_cycle) - .25f)
                m_skipCycle = m_cycle;
        }

        internal Vector2 ClampAim(Vector2 aim) =>
            new(Mathf.Repeat(aim.x, 360), Mathf.Clamp(aim.y, 20, 60));

        private float Range(float charge) => Mathf.Clamp(m_maxRange * charge, Mathf.Min(m_minRange, m_maxRange), m_maxRange);

        internal void Aim(PlayerCouchCarrier player, Vector2 aim, float charge, float gravity, Vector3 origin, bool local, bool pad)
        {
            if (!OwnedBy(player)) return;
            m_heading = aim.x;
            // Limit pre-tilt to keep the low boarding surface accessible.
            float tilt = (aim.y - 20) * .25f;
            float compression = .16f * charge;
            if (charge > .85f) compression += .014f * Mathf.Sin(Time.time * 72);
            Pose(aim.x, tilt, -compression);
            if (charge > 0 && m_warningAudio != null)
            {
                m_warningAudio.pitch = Mathf.Lerp(.72f, 1.75f, charge);
                if (!m_warningAudio.isPlaying) m_warningAudio.Play();
            }
            if (m_warningLight != null)
            {
                m_lightProperties.SetColor("_EmissionColor", Color.Lerp(Color.cyan, new Color(1,.48f,.02f), charge) * (2 + 5 * charge));
                m_warningLight.SetPropertyBlock(m_lightProperties);
            }
            if (!local && !player.IsClientInitialized) return;
            float height = player.TryGetComponent(out CharacterController body)
                ? Mathf.Max(0, origin.y - body.height * .5f - transform.position.y) : 0;
            var speed = GoldenCouchCatapultSettings.CalculateVelocity(Range(charge), aim.y, aim.x, gravity, height);
            float distance = View.Trace(origin, speed, gravity, transform);
            if (local) View.ShowPower(charge, distance, pad, charge > 0);
        }

        private void Pose(float heading, float angle, float lift)
        {
            if (m_angleClip != null) m_angleClip.SampleAnimation(m_model, m_angleClip.length * (angle + 15) / 75);
            Vector3 axis = m_yaw.parent.InverseTransformDirection(transform.up).normalized;
            m_yaw.localRotation = Quaternion.AngleAxis(Mathf.DeltaAngle(InitialHeading, heading), axis);
            m_yaw.localPosition = m_raisedYawLocalPosition -
                m_yaw.parent.InverseTransformVector(transform.TransformVector(Vector3.up * (m_boardingLowering - lift)));
        }

        internal void Fire(Vector2 aim, float power) => LaunchPlayers(aim.x, aim.y, Range(power));

        internal void PlayLaunch(Vector2 aim, double time)
        {
            m_shot = aim;
            m_shotAt = time;
            if (InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted) return;
            if (m_launchAudio != null) m_launchAudio.Play();
            if (m_aimPrefab != null)
            {
                View.ClearAim();
                View.burst.transform.position = m_launchZone.bounds.center;
                View.burst.Emit(48);
            }
        }

        private bool ManualCycle(double now, float elapsed, float fire)
        {
            float t = (float)(now - m_shotAt);
            if (t < m_settings.LaunchSeconds + m_settings.ResetSeconds)
            {
                m_skipCycle = m_cycle;
                foreach (var hull in m_boardingColliders) if (hull != null) hull.enabled = false;
                float reset = Mathf.SmoothStep(0, 1, (t - m_settings.LaunchSeconds) / m_settings.ResetSeconds);
                float up = Mathf.SmoothStep(0, 1, t / m_settings.LaunchSeconds);
                Pose(Mathf.LerpAngle(m_shot.x, InitialHeading, reset),
                    Mathf.Lerp((m_shot.y - 20) * .25f, m_shot.y, up) * (1 - reset),
                    m_boardingLowering * up * (1 - reset));
                return true;
            }
            if (m_operator != null)
            {
                if (elapsed >= fire) m_skipCycle = m_cycle;
                return true;
            }
            if (m_skipCycle == m_cycle)
            {
                PresentCycle(0, 1, 0, InitialHeading);
                return true;
            }
            return false;
        }
    }
}
