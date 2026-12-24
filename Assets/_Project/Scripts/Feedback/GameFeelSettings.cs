using UnityEngine;

namespace CouchGuys.Feedback
{
    [CreateAssetMenu(menuName = "Couch Guys/Game Feel")]
    public sealed class GameFeelSettings : ScriptableObject
    {
        [Header("Saved presentation assets")]
        public GameFeelView OverlayPrefab;
        public GameFeelWorldEffect CrashPrefab;
        public GameFeelWorldEffect DeliveryPrefab;
        public AudioClip DamageClip, LandingClip, WindLoop, CashTick, CashComplete;

        [Header("Local camera comfort")]
        [Range(0f, 2f)] public float CameraMotion = 1f;
        [Range(0f, 1f)] public float EdgeFlashOpacity = .65f;
        [Min(.05f)] public float DamageFlashDuration = .38f;
        [Min(0f)] public float DamageKickDegrees = 1.8f;
        [Min(0f)] public float CrashKickDegrees = 3f;
        [Min(0f)] public float JumpLift = .025f;
        [Min(0f)] public float MaximumLandingDip = .065f;
        [Min(.1f)] public float MinimumLandingSpeed = 2.5f;
        [Min(.1f)] public float FullLandingSpeed = 15f;

        [Header("Action camera reactions")]
        [Min(0f)] public float MaximumPositionOffset = .08f;
        [Min(0f)] public float MaximumAngleOffset = 3f;
        [Tooltip("Peak pitch for a pistol shot at full camera shake.")]
        [Min(0f)] public float WeaponKickDegrees = .6f;
        [Min(0f)] public float WeaponBump = .03f;
        [Range(0f, 3f)] public float HeavyShotFov = 1.5f;
        [Min(0f)] public float RailgunVibration = .006f;
        [Min(0f)] public float CouchImpactBump = .035f;
        [Min(.1f)] public float CouchImpactRange = 12f;
        [Min(.05f)] public float CouchImpactCooldown = .25f;
        [Min(0f)] public float ExplosionKickDegrees = 3.6f;
        [Min(0f)] public float ExplosionBump = .12f;
        [Range(0f, 1f)] public float ExplosionRumbleDegrees = .48f;
        [Range(.1f, 1f)] public float ExplosionRumbleSeconds = .45f;
        [Min(1f)] public float ExplosionRangeMultiplier = 3f;
        [Min(0f)] public float TraversalFovIncrease = 4f;
        [Min(.1f)] public float TraversalStartSpeed = 7f;
        [Min(.1f)] public float TraversalFullSpeed = 18f;
        [Min(0f)] public float DeliveryPullback = .07f;
        [Min(.1f)] public float DeliveryCameraDuration = .8f;
        [Min(.1f)] public float DeliveryCameraRange = 18f;

        [Header("Crash filtering (metres per second)")]
        [Min(.1f)] public float MinimumCrashSpeed = 3f;
        [Min(.1f)] public float FullCrashSpeed = 18f;
        [Min(.05f)] public float CrashCooldown = .3f;

        [Header("Driving")]
        [Min(0f)] public float MaximumFovIncrease = 4f;
        [Min(0f)] public float DriverExtraFov = 6f;
        [Range(0f, .5f)] public float DriverPullbackFraction = .18f;
        [Range(0f, .95f)] public float SpeedFeedbackStart = .4f;
        [Range(0f, .99f)] public float StreakStart = .48f;
        [Min(.1f)] public float FullAcceleration = 9f;
        [Range(0f, 1f)] public float MaximumStreakOpacity = .58f;
        [Range(0f, 1f)] public float WindVolume = .3f;
        [Min(.1f)] public float DrivingResponse = 3f;

        [Header("Delivery reward presentation")]
        [Min(.1f)] public float RewardCountDuration = .7f;
        [Min(1f)] public float DeliveryStampDuration = 2.4f;
    }
}
