using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [CreateAssetMenu(menuName = "Couch Guys/Equipment/Jetpack")]
    public sealed class JetpackSettings : ScriptableObject
    {
        public const string ResourcesPath = "Equipment/Jetpack";
        [SerializeField] private GameObject m_pickupPrefab;
        [SerializeField] private Sprite m_slotIcon;
        [Tooltip("Saved looping 3D voice used while powered flight is active.")]
        [SerializeField] private AudioSource m_flightAudioPrefab;
        [Tooltip("Saved world-space exhaust effect, reused between thrust activations.")]
        [SerializeField] private JetpackSmoke m_smokePrefab;
        public JetpackSmoke SmokePrefab => m_smokePrefab;
        [Tooltip("Powered flight time before overheating. Remaining flight time recovers while thrust is off.")]
        [SerializeField, Min(.1f)] private float m_flightSeconds = 3f;
        [Tooltip("Full overheat lockout and time to recover a full flight allowance while thrust is off.")]
        [SerializeField, Min(0f)] private float m_cooldownSeconds = 4f;
        [Tooltip("Lifetime powered flight time. Cooldown never replenishes this fuel.")]
        [SerializeField, Min(.1f)] private float m_totalUsageSeconds = 30f;
        [Tooltip("Horizontal movement speed during powered flight, in units per second. Uses movement input in every direction.")]
        [SerializeField, Min(.1f)] private float m_horizontalSpeed = 10f;
        [Tooltip("Horizontal flight speed multiplier while carrying a couch. Also raises the carried couch's movement speed.")]
        [SerializeField, Range(.1f, 1f)] private float m_carryHorizontalMultiplier = .65f;
        [SerializeField, Min(.1f)] private float m_riseSpeed = 6f;
        [Tooltip("Rise speed multiplier while carrying a couch.")]
        [SerializeField, Range(.1f, 1f)] private float m_carryRiseMultiplier = .5f;
        [Tooltip("Maximum upward force contributed to a couch by an active jetpack grip.")]
        [SerializeField, Min(350f)] private float m_carryLiftForce = 700f;
        public float CarryRiseMultiplier => Mathf.Clamp(m_carryRiseMultiplier, .1f, 1f);
        public float CarryLiftForce => Mathf.Max(350f, m_carryLiftForce);
        public GameObject PickupPrefab => m_pickupPrefab;
        public Sprite SlotIcon => m_slotIcon;
        public AudioSource FlightAudioPrefab => m_flightAudioPrefab;
        public float FlightSeconds => Mathf.Max(.1f, m_flightSeconds);
        public float CooldownSeconds => Mathf.Max(0f, m_cooldownSeconds);
        public float TotalUsageSeconds => Mathf.Max(.1f, m_totalUsageSeconds);
        public float HorizontalSpeed => Mathf.Max(.1f, m_horizontalSpeed);
        public float CarryHorizontalMultiplier => Mathf.Clamp(m_carryHorizontalMultiplier, .1f, 1f);
        public float RiseSpeed => Mathf.Max(.1f, m_riseSpeed);
    }
}
