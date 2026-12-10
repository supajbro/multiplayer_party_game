using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Feedback
{
    /// <summary>Instantiates a saved voice asset. Never constructs an audio hierarchy.</summary>
    public sealed class InteractionAudioVoice : MonoBehaviour
    {
        [SerializeField] private AudioSource m_source;
        private static InteractionAudioSettings s_settings;
        private static Transform s_listener;
        private static readonly List<InteractionAudioVoice> Voices = new();
        private Transform m_follow;
        private bool m_loop, m_stopping;
        private float m_gain, m_target, m_fade, m_endAt;
        public InteractionCue Cue { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_settings = null; s_listener = null; Voices.Clear(); }

        internal static void SetListener(Transform listener) => s_listener = listener;

        private static InteractionAudioSettings Settings => s_settings != null ? s_settings :
            s_settings = Resources.Load<InteractionAudioSettings>("Audio/InteractionAudioSettings");

        public static void Play(InteractionCue cue, Vector3 position, float strength = 1f, bool local = false)
            => Create(cue, position, null, false, strength, local);

        public static InteractionAudioVoice PlayClip(AudioClip clip, Vector3 position, Transform follow = null)
            => clip != null ? Create(InteractionCue.HealingUse, position, follow, false, 1f, false, clip) : null;

        public static void SetLoop(ref InteractionAudioVoice voice, InteractionCue cue, Transform follow,
            bool active, float strength = 1f, bool local = false)
        {
            if (!active)
            {
                if (voice != null) voice.Stop();
                voice = null;
                return;
            }
            if (voice == null) voice = Create(cue, follow.position, follow, true, strength, local);
            if (voice != null) voice.m_target = voice.m_gain * Mathf.Clamp01(strength);
        }

        private static InteractionAudioVoice Create(InteractionCue id, Vector3 position, Transform follow,
            bool loop, float strength, bool local, AudioClip overrideClip = null)
        {
            var settings = Settings;
            var cue = settings != null ? settings.Find(id) : null;
            if (cue == null || (cue.Clip == null && overrideClip == null) || settings.VoicePrefab == null || settings.MasterVolume <= 0f) return null;
            // Do not spend voices on inaudible distant world interactions.
            if (!local && s_listener != null && (position - s_listener.position).sqrMagnitude >
                cue.MaximumDistance * cue.MaximumDistance) return null;
            Voices.RemoveAll(v => v == null);
            if (Voices.Count >= settings.MaximumVoices) return null;
            var voice = Instantiate(settings.VoicePrefab, position, Quaternion.identity);
            Voices.Add(voice);
            voice.Cue = id;
            voice.m_follow = follow;
            voice.m_loop = loop;
            voice.m_fade = Mathf.Max(.01f, settings.FadeSeconds);
            voice.m_gain = cue.Volume * settings.MasterVolume;
            voice.m_target = voice.m_gain * Mathf.Clamp01(strength);
            var clip = overrideClip != null ? overrideClip : cue.Clip;
            voice.m_source.clip = clip;
            voice.m_source.loop = loop;
            voice.m_source.spatialBlend = local ? 0f : 1f;
            voice.m_source.minDistance = cue.MinimumDistance;
            voice.m_source.maxDistance = Mathf.Max(cue.MinimumDistance + .1f, cue.MaximumDistance);
            voice.m_source.pitch = loop ? 1f : Random.Range(1f - cue.PitchVariation, 1f + cue.PitchVariation);
            voice.m_source.volume = loop ? 0f : voice.m_target;
            voice.m_endAt = Time.unscaledTime + clip.length / voice.m_source.pitch + .15f;
            voice.m_source.Play();
            return voice;
        }

        public void Stop() { m_stopping = true; m_target = 0f; }
        public void SetPitch(float pitch) => m_source.pitch = Mathf.Clamp(pitch, .5f, 2f);

        private void Update()
        {
            if (m_follow != null) transform.position = m_follow.position;
            if (m_loop && (m_follow == null || !m_follow.gameObject.activeInHierarchy)) Stop();
            if (m_loop || m_stopping)
                m_source.volume = Mathf.MoveTowards(m_source.volume, m_target, Time.unscaledDeltaTime / m_fade);
            if (m_stopping && m_source.volume <= .001f || !m_loop && Time.unscaledTime >= m_endAt)
                Destroy(gameObject);
        }

        private void OnDestroy() => Voices.Remove(this);
    }
}
