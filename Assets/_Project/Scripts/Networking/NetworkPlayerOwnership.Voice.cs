using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CouchGuys.Networking
{
    public sealed partial class NetworkPlayerOwnership
    {
        [Header("Gameplay voice")]
        [SerializeField] private ProximityVoiceOutput m_voiceOutput;
        [SerializeField] private Key m_talkKey = Key.V;
        [SerializeField, Min(0)] private float m_fullVolumeDistance = 5f;
        [SerializeField, Min(1)] private float m_voiceRange = 20f;

        // Keep a complete Steam packet under the unreliable transport MTU.
        private const int MaxVoiceBytes = 1000;
        private byte[] m_capture;
        private bool m_recording, m_draining;
        private float m_speakingUntil, m_budgetTime;
        private float m_packetBudget = 12;
        private uint m_sendSequence, m_lastSequence;
        private bool m_received;

        public bool IsSpeaking => Time.unscaledTime < m_speakingUntil;

        private bool SteamSession => TransportManager.Transport is FishySteamworks.FishySteamworks;

        private void Update()
        {
            if (m_voiceOutput == null || !IsClientInitialized) return;
            if (IsOwner)
            {
                bool active = SteamSession && LocalPlayer == this && Application.isFocused &&
                    !GameplaySessionController.BlocksLocalInput &&
                    m_playerCamera != null && m_playerCamera.isActiveAndEnabled;
                bool pressed = active && m_talkKey != Key.None &&
                    Keyboard.current != null && Keyboard.current[m_talkKey].isPressed;
                UpdateMicrophone(pressed);
                if (!active) m_speakingUntil = 0;
            }
            else if (m_voiceOutput.Active)
            {
                float volume = VoiceVolume();
                if (volume <= 0) ResetVoice();
                else m_voiceOutput.SetVolume(volume);
            }
        }

        private void UpdateMicrophone(bool pressed)
        {
            if (!SteamClientBootstrap.IsInitialised)
            {
                m_recording = m_draining = false;
                return;
            }
            if (!pressed && m_recording) StopMicrophone();
            if (pressed && !m_recording && !m_draining)
            {
                m_capture ??= new byte[32768];
                // Discard any pending tail left by a previous player on scene change.
                SteamUser.GetVoice(true, m_capture, (uint)m_capture.Length, out _);
                SteamUser.StartVoiceRecording();
                m_recording = true;
            }
            if (!m_recording && !m_draining) return;

            // Steam continues capturing briefly after StopVoiceRecording. Discard
            // the tail so releasing push-to-talk always ends transmission immediately.
            var result = SteamUser.GetVoice(true, m_capture, (uint)m_capture.Length, out uint length);
            if (result == EVoiceResult.k_EVoiceResultBufferTooSmall)
            {
                if (m_capture.Length < 262144) m_capture = new byte[m_capture.Length * 2];
                return;
            }
            if (result == EVoiceResult.k_EVoiceResultNotRecording)
            {
                m_recording = m_draining = false;
                return;
            }
            if (result != EVoiceResult.k_EVoiceResultOK || m_draining ||
                length == 0 || length > MaxVoiceBytes) return;

            byte[] packet = new byte[length];
            System.Buffer.BlockCopy(m_capture, 0, packet, 0, (int)length);
            SendVoiceServerRpc(++m_sendSequence, packet);
            m_speakingUntil = Time.unscaledTime + .2f;
        }

        private void StopMicrophone()
        {
            if (!m_recording) return;
            if (SteamClientBootstrap.IsInitialised) SteamUser.StopVoiceRecording();
            m_recording = false;
            m_draining = true;
        }

        private void ResetVoice()
        {
            StopMicrophone();
            m_speakingUntil = 0;
            if (m_voiceOutput != null) m_voiceOutput.Clear();
        }

        [ServerRpc(RequireOwnership = true)]
        private void SendVoiceServerRpc(uint sequence, byte[] packet, Channel channel = Channel.Unreliable)
        {
            if (packet == null || packet.Length == 0 || packet.Length > MaxVoiceBytes ||
                !SteamSession || GameplaySessionController.IsServerGameOver || m_voiceOutput == null) return;

            float now = Time.unscaledTime;
            m_packetBudget = Mathf.Min(12, m_packetBudget + (now - m_budgetTime) * 65);
            m_budgetTime = now;
            if (m_packetBudget < 1) return;
            m_packetBudget--;

            foreach (NetworkConnection peer in NetworkObject.Observers)
            {
                if (peer == Owner || !peer.IsActive) continue;
                foreach (NetworkObject obj in peer.Objects)
                {
                    if (obj == null || obj.gameObject.scene != gameObject.scene ||
                        !obj.TryGetComponent<NetworkPlayerOwnership>(out var listener)) continue;
                    if ((listener.transform.position - transform.position).sqrMagnitude < m_voiceRange * m_voiceRange)
                        ReceiveVoiceTargetRpc(peer, sequence, packet);
                    break;
                }
            }
        }

        private float VoiceVolume()
        {
            if (!SteamSession || LocalPlayer == null || LocalPlayer.gameObject.scene != gameObject.scene ||
                GameplaySessionController.BlocksLocalInput || !SteamClientBootstrap.IsInitialised) return 0;
            return VolumeAtDistance(Vector3.Distance(LocalPlayer.transform.position, transform.position));
        }

        private float VolumeAtDistance(float distance)
        {
            return Mathf.InverseLerp(m_voiceRange, Mathf.Min(m_fullVolumeDistance, m_voiceRange - .01f), distance);
        }

        [TargetRpc]
        private void ReceiveVoiceTargetRpc(NetworkConnection target, uint sequence, byte[] packet,
            Channel channel = Channel.Unreliable)
        {
            if (!isActiveAndEnabled || IsOwner || m_voiceOutput == null ||
                (m_received && unchecked((int)(sequence - m_lastSequence)) <= 0)) return;
            float volume = VoiceVolume();
            if (volume <= 0 || !m_voiceOutput.Enqueue(packet, volume)) return;
            m_lastSequence = sequence;
            m_received = true;
            m_speakingUntil = Time.unscaledTime + .25f;
        }
    }
}
