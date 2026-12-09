using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [CreateAssetMenu(menuName = "Couch Guys/Weapons/Gnome Railgun")]
    public sealed class GnomeRailgunSettings : ScriptableObject
    {
        public const string ResourcesPath = "Weapons/GnomeRailgun";
        [SerializeField] private WeaponDefinition m_weapon = WeaponDefinition.CreateGnomeRailgun();
        [SerializeField] private GameObject m_equippedPrefab;
        [SerializeField] private GameObject m_pickupPrefab;
        [SerializeField] private RailgunPulse m_pulsePrefab;
        [SerializeField] private Sprite m_slotIcon;
        [Header("Sustained beam (per second)")]
        [SerializeField, Min(.01f)] private float m_energyDrainPerSecond = 20f;
        [SerializeField, Min(.01f)] private float m_heatPerSecond = 36f;
        [SerializeField, Min(0f)] private float m_damagePerSecond = 180f;
        public float EnergyDrainPerSecond => Mathf.Max(.01f, m_energyDrainPerSecond);
        public float HeatPerSecond => Mathf.Max(.01f, m_heatPerSecond);
        public float DamagePerSecond => Mathf.Max(0f, m_damagePerSecond);
        public WeaponDefinition Weapon => m_weapon;
        public GameObject EquippedPrefab => m_equippedPrefab;
        public GameObject PickupPrefab => m_pickupPrefab;
        public RailgunPulse PulsePrefab => m_pulsePrefab;
        public Sprite SlotIcon => m_slotIcon;
    }
}
