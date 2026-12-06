using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Saved local effects; the server sends a choice so observers see the same explosion.</summary>
    [CreateAssetMenu(menuName = "Couch Guys/Effects/Explosion VFX Set")]
    public sealed class ExplosionVfxSet : ScriptableObject
    {
        [SerializeField] private GameObject[] m_prefabs;
        [SerializeField, Min(.1f), Tooltip("Seconds before the entire spawned effect is removed.")]
        private float m_lifetime = 12f;
        [SerializeField, Min(.1f), Tooltip("Radius of the main explosion particle at the prefab's authored scale (half its diameter).")]
        private float m_referenceRadius = 5f;
        [SerializeField, Min(.01f), Tooltip("Additional visual size multiplier. Keep at 1 for rockets so visuals follow the damage radius.")]
        private float m_sizeMultiplier = 1f;

        public int ChooseIndex() => m_prefabs != null && m_prefabs.Length > 0
            ? Random.Range(0, m_prefabs.Length) : -1;

        public void Play(int index, Vector3 position, float radius)
        {
            if (m_prefabs == null || index < 0 || index >= m_prefabs.Length || m_prefabs[index] == null)
                return;

            // Instantiate the saved hierarchy, including its particles, light and animation.
            GameObject effect = Instantiate(m_prefabs[index], position, Quaternion.identity);
            effect.transform.localScale *= Mathf.Max(.01f, radius) / Mathf.Max(.1f, m_referenceRadius)
                * Mathf.Max(.01f, m_sizeMultiplier);
            Destroy(effect, Mathf.Max(.1f, m_lifetime));
        }
    }
}
