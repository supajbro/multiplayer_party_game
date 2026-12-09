using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    // Presentation only. The controller supplies the existing replicated thrust state.
    public sealed class JetpackSmoke : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] m_exhausts;
        private bool m_emitting;
        private Transform m_mount;

        public void Follow(Transform mount)
        {
            m_mount = mount;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (m_mount == null) return;
            transform.SetPositionAndRotation(m_mount.position, m_mount.rotation);
            Vector3 scale = m_mount.lossyScale;
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(scale.x / parentScale.x,
                scale.y / parentScale.y, scale.z / parentScale.z);
        }

        public void Present(bool thrusting)
        {
            if (m_emitting == thrusting) return;
            m_emitting = thrusting;
            foreach (var exhaust in m_exhausts)
            {
                if (exhaust == null) continue;
                if (thrusting) exhaust.Play(false);
                else exhaust.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void OnDisable() => Present(false);
    }
}
