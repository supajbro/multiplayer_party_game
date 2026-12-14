using UnityEngine;

namespace CouchGuys.Player
{
    [CreateAssetMenu(menuName = "Couch Guys/Gameplay/Player Speed Boost Settings", fileName = "PlayerSpeedBoostSettings")]
    public sealed class PlayerSpeedBoostSettings : ScriptableObject
    {
        [SerializeField, Min(.1f), Tooltip("Boost duration in seconds.")]
        private float m_duration = 180f;
        [SerializeField, Min(1f)] private float m_speedMultiplier = 2f;
        [SerializeField, Min(1f)] private float m_jumpHeightMultiplier = 2f;

        public float Duration => Mathf.Max(.1f, m_duration);
        public float SpeedMultiplier => Mathf.Max(1f, m_speedMultiplier);
        public float JumpHeightMultiplier => Mathf.Max(1f, m_jumpHeightMultiplier);
    }
}
