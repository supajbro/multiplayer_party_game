using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [CreateAssetMenu(menuName = "Couch Guys/Enemies/Grappler Thief")]
    public sealed class GrapplerThiefSettings : ScriptableObject
    {
        [Min(1f)] public float GrappleRange = 14f;
        [Min(1f)] public float PreferredDistance = 9f;
        [Min(0.1f)] public float AttackCooldown = 8f;
        [Range(0f, 100f)] public float MissChance = 40f;
        [Tooltip("Delay before a ready shot. Zero fires immediately.")]
        [Min(0f)] public float AimWindup = 0f;
        [Tooltip("Final part of the wind-up during which the shot no longer follows its target.")]
        [Min(0.05f)] public float AimCommitLead = .35f;
        [Min(.1f)] public float RewindDuration = 1.2f;
        [Min(0.1f)] public float HoldDuration = 0.5f;
        [Min(0f)] public float ThrowHorizontalVelocity = 12f;
        [Min(0f)] public float ThrowUpwardVelocity = 5f;
        [Range(0f, 30f)] public float LateralVariationDegrees = 12f;
        [Min(0.1f)] public float TargetEvaluationInterval = 1f;
        [Tooltip("Protection after a grapple ends, shared by all Grappler Thieves.")]
        [Min(1f)] public float PlayerRecoveryTime = 4f;
        [Min(0f)] public float PullAcceleration = 18f;
        [Min(0f)] public float PullSpeed = 3f;
        [Min(0.1f)] public float MomentumDuration = 3f;
        [Min(0f)] public float AirDrag = 1.5f;
        public LayerMask HitMask = ~0;

        [Header("Ground grapple approach")]
        public bool GroundApproachEnabled = true;
        [Tooltip("Start ground grappling beyond this distance. Always stays outside the preferred fighting distance.")]
        [Min(1f)] public float GroundApproachStartDistance = 22f;
        [Min(1f)] public float GroundApproachRange = 18f;
        [Min(1f)] public float GroundApproachSpeed = 18f;
        [Min(1f)] public float GroundApproachAcceleration = 70f;
        [Min(0.1f)] public float GroundApproachCooldown = 2f;
        [Min(0.1f)] public float GroundApproachMaxDuration = 2f;
        [Tooltip("Solid ground surfaces the travel grapple can attach to. Moving rigidbodies are excluded.")]
        public LayerMask GroundApproachMask = ~0;

        public Vector3 CalculateThrowVelocity(Vector3 player, Vector3 couch, Vector3 fallback, float variation)
        {
            Vector3 away = Vector3.ProjectOnPlane(player - couch, Vector3.up);
            if (away.sqrMagnitude < 0.001f) away = Vector3.ProjectOnPlane(fallback, Vector3.up);
            if (away.sqrMagnitude < 0.001f) away = Vector3.forward;
            away = Quaternion.AngleAxis(Mathf.Clamp(variation, -LateralVariationDegrees,
                LateralVariationDegrees), Vector3.up) * away.normalized;
            return away * ThrowHorizontalVelocity + Vector3.up * ThrowUpwardVelocity;
        }
    }
}
