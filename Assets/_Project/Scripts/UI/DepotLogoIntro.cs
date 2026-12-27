using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace CouchGuys.UI
{
    public sealed class DepotLogoIntro : MonoBehaviour
    {
        [SerializeField] private VideoPlayer m_player;
        [SerializeField] private RawImage m_image;
        [SerializeField] private Texture2D m_finalFrame;
        [SerializeField] private TMP_Text m_prompt;
        [SerializeField] private CanvasGroup m_group;
        [SerializeField, Min(1)] private float m_timeout = 8f;

        public bool Ready { get; private set; }
        private bool m_finished;

        public void SetPrompt(string text) => m_prompt.text = text;

        public IEnumerator Play(bool reducedMotion)
        {
            if (!reducedMotion && m_player != null && m_player.clip != null)
            {
                m_player.loopPointReached += Finished;
                m_player.errorReceived += Failed;
                m_player.GetTargetAudioSource(0).volume = GameSettings.UiGain;
                m_player.Prepare();
                double prepareDeadline = Time.realtimeSinceStartupAsDouble + m_timeout;
                while (!m_finished && !m_player.isPrepared && Time.realtimeSinceStartupAsDouble < prepareDeadline)
                    yield return null;
                if (!m_finished && m_player.isPrepared) m_player.Play();
                else if (!m_finished) Failed(m_player, "Preparation timed out.");
                double deadline = Time.realtimeSinceStartupAsDouble + m_timeout + m_player.clip.length;
                while (!m_finished && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    if (m_player.texture != null && m_image.texture != m_player.texture)
                    {
                        m_image.texture = m_player.texture;
                        m_image.color = Color.white;
                    }
                    yield return null;
                }
                if (!m_finished) Failed(m_player, "Playback timed out.");
                m_player.loopPointReached -= Finished;
                m_player.errorReceived -= Failed;
                m_player.Stop();
            }

            // The poster is an ordinary RGBA texture, not the split video.
            m_image.material = null;
            m_image.texture = m_finalFrame;
            m_image.color = Color.white;
            m_prompt.gameObject.SetActive(true);
            // Present the prompt for a frame before accepting a fresh press.
            yield return null;
            Ready = true;
        }

        private void Finished(VideoPlayer player) => m_finished = true;

        private void Failed(VideoPlayer player, string error)
        {
            Debug.LogWarning($"Menu intro unavailable: {error}", this);
            m_finished = true;
        }

        public void FadeOut(float progress)
        {
            m_group.alpha = 1f - progress;
        }
    }
}

