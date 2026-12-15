using FishNet.Object;
using FishNet.Connection;
using FishNet.Object.Synchronizing;
using CouchGuys.Feedback;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Server granted, timed movement boost. Recollection refreshes rather than stacks.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSpeedBoost : NetworkBehaviour
    {
        [SerializeField] private PlayerSpeedBoostSettings m_settings;
        private readonly SyncVar<float> m_remaining = new();
        private float m_serverRemaining, m_receivedAt, m_nextSync;
        private PlayerHealth m_health;
        public PlayerSpeedBoostSettings Settings => m_settings;
        public float Duration => m_settings != null ? m_settings.Duration : 0f;
        public float Remaining => IsServerInitialized ? m_serverRemaining :
            Mathf.Max(0f, m_remaining.Value - (Time.time - m_receivedAt));
        public float Fraction => Duration > 0f ? Mathf.Clamp01(Remaining / Duration) : 0f;
        public float SpeedMultiplier => m_settings != null && Remaining > 0f ? m_settings.SpeedMultiplier : 1f;
        public float JumpHeightMultiplier => m_settings != null && Remaining > 0f ? m_settings.JumpHeightMultiplier : 1f;

        private void Awake()
        {
            m_health = GetComponent<PlayerHealth>();
            m_remaining.OnChange += OnRemainingChanged;
        }
        private void OnDestroy() => m_remaining.OnChange -= OnRemainingChanged;
        private void OnRemainingChanged(float previous, float next, bool asServer) => m_receivedAt = Time.time;
        public override void OnStartServer() { base.OnStartServer(); m_serverRemaining = 0f; m_remaining.Value = 0f; }
        public override void OnStartClient() { base.OnStartClient(); m_receivedAt = Time.time; }
        public override void OnStopNetwork()
        {
            m_serverRemaining = 0f;
            base.OnStopNetwork();
        }
        [Server]
        public void GrantServer()
        {
            if (!IsSpawned || m_settings == null || m_health == null || !m_health.IsAlive || m_health.IsAiTeammate) return;
            m_serverRemaining = Duration;
            m_remaining.Value = m_serverRemaining;
            m_nextSync = Time.time + .1f;
            if (Owner.IsValid && Owner.IsActive) PlayPickupAudioTargetRpc(Owner);
        }

        [TargetRpc]
        private void PlayPickupAudioTargetRpc(NetworkConnection owner)
        {
            if (IsOwner) InteractionAudioVoice.Play(InteractionCue.SpeedBoostPickup, transform.position, 1f, true);
        }
        private void Update()
        {
            if (!IsServerInitialized || m_serverRemaining <= 0f) return;
            m_serverRemaining = m_health == null || !m_health.IsAlive ? 0f : Mathf.Max(0f, m_serverRemaining - Time.deltaTime);
            if (m_serverRemaining <= 0f || Time.time >= m_nextSync)
            {
                m_remaining.Value = m_serverRemaining;
                m_nextSync = Time.time + .1f;
            }
        }
    }
}
