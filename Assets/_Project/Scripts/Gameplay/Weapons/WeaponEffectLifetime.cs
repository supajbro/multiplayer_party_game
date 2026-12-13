using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [DisallowMultipleComponent]
    public sealed class WeaponEffectLifetime : MonoBehaviour
    {
        [SerializeField, Min(.05f), Tooltip("Seconds before this effect returns to the pool. Include the longest particle delay and lifetime.")]
        private float m_lifetime = 1.2f;
        public float Lifetime => Mathf.Max(.05f, m_lifetime);
    }
}
