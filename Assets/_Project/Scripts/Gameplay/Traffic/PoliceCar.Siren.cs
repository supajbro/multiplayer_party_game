using System.Collections.Generic;
using CouchGuys.Feedback;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class PoliceCar
    {
        [Header("Pursuit siren")]
        [SerializeField] private AudioSource m_siren;
        [SerializeField] private Vector2 m_burstSeconds = new(3f, 5f);
        [SerializeField] private Vector2 m_quietSeconds = new(5f, 8f);
        [SerializeField, Min(.01f)] private float m_fadeSeconds = .4f;

        // One schedule per listener. Changing the nearest car never restarts a burst.
        private static readonly List<PoliceCar> s_units = new();
        private static readonly System.Random s_random = new();
        private static float s_burstEnds, s_nextBurst;
        private float m_peakVolume, m_gain;

        private bool LightsActive => OnDuty && m_vehicle.IsClientInitialized &&
            m_vehicle.IsSpawned && !m_vehicle.IsDestroyed;

        internal void SetPursuitAudio(PolicePhase phase) =>
            m_vehicle.SetPursuing(phase == PolicePhase.Pursuit || phase == PolicePhase.Dispatched);

        private void OnEnable()
        {
            if (m_siren == null) return;
            m_peakVolume = m_siren.volume;
            s_units.Add(this);
        }

        private void OnDisable()
        {
            s_units.Remove(this);
            if (s_units.Count == 0) s_nextBurst = s_burstEnds = 0f;
            m_gain = 0f;
            if (m_siren == null) return;
            m_siren.Stop();
            m_siren.volume = m_peakVolume;
        }

        private static float Duration(Vector2 range) =>
            Mathf.Max(.1f, Mathf.Lerp(range.x, range.y, (float)s_random.NextDouble()));

        private static void UpdateSirens()
        {
            var listener = PersistentAudioListener.Viewpoint;
            PoliceCar nearest = null;
            float best = float.PositiveInfinity;
            if (listener != null)
            {
                foreach (var car in s_units)
                {
                    if (!car.LightsActive || !car.m_vehicle.IsPursuing || !car.m_siren.isActiveAndEnabled) continue;
                    float distance = (car.m_siren.transform.position - listener.position).sqrMagnitude;
                    float range = car.m_siren.maxDistance;
                    if (distance >= range * range || distance >= best) continue;
                    best = distance;
                    nearest = car;
                }
            }
            MixSirens(nearest, Time.time, Time.deltaTime);
        }

        private static void MixSirens(PoliceCar nearest, float now, float delta)
        {
            if (nearest != null && now >= s_nextBurst)
            {
                s_burstEnds = now + Duration(nearest.m_burstSeconds);
                s_nextBurst = s_burstEnds + Duration(nearest.m_quietSeconds);
            }

            // Finish the fade inside the burst so the full quiet interval stays silent.
            if (nearest != null && now >= s_burstEnds - nearest.m_fadeSeconds) nearest = null;
            float available = 1f;
            int fading = 0;
            foreach (var car in s_units)
            {
                if (car == nearest || car.m_gain <= 0f) continue;
                car.FadeTo(0f, delta);
                available -= car.m_gain;
                if (car.m_gain > 0f) fading++;
            }
            // During rapid overtakes, finish the previous crossfade before adding another voice.
            if (nearest != null && fading < 2) nearest.FadeTo(Mathf.Clamp01(available), delta);
        }

        private void FadeTo(float target, float delta)
        {
            m_gain = Mathf.MoveTowards(m_gain, target, delta / Mathf.Max(.01f, m_fadeSeconds));
            m_siren.volume = m_peakVolume * m_gain;
            if (m_gain == 0f) m_siren.Stop();
            else if (!m_siren.isPlaying) m_siren.Play();
        }
    }
}
