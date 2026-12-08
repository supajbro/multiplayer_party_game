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
        private readonly Queue<(int id, int reward)> m_rewards = new();
        private float m_stampAge, m_nextTick;
        private int m_reward, m_jobId, m_displayedReward;
        private bool m_presenting, m_cashCompleted;
        private Vector3 m_stampScale;

        private void Awake()
        {
            m_stampScale = m_stamp.transform.localScale;
            m_stamp.alpha = 0f;
            m_stamp.interactable = m_stamp.blocksRaycasts = false;
        }

        public void Delivery(int id, int reward) => m_rewards.Enqueue((id, Mathf.Max(0, reward)));

        private void Update()
        {
            if (m_settings == null) return;
            float dt = Time.unscaledDeltaTime;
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

        private void OnDisable()
        {
            if (m_cashAudio != null) m_cashAudio.Stop();
        }
    }
}
