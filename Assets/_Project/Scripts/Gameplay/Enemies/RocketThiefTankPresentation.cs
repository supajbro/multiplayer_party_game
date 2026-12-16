using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    /// <summary>Articulation only; attack decisions and replication remain on the existing thief systems.</summary>
    [DisallowMultipleComponent]
    public sealed class RocketThiefTankPresentation : MonoBehaviour
    {
        [SerializeField] private ThreatTelegraph m_telegraph;
        [SerializeField] private ThiefHealth m_health;
        [SerializeField] private Transform m_yaw;
        [SerializeField] private Transform m_pitch;
        [SerializeField, Min(1f)] private float m_aimSpeed = 180f;
        [SerializeField, Range(-85f, 0f)] private float m_minPitch = -45f;
        [SerializeField, Range(0f, 85f)] private float m_maxPitch = 35f;

        private void LateUpdate()
        {
            if (m_yaw == null || m_pitch == null ||
                m_health != null && (!m_health.IsAlive || m_health.IsBeingKnockedBack)) return;
            bool aiming = m_telegraph != null && (m_telegraph.IsPreparing ||
                m_telegraph.Phase == ThreatAttackPhase.Committed || m_telegraph.IsRecovering);
            if (aiming) AimAt(m_telegraph.AimPoint, Time.deltaTime);
            else
            {
                m_yaw.localRotation = Quaternion.RotateTowards(m_yaw.localRotation, Quaternion.identity, m_aimSpeed * Time.deltaTime);
                m_pitch.localRotation = Quaternion.RotateTowards(m_pitch.localRotation, Quaternion.identity, m_aimSpeed * Time.deltaTime);
            }
        }

        private void AimAt(Vector3 point, float deltaTime)
        {
            Vector3 local = m_yaw.parent.InverseTransformDirection(point - m_yaw.position);
            if (local.sqrMagnitude < .0001f) return;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            m_yaw.localRotation = Quaternion.RotateTowards(m_yaw.localRotation,
                Quaternion.Euler(0f, yaw, 0f), m_aimSpeed * deltaTime);
            local = m_yaw.InverseTransformDirection(point - m_pitch.position);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg,
                m_minPitch, m_maxPitch);
            m_pitch.localRotation = Quaternion.RotateTowards(m_pitch.localRotation,
                Quaternion.Euler(pitch, 0f, 0f), m_aimSpeed * deltaTime);
        }
    }
}
