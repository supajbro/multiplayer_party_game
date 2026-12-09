using UnityEngine;

namespace CouchGuys.Gameplay.Gnomes
{
    // Local presentation follows the replicated gnome transform; particles need no network messages.
    public sealed class GnomeRunSmoke : MonoBehaviour
    {
        [SerializeField] private ParticleSystem m_puffs;
        [SerializeField, Min(.05f)] private float m_metresPerPuff = .32f;
        [SerializeField, Min(0f)] private float m_minimumSpeed = .4f;
        [SerializeField, Min(0f)] private float m_rearwardDrift = .22f;
        [SerializeField, Min(0f)] private float m_riseSpeed = .08f;
        [SerializeField, Min(.1f)] private float m_teleportDistance = 3f;
        [SerializeField, Range(1, 12)] private int m_maxPuffsPerFrame = 4;
        private Vector3 m_previous;
        private bool m_hasPrevious, m_running;
        private float m_pendingDistance;

        public void Present(bool running) => m_running = running;

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            Vector3 displacement = position - m_previous;
            Vector3 previous = m_previous;
            bool continuous = m_hasPrevious && displacement.sqrMagnitude < m_teleportDistance * m_teleportDistance;
            m_previous = position;
            m_hasPrevious = true;
            Vector3 horizontal = Vector3.ProjectOnPlane(displacement, Vector3.up);
            float distance = horizontal.magnitude;
            if (m_puffs == null || !m_running || !continuous || Time.deltaTime <= 0f || distance / Time.deltaTime < m_minimumSpeed)
            { m_pendingDistance = 0f; return; }

            float spacing = Mathf.Max(.05f, m_metresPerPuff);
            float first = spacing - m_pendingDistance;
            m_pendingDistance += distance;
            int count = Mathf.Min(m_maxPuffsPerFrame, Mathf.FloorToInt(m_pendingDistance / spacing));
            if (count == 0) return;
            if (!m_puffs.isPlaying) m_puffs.Play(false);
            Vector3 velocity = -horizontal.normalized * m_rearwardDrift + Vector3.up * m_riseSpeed;
            for (int i = 0; i < count; i++)
            {
                var puff = new ParticleSystem.EmitParams
                {
                    position = Vector3.Lerp(previous, position, Mathf.Clamp01((first + i * spacing) / distance)),
                    velocity = velocity
                };
                m_puffs.Emit(puff, 1);
            }
            // Discard excess after a hitch, avoiding a large burst on the next frame.
            m_pendingDistance %= spacing;
        }

        private void OnDisable()
        {
            m_running = m_hasPrevious = false;
            m_pendingDistance = 0f;
            if (m_puffs != null) m_puffs.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
