using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Local, reusable voices. Network events are owned by the vehicle controllers.</summary>
    [DisallowMultipleComponent]
    public sealed class VehicleAudioEmitter : MonoBehaviour
    {
        [SerializeField] private AudioClip m_engineClip;
        [SerializeField] private AudioClip m_splatClip;
        [SerializeField] private AudioClip m_hornClip;
        [SerializeField, Range(0f, 1f)] private float m_engineVolume = 0.65f;
        [SerializeField, Min(0.1f)] private float m_minDistance = 3f;
        [SerializeField, Min(0.1f)] private float m_maxDistance = 30f;

        [Header("Speed-Driven Engine Loop")]
        [SerializeField, Tooltip("Saved loop source. Set the clip and spatial distances on this AudioSource.")]
        private AudioSource m_engineLoopSource;
        [SerializeField, Tooltip("Engine pitch by fraction of maximum forward speed.")]
        private AnimationCurve m_enginePitchBySpeed = AnimationCurve.Linear(0f, 0.75f, 1f, 1.35f);
        [SerializeField, Tooltip("Engine volume by fraction of maximum forward speed.")]
        private AnimationCurve m_engineVolumeBySpeed = AnimationCurve.Linear(0f, 0.20f, 1f, 1f);
        [SerializeField, Min(0.01f), Tooltip("Pitch and volume response rate, in inverse seconds.")]
        private float m_engineInterpolationSpeed = 8f;

        [Header("Acceleration response")]
        [SerializeField, Range(0f, .4f)] private float m_accelerationPitchBoost = .12f;
        [SerializeField, Range(0f, .5f)] private float m_accelerationVolumeBoost = .18f;
        private float m_previousSpeedFraction;
        private bool m_engineSpeedInitialized;

        private AudioSource m_engine;
        private AudioSource m_horn;
        private readonly AudioSource[] m_impacts = new AudioSource[4];
        private readonly Vector3[] m_impactPositions = new Vector3[4];
        private int m_nextImpact;

        internal bool HasEngineLoop => m_engineLoopSource != null;

        internal void UpdateEngineLoop(bool running, float speedFraction, float deltaTime)
        {
            AudioSource source = m_engineLoopSource;
            if (!isActiveAndEnabled || source == null || !source.isActiveAndEnabled) return;

            if (!source.isPlaying)
            {
                if (!running) return;
                source.volume = 0f;
                source.pitch = m_enginePitchBySpeed.Evaluate(0f);
                source.Play();
            }

            float blend = 1f - Mathf.Exp(-m_engineInterpolationSpeed * deltaTime);
            float acceleration = running && m_engineSpeedInitialized && deltaTime > 0f
                ? Mathf.Clamp01((speedFraction - m_previousSpeedFraction) / deltaTime * 1.5f) : 0f;
            m_previousSpeedFraction = speedFraction;
            m_engineSpeedInitialized = running;
            source.pitch = Mathf.Lerp(source.pitch, m_enginePitchBySpeed.Evaluate(speedFraction) +
                acceleration * m_accelerationPitchBoost, blend);
            float targetVolume = running ? Mathf.Clamp01(m_engineVolumeBySpeed.Evaluate(speedFraction) +
                acceleration * m_accelerationVolumeBoost) : 0f;
            source.volume = Mathf.Lerp(source.volume, targetVolume, blend);
            if (!running && source.volume <= 0.001f)
            {
                source.volume = 0f;
                source.Stop();
            }
        }

        public void SetEngineRunning(bool running)
        {
            if (!running)
            {
                if (m_engine != null) m_engine.Stop();
                return;
            }
            if (m_engineLoopSource != null || m_engineClip == null) return;
            if (m_engine == null)
            {
                m_engine = CreateSource("Engine");
                m_engine.clip = m_engineClip;
                m_engine.loop = true;
                m_engine.volume = m_engineVolume;
            }
            if (!m_engine.isPlaying) m_engine.Play();
        }

        public void PlayHorn()
        {
            if (m_hornClip == null) return;
            if (m_horn == null) m_horn = CreateSource("Horn");
            m_horn.Stop();
            m_horn.PlayOneShot(m_hornClip);
        }

        public void PlaySplat(Vector3 position)
        {
            if (m_splatClip == null) return;
            int index = m_nextImpact;
            m_nextImpact = (m_nextImpact + 1) % m_impacts.Length;
            if (m_impacts[index] == null) m_impacts[index] = CreateSource("Splat");
            AudioSource source = m_impacts[index];
            source.Stop();
            m_impactPositions[index] = position;
            source.transform.position = position;
            source.PlayOneShot(m_splatClip);
        }

        private void LateUpdate()
        {
            // Impacts stay at the contact point even while their owning car moves.
            for (int i = 0; i < m_impacts.Length; i++)
                if (m_impacts[i] != null && m_impacts[i].isPlaying)
                    m_impacts[i].transform.position = m_impactPositions[i];
        }

        public void StopLocal()
        {
            m_engineSpeedInitialized = false;
            SetEngineRunning(false);
            if (m_engineLoopSource != null)
            {
                m_engineLoopSource.Stop();
                m_engineLoopSource.volume = 0f;
            }
            if (m_horn != null) m_horn.Stop();
            for (int i = 0; i < m_impacts.Length; i++)
                if (m_impacts[i] != null) m_impacts[i].Stop();
        }

        private void OnDisable() => StopLocal();

        private AudioSource CreateSource(string sourceName)
        {
            var voice = new GameObject(sourceName);
            voice.transform.SetParent(transform, false);
            AudioSource source = voice.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = m_minDistance;
            source.maxDistance = Mathf.Max(m_minDistance, m_maxDistance);
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
