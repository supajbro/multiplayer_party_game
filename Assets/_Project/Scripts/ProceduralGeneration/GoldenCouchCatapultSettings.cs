using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [CreateAssetMenu(menuName = "Couch Guys/Golden Couch Catapult Settings")]
    public sealed class GoldenCouchCatapultSettings : ScriptableObject
    {
        [SerializeField] private GameObject m_prefab;
        [Header("Cycle (seconds)")]
        [SerializeField, Min(1f)] private float m_minimumInterval = 8f;
        [SerializeField, Min(1f)] private float m_maximumInterval = 14f;
        [SerializeField, Min(.2f)] private float m_warningSeconds = 2f;
        [SerializeField, Min(.2f)] private float m_launchSeconds = .6f;
        [SerializeField, Min(.2f)] private float m_resetSeconds = 1.5f;
        [Header("Ballistics")]
        [Tooltip("Horizontal range on level ground. Hills and collisions change the landing point.")]
        [SerializeField, Min(1f)] private float m_minimumDistance = 22f;
        [SerializeField, Min(1f)] private float m_maximumDistance = 36f;
        [SerializeField, Range(20f, 60f)] private float m_minimumAngle = 35f;
        [SerializeField, Range(20f, 60f)] private float m_maximumAngle = 55f;
        [SerializeField, Min(.1f)] private float m_playerCooldown = 4f;
        public GameObject Prefab => m_prefab;
        public float MinimumInterval => Mathf.Max(1f, m_minimumInterval);
        public float MaximumInterval => Mathf.Max(MinimumInterval, m_maximumInterval);
        public float WarningSeconds => Mathf.Max(.2f, m_warningSeconds);
        public float LaunchSeconds => Mathf.Max(.2f, m_launchSeconds);
        public float ResetSeconds => Mathf.Max(.2f, m_resetSeconds);
        public float PlayerCooldown => Mathf.Max(.1f, m_playerCooldown);
        public float Distance(float random) => Mathf.Lerp(Mathf.Max(1f,m_minimumDistance), Mathf.Max(m_minimumDistance,m_maximumDistance),random);
        public float Angle(float random) => Mathf.Lerp(Mathf.Clamp(m_minimumAngle,20f,60f), Mathf.Clamp(Mathf.Max(m_minimumAngle,m_maximumAngle),20f,60f),random);
        public static Vector3 CalculateVelocity(float distance, float angle, float heading, float gravity, float launchHeight = 0f)
        {
            float g = Mathf.Max(.1f, -gravity), tangent = Mathf.Tan(angle * Mathf.Deg2Rad);
            float range=Mathf.Max(1f,distance);
            float horizontal=Mathf.Sqrt(g*range*range/(2f*(Mathf.Max(0f,launchHeight)+range*tangent)));
            return Quaternion.Euler(0f,heading,0f) * Vector3.forward * horizontal + Vector3.up*(horizontal*tangent);
        }
    }
}
