using UnityEngine;
namespace CouchGuys.Gameplay.Sled
{
    [CreateAssetMenu(menuName = "Couch Guys/Gameplay/Sled Settings", fileName = "SledCarrySettings")]
    public sealed class SledSettings : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float m_movementSpeedMultiplier = 1f;
        [SerializeField, Min(0f), Tooltip("Extra acceleration in m/s² on a released sled at a ten-degree grade.")]
        private float m_downhillAcceleration = 6f;
        [SerializeField, Min(.1f), Tooltip("Downhill speed in m/s at which the extra acceleration fades out.")]
        private float m_downhillAssistSpeed = 16f;
        [SerializeField, Min(0f)] private float m_staminaDrainMultiplier = .05f;
        [SerializeField, Min(1)] private int m_maximumCargoItems = 4;
        [SerializeField, Min(.1f)] private float m_groundRecoveryHeight = 1.25f;
        [SerializeField, Min(.02f)] private float m_groundRecoveryInterval = .1f;
        public Vector3 DownhillAssist(float slopeAngle, Vector3 gravityAlongSlope, Vector3 velocity)
        {
            if (slopeAngle <= 3f || slopeAngle > 45f) return Vector3.zero;
            Vector3 downhill = gravityAlongSlope.normalized;
            float speed = Vector3.Dot(velocity, downhill);
            if (speed < 0f) return Vector3.zero;
            float grade = Mathf.InverseLerp(3f, 10f, slopeAngle);
            float fade = Mathf.InverseLerp(m_downhillAssistSpeed, m_downhillAssistSpeed * .75f, speed);
            return downhill * (m_downhillAcceleration * grade * fade);
        }

        public float GroundRecoveryHeight => Mathf.Max(.1f, m_groundRecoveryHeight);
        public float GroundRecoveryInterval => Mathf.Max(.02f, m_groundRecoveryInterval);
        public int MaximumCargoItems => Mathf.Max(1, m_maximumCargoItems);
        public float MovementSpeedMultiplier => Mathf.Max(.1f, m_movementSpeedMultiplier);
        public float StaminaDrainMultiplier => Mathf.Max(0f, m_staminaDrainMultiplier);
    }
}
