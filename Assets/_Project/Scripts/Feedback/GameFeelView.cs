using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Feedback
{
    /// <summary>Non-blocking saved overlay, instantiated only for the owning client.</summary>
    public sealed class GameFeelView : MonoBehaviour
    {
        [SerializeField] private Image[] m_damageEdges; // top, right, bottom, left
        [SerializeField] private Image[] m_speedStreaks;
        [SerializeField] private AudioSource m_impactAudio, m_windAudio;
        private readonly float[] m_flashes = new float[4];
        private GameFeelSettings m_settings;

        public void Configure(GameFeelSettings settings)
        {
            m_settings = settings;
            m_windAudio.clip = settings.WindLoop;
            SetDriving(0f, 0f);
            for (int i = 0; i < m_damageEdges.Length; i++) SetAlpha(m_damageEdges[i], 0f);
        }

        public void Damage(Vector3 localSource, float severity)
        {
            float x = localSource.x, forward = localSource.z;
            float normalizer = Mathf.Max(.001f, Mathf.Abs(x) + Mathf.Abs(forward));
            float strength = Mathf.Lerp(.3f, 1f, severity);
            m_flashes[0] = Mathf.Clamp01(m_flashes[0] + Mathf.Max(0f, forward) / normalizer * strength);
            m_flashes[1] = Mathf.Clamp01(m_flashes[1] + Mathf.Max(0f, x) / normalizer * strength);
            m_flashes[2] = Mathf.Clamp01(m_flashes[2] + Mathf.Max(0f, -forward) / normalizer * strength);
            m_flashes[3] = Mathf.Clamp01(m_flashes[3] + Mathf.Max(0f, -x) / normalizer * strength);
            PlayImpact(m_settings.DamageClip, Mathf.Lerp(.35f, .85f, severity));
        }

        public void PlayImpact(AudioClip clip, float volume)
        {
            if (clip != null && m_impactAudio != null) m_impactAudio.PlayOneShot(clip, volume);
        }

        public void SetDriving(float intensity, float streaks)
        {
            if (CouchGuys.UI.GameSettings.ReducedMotion) streaks = 0f;
            foreach (Image image in m_speedStreaks)
                SetAlpha(image, streaks * m_settings.MaximumStreakOpacity);
            m_windAudio.volume = intensity * m_settings.WindVolume;
            m_windAudio.pitch = Mathf.Lerp(.85f, 1.15f, intensity);
            if (intensity > .01f && m_windAudio.clip != null && !m_windAudio.isPlaying) m_windAudio.Play();
            if (intensity <= .01f && m_windAudio.isPlaying) m_windAudio.Stop();
        }


        private void Update()
        {
            if (m_settings == null) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < m_damageEdges.Length && i < 4; i++)
            {
                SetAlpha(m_damageEdges[i], m_flashes[i] * m_settings.EdgeFlashOpacity);
                m_flashes[i] = Mathf.MoveTowards(m_flashes[i], 0f, dt / Mathf.Max(.05f, m_settings.DamageFlashDuration));
            }
        }

        private static void SetAlpha(Image image, float alpha)
        {
            if (image == null) return;
            Color color = image.color;
            color.a = alpha;
            image.color = color;
        }
    }
}
