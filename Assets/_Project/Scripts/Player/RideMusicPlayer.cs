using UnityEngine;

namespace CouchGuys.Player
{
    // Owned by the local rider so the fade can finish even after a vehicle despawns.
    internal sealed class RideMusicPlayer
    {
        private AudioSource m_source, m_prefab;
        private float m_fade, m_volume, m_fadeOut;

        internal float Level => Mathf.SmoothStep(0f, 1f, m_fade);

        internal void Tick(Transform rider, AudioSource prefab, float volume, float fadeIn, float fadeOut)
        {
            bool riding = prefab != null && prefab.clip != null && volume > 0f;
            if (riding)
            {
                // Keep the playhead and reverse the fade on a quick re-entry or seat change.
                if (m_prefab != prefab) Stop();
                m_prefab = prefab;
                m_volume = volume;
                m_fadeOut = fadeOut;
                if (m_source == null)
                {
                    m_source = Object.Instantiate(prefab, rider);
                    m_source.volume = 0f;
                    m_source.Play();
                }
            }

            if (m_source == null) return;
            float duration = riding ? fadeIn : m_fadeOut;
            m_fade = Mathf.MoveTowards(m_fade, riding ? 1f : 0f,
                duration > 0f ? Time.unscaledDeltaTime / duration : 1f);
            m_source.volume = m_volume * CouchGuys.UI.GameSettings.MusicGain * Level;
            if (!riding && m_fade <= 0f) Stop();
        }

        internal void Stop()
        {
            if (m_source != null)
            {
                m_source.Stop();
                Object.Destroy(m_source.gameObject);
            }
            m_source = null;
            m_prefab = null;
            m_fade = 0f;
        }
    }
}
