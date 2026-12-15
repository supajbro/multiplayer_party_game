using CouchGuys.Networking;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Uses the pillow reward's server-only trigger claim and expiry flow.</summary>
    [RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
    public sealed class SpeedBoostOrb : NetworkBehaviour
    {
        internal static event System.Action ClientSpawned;
        [SerializeField, Min(1f)] private float m_lifetime = 90f;
        [SerializeField] private AudioSource m_auraSource;
        private float m_expiresAt;
        private bool m_claimed;
        public override void OnStartServer()
        {
            base.OnStartServer();
            m_claimed = false;
            m_expiresAt = Time.time + m_lifetime;
        }
        public override void OnStartClient()
        {
            base.OnStartClient();
            if (m_auraSource != null) m_auraSource.Play();
            ClientSpawned?.Invoke();
        }
        public override void OnStopClient()
        {
            StopAura();
            base.OnStopClient();
        }
        private void OnDisable() => StopAura();
        private void StopAura()
        {
            if (m_auraSource != null) m_auraSource.Stop();
        }
        private void Update()
        {
            if (IsServerInitialized && IsSpawned && Time.time >= m_expiresAt) ServerManager.Despawn(NetworkObject);
        }
        private void OnTriggerEnter(Collider other) => TryCollectServer(other);
        private void OnTriggerStay(Collider other) => TryCollectServer(other);
        internal bool TryCollectServer(Collider other)
        {
            if (!IsServerInitialized || !IsSpawned || m_claimed || other == null) return false;
            var player = other.GetComponentInParent<PlayerHealth>();
            var owner = player != null ? player.GetComponent<NetworkPlayerOwnership>() : null;
            if (owner == null || !owner.IsServerInitialized || !owner.IsSpawned || !owner.Owner.IsValid || !owner.Owner.IsActive ||
                !player.IsAlive || player.IsAiTeammate || owner.gameObject.scene != gameObject.scene ||
                GameplaySessionController.IsServerGameOver || !player.TryGetComponent(out PlayerSpeedBoost boost)) return false;
            m_claimed = true;
            boost.GrantServer();
            ServerManager.Despawn(NetworkObject);
            return true;
        }
    }
}
