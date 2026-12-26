using Steamworks;
using UnityEngine;

namespace CouchGuys.Networking
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProximityVoiceOutput : MonoBehaviour
    {
        [SerializeField] private AudioSource m_source;
        [SerializeField, Range(20, 120)] private int m_bufferMilliseconds = 60;
        private const int Rate = 24000;
        private readonly object m_lock = new();
        private readonly float[] m_samples = new float[Rate / 3];
        private byte[] m_pcm;
        private AudioClip m_carrier;
        private int m_read, m_count;
        private double m_fraction, m_step;
        private bool m_ready;
        private float m_lastPacket;
        public bool Active { get; private set; }

        public bool Enqueue(byte[] packet, float volume)
        {
            if (!isActiveAndEnabled || m_source == null) return false;
            m_pcm ??= new byte[Rate * 2];
            var result = SteamUser.DecompressVoice(packet, (uint)packet.Length, m_pcm,
                (uint)m_pcm.Length, out uint bytes, Rate);
            if (result != EVoiceResult.k_EVoiceResultOK || bytes < 2) return false;

            int size = (int)bytes / 2;
            if (size > m_samples.Length) return false;
            int outputRate = AudioSettings.outputSampleRate;
            if (outputRate <= 0) return false;
            QueuePcm(size, outputRate);
            m_lastPacket = Time.unscaledTime;
            SetVolume(volume);
            if (!Active || !m_source.isPlaying)
            {
                // A looping mono carrier keeps Unity's 3D panning while the audio
                // thread fills each DSP block directly, without stream read-ahead.
                if (m_carrier == null) m_carrier = AudioClip.Create("Steam voice", 1024, 1, outputRate, false);
                m_source.clip = m_carrier;
                m_source.Play();
                Active = true;
            }
            return true;
        }

        private void QueuePcm(int size, int outputRate)
        {
            lock (m_lock)
            {
                m_step = (double)Rate / outputRate;
                // Drop backlog on a hitch instead of playing old conversation.
                if (m_count + size > m_samples.Length) Flush();
                int write = (m_read + m_count) % m_samples.Length;
                for (int i = 0; i < size; ++i)
                {
                    short sample = (short)(m_pcm[2*i] | m_pcm[2*i+1] << 8);
                    m_samples[write] = sample / 32768f;
                    write = (write + 1) % m_samples.Length;
                }
                m_count += size;
                if (m_count >= Rate * m_bufferMilliseconds / 1000) m_ready = true;
            }
        }

        public void SetVolume(float volume) => m_source.volume = volume;

        private void Update()
        {
            if (!Active) return;
            float idle = Time.unscaledTime - m_lastPacket;
            if (idle > .5f) Clear();
            else if (idle > .08f)
            {
                // Release a short final syllable even below the prebuffer threshold.
                lock (m_lock) m_ready = m_count > 0;
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            System.Array.Clear(data, 0, data.Length);
            lock (m_lock)
            {
                if (!m_ready) return;
                for (int i = 0; i < data.Length; i += channels)
                {
                    float a = m_samples[m_read];
                    float b = m_count > 1 ? m_samples[(m_read + 1) % m_samples.Length] : a;
                    float value = a + (b - a) * (float)m_fraction;
                    for (int c = 0; c < channels; c++) data[i + c] = value;
                    m_fraction += m_step;
                    int advance = (int)m_fraction;
                    if (advance >= m_count) { Flush(); break; }
                    m_fraction -= advance;
                    m_read = (m_read + advance) % m_samples.Length;
                    m_count -= advance;
                }
            }
        }

        private void Flush()
        {
            m_read = m_count = 0;
            m_fraction = 0;
            m_ready = false;
        }

        public void Clear()
        {
            if (Active && m_source != null) m_source.Stop();
            Active = false;
            lock (m_lock) Flush();
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            if (m_carrier != null) Destroy(m_carrier);
        }
    }
}
