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
        public WeaponDefinition Weapon => m_weapon;
        public GameObject EquippedPrefab => m_equippedPrefab;
        public GameObject PickupPrefab => m_pickupPrefab;
        public RailgunPulse PulsePrefab => m_pulsePrefab;
        public Sprite SlotIcon => m_slotIcon;
    }
}
