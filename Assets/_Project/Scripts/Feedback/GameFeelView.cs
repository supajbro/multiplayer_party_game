using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Feedback
{
    /// <summary>Non-blocking saved overlay, instantiated only for the owning client.</summary>
    public sealed class GameFeelView : MonoBehaviour
    {
        [SerializeField] private Image[] m_damageEdges; // top, right, bottom, left
        [SerializeField] private Image[] m_speedStreaks;
        [SerializeField] private CanvasGroup m_stamp;
        [SerializeField] private Text m_stampTitle, m_rewardText;
        [SerializeField] private AudioSource m_impactAudio, m_windAudio, m_cashAudio;
        private readonly float[] m_flashes = new float[4];
        private readonly Queue<(int id, int reward)> m_rewards = new();
        private GameFeelSettings m_settings;
        private float m_stampAge, m_nextTick;
        private int m_reward, m_jobId, m_displayedReward;
        private bool m_presenting, m_cashCompleted;
        private Vector3 m_stampScale;

        public void Configure(GameFeelSettings settings)
        {
            m_settings = settings;
            m_stampScale = m_stamp.transform.localScale;
            m_stamp.alpha = 0f;
            m_stamp.interactable = m_stamp.blocksRaycasts = false;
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
            foreach (Image image in m_speedStreaks)
                SetAlpha(image, streaks * m_settings.MaximumStreakOpacity);
            m_windAudio.volume = intensity * m_settings.WindVolume;
            m_windAudio.pitch = Mathf.Lerp(.85f, 1.15f, intensity);
            if (intensity > .01f && m_windAudio.clip != null && !m_windAudio.isPlaying) m_windAudio.Play();
            if (intensity <= .01f && m_windAudio.isPlaying) m_windAudio.Stop();
        }

        public void Delivery(int id, int reward) => m_rewards.Enqueue((id, Mathf.Max(0, reward)));

        private void Update()
        {
            if (m_settings == null) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < m_damageEdges.Length && i < 4; i++)
            {
                SetAlpha(m_damageEdges[i], m_flashes[i] * m_settings.EdgeFlashOpacity);
                m_flashes[i] = Mathf.MoveTowards(m_flashes[i], 0f, dt / Mathf.Max(.05f, m_settings.DamageFlashDuration));
            }
            if (!m_presenting && m_rewards.Count > 0)
            {
                (m_jobId, m_reward) = m_rewards.Dequeue();
                m_presenting = true;
                m_cashCompleted = false;
                m_displayedReward = -1;
                m_stampAge = m_nextTick = 0f;
                m_stampTitle.text = $"DELIVERED  #{m_jobId}";
            }
            if (!m_presenting) return;
            m_stampAge += dt;
            float duration = Mathf.Max(1f, m_settings.DeliveryStampDuration);
            float countDuration = Mathf.Min(m_settings.RewardCountDuration, duration - .4f);
            float count = Mathf.Clamp01(m_stampAge / Mathf.Max(.1f, countDuration));
            int displayed = Mathf.RoundToInt(m_reward * Mathf.SmoothStep(0f, 1f, count));
            if (displayed != m_displayedReward)
            {
                m_displayedReward = displayed;
                m_rewardText.text = $"+$ {displayed:N0}";
                if (count < 1f && m_reward > 0 && m_stampAge >= m_nextTick && m_settings.CashTick != null)
                {
                    m_cashAudio.pitch = Mathf.Lerp(.9f, 1.2f, count);
                    m_cashAudio.PlayOneShot(m_settings.CashTick, .45f);
                    m_nextTick = m_stampAge + .075f;
                }
            }
            if (count >= 1f && !m_cashCompleted)
            {
                m_cashCompleted = true;
                m_cashAudio.pitch = 1f;
                if (m_settings.CashComplete != null) m_cashAudio.PlayOneShot(m_settings.CashComplete, .65f);
            }
            m_stamp.alpha = Mathf.Clamp01(m_stampAge / .09f) * Mathf.Clamp01((duration - m_stampAge) / .35f);
            m_stamp.transform.localScale = m_stampScale * (1f + .15f * Mathf.Exp(-m_stampAge * 12f));
            if (m_stampAge >= duration) { m_presenting = false; m_stamp.alpha = 0f; }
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
