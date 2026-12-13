using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Couch Guys/Weapons/Weapon Surface")]
    public sealed class WeaponSurface : MonoBehaviour
    {
        [SerializeField, Tooltip("Impact presentation for colliders on this object and its children. Wall is suitable for concrete and asphalt; Terrain for soil and grass.")]
        private WeaponImpactSurface m_surface = WeaponImpactSurface.Wall;
        public WeaponImpactSurface Surface => m_surface;
    }
}
