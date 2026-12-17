using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Depot
{
    /// <summary>Local music only. DepotController supplies its existing ownership/bounds decision.</summary>
    [DisallowMultipleComponent]
    public sealed class NeighbourhoodMusic : MonoBehaviour
    {
        [SerializeField] private AudioSource m_source;
        [SerializeField] private AudioClip m_musicClip;
        [SerializeField, Range(0f, 1f)] private float m_maximumVolume = 0.15f;
        [SerializeField, Min(0f)] private float m_fadeInDuration = 2.5f;
        [SerializeField, Min(0f)] private float m_fadeOutDuration = 2f;
        [SerializeField, Min(0f)] private float m_minimumPlayDuration = 120f;
        [SerializeField, Min(0f)] private float m_maximumPlayDuration = 240f;
        [SerializeField, Min(0f)] private float m_minimumSilenceDuration = 60f;
        [SerializeField, Min(0f)] private float m_maximumSilenceDuration = 90f;
        [SerializeField, Min(0f)] private float m_breakFadeOutDuration = 3f;
        [SerializeField, Min(0f)] private float m_breakFadeInDuration = 3f;
        [SerializeField, Range(0f, 1f)] private float m_combatVolumeMultiplier = 0.6f;
        [SerializeField, Min(0f)] private float m_combatReductionDuration = 1f;
        [SerializeField, Min(0f)] private float m_combatRestoreDuration = 2f;

        [Header("Local Rogue Car Music")]
        [SerializeField] private AudioSource m_rogueSource;
        [SerializeField] private AudioClip m_rogueClip;
        [SerializeField, Min(0f)] private float m_rogueEntryDistance = 35f;
        [SerializeField, Min(0f)] private float m_rogueExitDistance = 45f;
        [SerializeField, Min(0f)] private float m_backgroundFadeOutDuration = 1.5f;
        [SerializeField, Min(0f)] private float m_rogueFadeInDuration = 2f;
        [SerializeField, Min(0f)] private float m_rogueFadeOutDuration = 2f;
        [SerializeField, Min(0f)] private float m_backgroundRestoreDuration = 2.5f;
        [SerializeField, Range(0f, 1f)] private float m_rogueVolumeMultiplier = 1f;

        private readonly HashSet<RogueCar> m_nearbyCars = new();
        private float m_rogueLevel;
        private bool m_rogueStarted;
        [Header("Local Speed Boost Music")]
        [SerializeField] private AudioSource m_boostSource;
        [SerializeField] private AudioClip m_boostClip;
        [SerializeField, Min(0f)] private float m_boostBackgroundFadeOutDuration = 1.5f;
        [SerializeField, Min(0f)] private float m_boostFadeInDuration = 2f;
        [SerializeField, Min(0f)] private float m_boostFadeOutDuration = 2f;
        [SerializeField, Min(0f)] private float m_boostBackgroundRestoreDuration = 2.5f;
        [SerializeField, Range(0f, 1f)] private float m_boostVolumeMultiplier = 1f;

        private float m_rogueBackgroundGain = 1f, m_normalMusicGain = 1f, m_boostLevel;
        private bool m_boostStarted;
        private float m_rideBackgroundGain = 1f;
        internal float BackgroundGain => m_rogueBackgroundGain * m_normalMusicGain * m_rideBackgroundGain;

        private enum Cycle { Playing, FadingOut, Silent }
        private Cycle m_cycle;
        private bool m_outside, m_started, m_paused, m_inCombat;
        private float m_level, m_combatGain = 1f, m_timer, m_fadeDuration;

        private void Awake()
        {
            if (m_boostSource != null)
            {
                m_boostSource.playOnAwake = false;
                m_boostSource.loop = true;
                m_boostSource.spatialBlend = 0f;
                m_boostSource.clip = m_boostClip;
                m_boostSource.volume = 0f;
            }
            if (m_rogueSource != null)
            {
                m_rogueSource.playOnAwake = false;
                m_rogueSource.loop = true;
                m_rogueSource.spatialBlend = 0f;
                m_rogueSource.clip = m_rogueClip;
                m_rogueSource.volume = 0f;
            }
            if (m_source == null) return;
            m_source.playOnAwake = false;
            m_source.loop = true;
            m_source.spatialBlend = 0f;
            m_source.clip = m_musicClip;
            m_source.volume = 0f;
        }

        /// <summary>
        /// Integration hook for a future reliable local combat state (never a remote player's state).
        /// Enemy targeting currently runs on the server, so it must not drive client music directly.
        /// </summary>
        public void SetCombatActive(bool active) => m_inCombat = active;

        // The depot supplies its single owned client player; never use server targeting.
        internal void TickRogueMusic(Transform localPlayer)
        {
            if (!isActiveAndEnabled || localPlayer == null)
            {
                Suspend();
                return;
            }
            float boardLevel = localPlayer.TryGetComponent<PlayerHoverboardInteractor>(out var rider)
                ? rider.RideMusicLevel : 0f;
            float truckLevel = localPlayer.TryGetComponent<PlayerTruckInteractor>(out var occupant)
                ? occupant.RideMusicLevel : 0f;
            m_rideBackgroundGain = 1f - Mathf.Clamp01(boardLevel + truckLevel);
            bool boosted = localPlayer.TryGetComponent<PlayerSpeedBoost>(out var boost) &&
                boost.isActiveAndEnabled && boost.Remaining > 0f;
            TickBoostMusic(boosted, Time.unscaledDeltaTime);
            if (m_rogueSource == null || m_rogueClip == null) return;

            float entry = Mathf.Max(0f, m_rogueEntryDistance);
            float exit = Mathf.Max(entry + 0.1f, m_rogueExitDistance);
            Vector3 position = localPlayer.position;
            m_nearbyCars.RemoveWhere(car => car == null || !car.IsLocalMusicThreat ||
                (car.transform.position - position).sqrMagnitude > exit * exit);
            foreach (var car in RogueCar.Instances)
                if (car != null && car.IsLocalMusicThreat &&
                    (car.transform.position - position).sqrMagnitude <= entry * entry)
                    m_nearbyCars.Add(car);

            float delta = Time.unscaledDeltaTime;
            if (m_nearbyCars.Count > 0)
            {
                // Finish silencing the background before bringing in the rock track.
                m_rogueBackgroundGain = Move(m_rogueBackgroundGain, 0f, m_backgroundFadeOutDuration, delta);
                if (m_rogueBackgroundGain == 0f)
                {
                    if (!m_rogueStarted)
                    {
                        m_rogueSource.Play();
                        m_rogueStarted = true;
                    }
                    m_rogueLevel = Move(m_rogueLevel, 1f, m_rogueFadeInDuration, delta);
                }
            }
            else
            {
                m_rogueLevel = Move(m_rogueLevel, 0f, m_rogueFadeOutDuration, delta);
                if (m_rogueLevel == 0f)
                {
                    if (m_rogueStarted) m_rogueSource.Stop();
                    m_rogueStarted = false;
                    m_rogueBackgroundGain = Move(m_rogueBackgroundGain, 1f, m_backgroundRestoreDuration, delta);
                }
            }
            m_rogueSource.volume = Mathf.Clamp01(m_maximumVolume) * CouchGuys.UI.GameSettings.MusicGain *
                Mathf.Clamp01(m_rogueVolumeMultiplier) * m_rogueLevel * m_normalMusicGain * m_rideBackgroundGain;
        }

        private void TickBoostMusic(bool active, float delta)
        {
            if (m_boostSource == null || m_boostClip == null) return;
            if (active)
            {
                m_normalMusicGain = Move(m_normalMusicGain, 0f, m_boostBackgroundFadeOutDuration, delta);
                if (m_normalMusicGain == 0f)
                {
                    if (!m_boostStarted)
                    {
                        m_boostSource.Play();
                        m_boostStarted = true;
                    }
                    m_boostLevel = Move(m_boostLevel, 1f, m_boostFadeInDuration, delta);
                }
            }
            else
            {
                m_boostLevel = Move(m_boostLevel, 0f, m_boostFadeOutDuration, delta);
                if (m_boostLevel == 0f)
                {
                    if (m_boostStarted) m_boostSource.Stop();
                    m_boostStarted = false;
                    m_normalMusicGain = Move(m_normalMusicGain, 1f, m_boostBackgroundRestoreDuration, delta);
                }
            }
            m_boostSource.volume = Mathf.Clamp01(m_maximumVolume) * CouchGuys.UI.GameSettings.MusicGain *
                Mathf.Clamp01(m_boostVolumeMultiplier) * m_boostLevel * m_rideBackgroundGain;
        }

        // Called by the depot's existing update; no extra player searches, triggers or Update polling.
        internal void TickLocalMusic(bool outside)
        {
            if (!isActiveAndEnabled || m_source == null || m_musicClip == null) return;
            if (BackgroundGain < 1f)
            {
                // Freeze the break timer and preserve playback position during the override.
                if (BackgroundGain == 0f) Pause();
                else if (m_started && m_paused && outside && m_cycle == Cycle.Playing) Resume();
                m_source.volume = Mathf.Clamp01(m_maximumVolume) * CouchGuys.UI.GameSettings.MusicGain * m_level * m_combatGain * BackgroundGain;
                return;
            }
            float delta = Time.unscaledDeltaTime;
            if (outside != m_outside)
            {
                m_outside = outside;
                m_cycle = Cycle.Playing;
                m_timer = 0f;
                m_fadeDuration = outside ? m_fadeInDuration : m_fadeOutDuration;
                if (outside)
                {
                    Resume();
                    m_timer = NextPlayDuration();
                }
            }

            if (outside)
            {
                if (m_cycle == Cycle.Playing || m_cycle == Cycle.Silent)
                {
                    m_timer -= delta;
                    if (m_timer <= 0f)
                    {
                        if (m_cycle == Cycle.Playing)
                        {
                            m_cycle = Cycle.FadingOut;
                            m_fadeDuration = m_breakFadeOutDuration;
                        }
                        else
                        {
                            m_cycle = Cycle.Playing;
                            m_fadeDuration = m_breakFadeInDuration;
                            Resume();
                            m_timer = NextPlayDuration();
                        }
                    }
                }
            }

            bool audible = outside && m_cycle == Cycle.Playing;
            if (audible && m_paused) Resume();
            m_level = Move(m_level, audible ? 1f : 0f, m_fadeDuration, delta);
            float combatTarget = m_inCombat ? Mathf.Clamp01(m_combatVolumeMultiplier) : 1f;
            float combatDuration = m_inCombat ? m_combatReductionDuration : m_combatRestoreDuration;
            // Independent gain prevents combat changes from overriding boundary/break envelopes.
            float combatRange = 1f - Mathf.Clamp01(m_combatVolumeMultiplier);
            m_combatGain = combatDuration <= 0f ? combatTarget : Mathf.MoveTowards(
                m_combatGain, combatTarget, combatRange * delta / combatDuration);
            m_source.volume = Mathf.Clamp01(m_maximumVolume) * CouchGuys.UI.GameSettings.MusicGain * m_level * m_combatGain;
            if (!audible && m_level == 0f)
            {
                Pause();
                if (outside && m_cycle == Cycle.FadingOut)
                {
                    m_cycle = Cycle.Silent;
                    m_timer = RandomDuration(m_minimumSilenceDuration, m_maximumSilenceDuration);
                }
            }
        }

        private float NextPlayDuration()
        {
            float minimum = Mathf.Max(0f, m_minimumPlayDuration);
            float maximum = Mathf.Max(minimum, m_maximumPlayDuration);
            float duration = Random.Range(minimum, maximum);
            float length = m_musicClip.length;
            if (length <= 0f) return duration;
            // Prefer ending the fade at a loop boundary, but keep the configured play range.
            float position = m_source.time + Mathf.Max(0f, m_breakFadeOutDuration);
            float boundary = Mathf.Ceil((position + duration) / length) * length - position;
            if (boundary > maximum) boundary -= length;
            return boundary >= minimum && boundary <= maximum ? boundary : duration;
        }

        private void Resume()
        {
            if (!m_started) { m_source.Play(); m_started = true; }
            else if (m_paused) m_source.UnPause();
            m_paused = false;
        }

        private void Pause()
        {
            if (m_source == null) return;
            m_source.volume = 0f;
            if (m_started && !m_paused) m_source.Pause();
            m_paused = m_started;
        }

        internal void Suspend()
        {
            m_nearbyCars.Clear();
            m_rogueLevel = 0f;
            m_rogueStarted = false;
            m_rogueBackgroundGain = m_normalMusicGain = m_rideBackgroundGain = 1f;
            m_boostLevel = 0f;
            m_boostStarted = false;
            if (m_boostSource != null)
            {
                m_boostSource.Stop();
                m_boostSource.volume = 0f;
            }
            if (m_rogueSource != null)
            {
                m_rogueSource.Stop();
                m_rogueSource.volume = 0f;
            }
            Pause();
            m_outside = false;
            m_level = m_timer = 0f;
            m_cycle = Cycle.Playing;
            m_inCombat = false;
            m_combatGain = 1f;
        }

        private void OnDisable() => Suspend();

        private static float Move(float current, float target, float duration, float delta) =>
            duration <= 0f ? target : Mathf.MoveTowards(current, target, delta / duration);

        private static float RandomDuration(float minimum, float maximum) =>
            Random.Range(Mathf.Max(0f, minimum), Mathf.Max(Mathf.Max(0f, minimum), maximum));
    }
}
