using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Feedback
{
    /// <summary>Saved delivery celebration owned and shown by PlayerWeaponHud.</summary>
    public sealed class DeliveryRewardView : MonoBehaviour
    {
        [SerializeField] private GameFeelSettings m_settings;
        [SerializeField] private CanvasGroup m_stamp;
        [SerializeField] private Text m_stampTitle, m_rewardText;
        [SerializeField] private AudioSource m_cashAudio;
        [SerializeField, Min(.05f)] private float m_titleDuration = .32f;
        [SerializeField, Min(.05f)] private float m_rewardDuration = .24f;
        [SerializeField, Min(0f)] private float m_rewardRise = 22f;
        private readonly Queue<int> m_rewards = new();
        private float m_stampAge, m_nextTick;
        private int m_reward, m_displayedReward;
        private bool m_presenting, m_cashCompleted;
        private Vector3 m_titleScale, m_rewardScale;
        private Vector2 m_rewardRest;

        private void Awake()
        {
            m_titleScale = m_stampTitle.rectTransform.localScale;
            m_rewardScale = m_rewardText.rectTransform.localScale;
            m_rewardRest = m_rewardText.rectTransform.anchoredPosition;
            m_stamp.alpha = 0f;
            m_stamp.interactable = m_stamp.blocksRaycasts = false;
        }

        public void Delivery(int id, int reward) => m_rewards.Enqueue(Mathf.Max(0, reward));

        private void Update() => Advance(Time.unscaledDeltaTime);

        private void Advance(float dt)
        {
            if (m_settings == null) return;
            if (!m_presenting && m_rewards.Count > 0)
            {
                m_reward = m_rewards.Dequeue();
                m_presenting = true;
                m_cashCompleted = false;
                m_displayedReward = -1;
                m_stampAge = m_nextTick = 0f;
                m_rewardText.enabled = false;
            }
            if (!m_presenting) return;
            m_stampAge += dt;
            float countDuration = Mathf.Max(.1f, m_settings.RewardCountDuration);
            float duration = Mathf.Max(m_settings.DeliveryStampDuration,
                m_titleDuration + Mathf.Max(m_rewardDuration, countDuration) + .7f);
            m_stamp.alpha = Mathf.Clamp01(m_stampAge / .09f) * Mathf.Clamp01((duration - m_stampAge) / .35f);
            if (m_stampAge >= duration) { m_presenting = false; return; }

            float age = m_stampAge - m_titleDuration;
            if (!m_rewardText.enabled)
            {
                m_stampTitle.rectTransform.localScale = m_titleScale * Pop(m_stampAge / m_titleDuration);
                if (age < 0f) return;
                m_rewardText.enabled = true;
            }
            if (age - dt < m_rewardDuration)
            {
                float t = Mathf.Clamp01(age / m_rewardDuration);
                m_rewardText.rectTransform.localScale = m_rewardScale * Pop(t);
                m_rewardText.rectTransform.anchoredPosition = m_rewardRest - Vector2.up * (m_rewardRise * (1f - t) * (1f - t));
            }
            if (!m_cashCompleted) CountReward(Mathf.Clamp01(age / countDuration));
        }

        private static float Pop(float t)
        {
            float x = Mathf.Clamp01(t) - 1f;
            return 1f + x * x * (2.7f * x + 1.7f);
        }

        private void CountReward(float count)
        {
            int displayed = count >= 1f ? m_reward : Mathf.RoundToInt(m_reward * Mathf.SmoothStep(0f, 1f, count));
            if (displayed != m_displayedReward)
            {
                m_displayedReward = displayed;
                m_rewardText.text = $"+${displayed:N0}";
                if (count < 1f && m_reward > 0 && m_stampAge >= m_nextTick && m_settings.CashTick != null)
                {
                    m_cashAudio.pitch = Mathf.Lerp(.9f, 1.2f, count);
                    m_cashAudio.PlayOneShot(m_settings.CashTick, .45f);
                    m_nextTick = m_stampAge + .075f;
                }
            }
            if (count >= 1f)
            {
                m_cashCompleted = true;
                m_cashAudio.pitch = 1f;
                if (m_settings.CashComplete != null) m_cashAudio.PlayOneShot(m_settings.CashComplete, .65f);
            }
        }

        private void OnDisable()
        {
            if (m_cashAudio != null) m_cashAudio.Stop();
        }
    }
}
