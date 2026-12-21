using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    // Animate the imported model after movement, before the smoke follows its socket in LateUpdate.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(JetpackFlyerController))]
    public sealed class JetpackFlyerPanic : MonoBehaviour
    {
        [SerializeField] private Transform m_model, m_head;
        [SerializeField] private Transform m_leftShoulder, m_rightShoulder, m_leftElbow, m_rightElbow;
        [SerializeField, Range(0, 65)] private float m_lean = 53f;
        [SerializeField, Range(0, 1)] private float m_flail = 1f;
        [SerializeField, Min(.1f)] private float m_cyclesPerSecond = 2.35f;
        [SerializeField] private AudioSource m_voice;
        [SerializeField] private AudioClip[] m_cries;
        [SerializeField] private Vector2 m_pauseSeconds = new(2.4f, 5.3f);

        private JetpackFlyerController m_flyer;
        private Vector3 m_origin, m_neck, m_previous;
        private Quaternion m_heading;
        private float m_phase, m_nextCry, m_weight;
        private int m_lastCry = -1;
        private bool m_active;
        private System.Random m_random;

        private void Awake()
        {
            m_flyer = GetComponent<JetpackFlyerController>();
            m_origin = m_model.localPosition;
            m_neck = m_head.localPosition;
            m_random = new System.Random(GetInstanceID());
        }

        private void Update()
        {
            if (!m_flyer.IsClientInitialized || !m_flyer.IsFlying)
            {
                ResetFlight();
                return;
            }

            if (!m_active)
            {
                m_active = true;
                m_heading = transform.rotation;
                m_previous = transform.position;
                m_phase = (float)m_random.NextDouble() * 6.28f;
                m_nextCry = Time.time + .2f + (float)m_random.NextDouble() * 1.5f;
            }

            // Server yaw can lag a waypoint change. Use actual displacement and hold through idle ticks.
            Vector3 step = transform.position - m_previous;
            m_previous = transform.position;
            float dt = Time.deltaTime;
            if (step.sqrMagnitude > .000001f && step.sqrMagnitude < 25f)
            {
                Vector3 flat = Vector3.ProjectOnPlane(step, Vector3.up);
                if (flat.sqrMagnitude < .000001f)
                    flat = Vector3.ProjectOnPlane(m_heading * Vector3.forward, Vector3.up);
                float pitch = Mathf.Asin(Mathf.Clamp(step.normalized.y, -.65f, .85f)) * Mathf.Rad2Deg;
                Quaternion target = Quaternion.LookRotation(flat) * Quaternion.Euler(-pitch, 0, 0);
                m_heading = Quaternion.RotateTowards(m_heading, target, 540f * dt);
            }

            m_weight = Mathf.MoveTowards(m_weight, 1f, dt * 5f);
            m_phase += dt * m_cyclesPerSecond * 2f * Mathf.PI;
            Pose(m_heading, m_phase, m_weight);
            if (Time.time >= m_nextCry && m_voice && !m_voice.isPlaying && m_cries.Length > 0)
            {
                int index = m_random.Next(m_cries.Length);
                if (index == m_lastCry) index = (index + 1) % m_cries.Length;
                m_lastCry = index;
                m_voice.pitch = .88f + .22f * (float)m_random.NextDouble();
                m_voice.clip = m_cries[index];
                m_voice.Play();
                m_nextCry = Time.time + m_voice.clip.length / m_voice.pitch +
                    Mathf.Lerp(m_pauseSeconds.x, m_pauseSeconds.y, (float)m_random.NextDouble());
            }
        }

        private void Pose(Quaternion heading, float phase, float weight)
        {
            float lean = m_lean + 5f * Mathf.Sin(.71f * phase);
            float bank = 13f * Mathf.Sin(.49f * phase) + 4f * Mathf.Sin(phase);
            Quaternion tilt = heading * Quaternion.Euler(lean, 0, bank);
            m_model.rotation = Quaternion.Slerp(transform.rotation, tilt, weight);

            // Keep the torso near the hitbox centre while pitching the entire pack and its exhausts.
            Vector3 pivot = Vector3.up * (1.36f * m_model.localScale.y);
            m_model.localPosition = m_origin + pivot - m_model.localRotation * pivot;
            m_head.rotation = Quaternion.Slerp(transform.rotation, heading * Quaternion.Euler(0, 0, bank * .32f), weight);
            // Counter-rotate around the helmet centre to clear the pack with the swept tail.
            Vector3 centre = Vector3.up * .5f;
            Vector3 extension = new Vector3(0, .17f, .13f) * Mathf.Clamp01(lean / 53f);
            m_head.localPosition = m_neck + centre - m_head.localRotation * centre + extension * weight;

            Wave(m_leftShoulder, m_leftElbow, -1f, phase, weight * m_flail);
            Wave(m_rightShoulder, m_rightElbow, 1f, phase * 1.13f + 2.45f, weight * m_flail);
        }

        private static void Wave(Transform shoulder, Transform elbow, float side, float t, float amount)
        {
            float swing = 69f * Mathf.Sin(t) + 18f * Mathf.Sin(2.31f * t);
            float reach = 23f + 31f * Mathf.Cos(t * .83f);
            shoulder.localRotation = Quaternion.Euler(swing * amount, side * 12f * Mathf.Sin(t) * amount, side * reach * amount);
            elbow.localRotation = Quaternion.Euler(46f * Mathf.Sin(t - .84f) * amount, 0,
                side * (18f + 34f * Mathf.Sin(t * 1.42f)) * amount);
        }

        private void OnDisable() => ResetFlight();

        private void ResetFlight()
        {
            if (!m_active) return;
            m_active = false;
            m_weight = 0;
            if (m_voice) m_voice.Stop();
            Pose(transform.rotation, 0, 0);
        }
    }
}
