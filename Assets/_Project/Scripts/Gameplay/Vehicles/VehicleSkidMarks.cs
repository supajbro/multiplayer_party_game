using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    [System.Serializable]
    internal sealed class VehicleSkidMarks
    {
        [SerializeField] private TrailRenderer[] m_trails = System.Array.Empty<TrailRenderer>();
        [SerializeField, Min(0f)] private float m_maxGroundDistance = .85f;
        [SerializeField, Min(0f)] private float m_minSpeed = 5f;
        [SerializeField, Min(0f)] private float m_turnRate = 32f;
        [SerializeField, Min(0f)] private float m_sideSpeed = 2.5f;

        private readonly RaycastHit[] m_hits = new RaycastHit[16];
        private Vector3[] m_offsets;
        private Vector3 m_previousPosition;
        private float m_previousYaw, m_speed, m_turn;
        private bool m_sampled;

        public void Update(Transform vehicle, bool running, float dt)
        {
            if (m_trails.Length == 0 || dt <= 0f) return;

            // Sample the displayed pose so kinematic network observers see the same effect.
            Vector3 delta = vehicle.position - m_previousPosition;
            float yaw = vehicle.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(m_previousYaw, yaw) / dt;
            m_previousPosition = vehicle.position;
            m_previousYaw = yaw;

            if (!running || vehicle.up.y < .5f || !m_sampled || delta.sqrMagnitude > 25f)
            {
                StopEmitting();
                m_sampled = running;
                m_speed = m_turn = 0f;
                return;
            }

            delta.y = 0f;
            Vector3 velocity = delta / dt;
            float blend = 1f - Mathf.Exp(-8f * dt);
            m_speed = Mathf.Lerp(m_speed, Mathf.Min(30f, velocity.magnitude), blend);
            m_turn = Mathf.Lerp(m_turn, Mathf.Clamp(yawRate, -120f, 120f), blend);
            if (m_speed <= m_minSpeed || (Mathf.Abs(m_turn) <= m_turnRate &&
                Mathf.Abs(Vector3.Dot(velocity, vehicle.right)) <= m_sideSpeed))
            {
                StopEmitting();
                return;
            }

            if (m_offsets == null || m_offsets.Length != m_trails.Length)
            {
                m_offsets = new Vector3[m_trails.Length];
                for (int i = 0; i < m_trails.Length; i++)
                    if (m_trails[i] != null) m_offsets[i] = m_trails[i].transform.localPosition;
            }

            for (int index = 0; index < m_trails.Length; index++)
            {
                var trail = m_trails[index];
                if (trail == null) continue;
                // The two rear contacts can sit at different heights on a bank or curb.
                Vector3 origin = vehicle.TransformPoint(m_offsets[index]) + Vector3.up * .5f;
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, m_hits, m_maxGroundDistance + .5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float closest = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    var hit = m_hits[i];
                    if (hit.distance >= closest || hit.normal.y <= .5f || hit.rigidbody != null) continue;
                    closest = hit.distance;
                }

                if (closest < float.PositiveInfinity)
                    trail.transform.position = origin + Vector3.up * (.025f - closest);
                trail.emitting = closest < float.PositiveInfinity;
            }
        }

        private void StopEmitting()
        {
            foreach (var trail in m_trails)
                if (trail != null) trail.emitting = false;
        }

        public void Clear()
        {
            m_sampled = false;
            StopEmitting();
            foreach (var trail in m_trails)
                if (trail != null) trail.Clear();
        }
    }
}
