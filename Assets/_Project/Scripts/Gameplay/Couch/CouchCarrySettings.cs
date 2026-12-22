using UnityEngine;

namespace CouchGuys.Gameplay.Couch
{
    /// <summary>Designer-facing limits for the couch carrying system.</summary>
    [CreateAssetMenu(
        menuName = "Couch Guys/Gameplay/Couch Carry Settings",
        fileName = "CouchCarrySettings")]
    public sealed class CouchCarrySettings : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float m_maxCarryDistance = 1f;
        [SerializeField, InspectorName("1 Player Move Speed"), Min(0.1f)]
        private float m_onePlayerMoveSpeed = 2.5f;
        [SerializeField, InspectorName("2 Player Move Speed"), Min(0.1f)]
        private float m_twoPlayerMoveSpeed = 3.5f;
        [SerializeField, InspectorName("3 Player Move Speed"), Min(0.1f)]
        private float m_threePlayerMoveSpeed = 4.5f;
        [SerializeField, InspectorName("4 Player Move Speed"), Min(0.1f)]
        private float m_fourPlayerMoveSpeed = 5.5f;

        [SerializeField, Min(1f), Tooltip("Carry speed multiplier when everyone sprints. Each sprinting carrier contributes an equal share of the bonus.")]
        private float m_sprintSpeedMultiplier = 1.25f;

        [SerializeField, Range(0f, 1f), Tooltip("Fraction of carry speed lost by an exhausted player.")]
        private float m_exhaustedSpeedReduction = 0.75f;

        [Header("Couch tricks")]
        [SerializeField, Min(.1f)] private float m_spinDelay = .55f;
        [SerializeField, Range(45f, 270f)] private float m_spinDegreesPerSecond = 185f;
        [SerializeField, Min(.1f)] private float m_spinRampSeconds = 1.4f;
        [SerializeField, Range(.1f, 1f)] private float m_ramSpeedFraction = .62f;
        [SerializeField, Min(0f)] private float m_impactForce = 8f;
        [SerializeField, Min(0f)] private float m_rogueCarRamDamage = 40f;
        [SerializeField, Min(.1f)] private float m_hitCooldown = .85f;

        internal float SpinDelay => m_spinDelay;
        internal float SpinSpeed => m_spinDegreesPerSecond * Mathf.Deg2Rad;
        internal float SpinRampSeconds => m_spinRampSeconds;
        internal float RamSpeedFraction => m_ramSpeedFraction;
        internal float ImpactForce => m_impactForce;
        internal float RogueCarRamDamage => m_rogueCarRamDamage;
        internal float HitCooldown => m_hitCooldown;

        public float ExhaustedSpeedMultiplier => 1f - Mathf.Clamp01(m_exhaustedSpeedReduction);
        public float MaxCarryDistance => m_maxCarryDistance;
        public float SprintSpeedMultiplier => Mathf.Max(1f, m_sprintSpeedMultiplier);

        public float GetSprintSpeedMultiplier(int sprintingCarrierCount, int carrierCount)
        {
            return carrierCount > 0
                ? Mathf.Lerp(1f, SprintSpeedMultiplier, Mathf.Clamp01((float)sprintingCarrierCount / carrierCount))
                : 1f;
        }

        public float GetMoveSpeed(int carrierCount)
        {
            return Mathf.Clamp(carrierCount, 1, CouchCarryController.MaximumCarryPoints) switch
            {
                1 => m_onePlayerMoveSpeed,
                2 => m_twoPlayerMoveSpeed,
                3 => m_threePlayerMoveSpeed,
                _ => m_fourPlayerMoveSpeed
            };
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            m_maxCarryDistance = Mathf.Max(0.1f, m_maxCarryDistance);
            m_onePlayerMoveSpeed = Mathf.Max(0.1f, m_onePlayerMoveSpeed);
            m_twoPlayerMoveSpeed = Mathf.Max(0.1f, m_twoPlayerMoveSpeed);
            m_threePlayerMoveSpeed = Mathf.Max(0.1f, m_threePlayerMoveSpeed);
            m_fourPlayerMoveSpeed = Mathf.Max(0.1f, m_fourPlayerMoveSpeed);
            m_sprintSpeedMultiplier = Mathf.Max(1f, m_sprintSpeedMultiplier);
        }
#endif
    }
}
