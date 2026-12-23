using UnityEngine;

namespace CouchGuys.Feedback
{
    /// <summary>Only plays authored particles and audio; never builds presentation at runtime.</summary>
    public sealed class GameFeelWorldEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] m_particles;
        [SerializeField] private int[] m_burstCounts;
        [SerializeField] private AudioSource m_audio;
        [SerializeField, Min(.1f)] private float m_lifetime = 3f;

        public static void Play(GameFeelWorldEffect prefab, Vector3 position, Vector3 normal, float strength)
        {
            if (prefab == null) return;
            var item = LocalEffectPool.RentWorld(prefab.gameObject, position, Quaternion.LookRotation(
                normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up), prefab.transform.localScale);
            var effect = item.Object.GetComponent<GameFeelWorldEffect>();
            if (effect.m_audio != null) effect.m_audio.volume = prefab.m_audio.volume;
            effect.Emit(strength);
            item.ReturnAfter(effect.m_lifetime);
        }

        public void Play(float strength)
        {
            Emit(strength);
            Destroy(gameObject, m_lifetime);
        }

        private void Emit(float strength)
        {
            strength = Mathf.Clamp01(strength);
            for (int i = 0; i < m_particles.Length; i++)
                if (m_particles[i] != null)
                    m_particles[i].Emit(Mathf.Max(1, Mathf.RoundToInt(
                        (i < m_burstCounts.Length ? m_burstCounts[i] : 12) * Mathf.Lerp(.3f, 1f, strength))));
            if (m_audio != null && m_audio.clip != null)
            {
                m_audio.volume *= Mathf.Lerp(.35f, 1f, strength);
                m_audio.pitch = Random.Range(.94f, 1.06f);
                m_audio.Play();
            }
        }
    }
}
