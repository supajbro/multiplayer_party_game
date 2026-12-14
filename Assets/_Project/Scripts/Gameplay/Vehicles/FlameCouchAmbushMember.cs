using CouchGuys.Networking;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Per-client reveal guard for late packets and camera turns during spawn transit.</summary>
    [DefaultExecutionOrder(2000)] // After the player camera's final LateUpdate pose.
    public sealed class FlameCouchAmbushMember : NetworkBehaviour
    {
        [SerializeField] private Renderer[] m_renderers;
        private readonly SyncVar<bool> m_escapeSpawn = new();
        private bool[] m_originalEnabled;
        private bool m_waitingForHiddenView;
        internal void PrepareEscapeSpawn() => m_escapeSpawn.Value = true;

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!m_escapeSpawn.Value) return;
            m_originalEnabled = new bool[m_renderers.Length];
            for (int i = 0; i < m_renderers.Length; i++)
                if (m_renderers[i] != null) { m_originalEnabled[i] = m_renderers[i].enabled; m_renderers[i].enabled = false; }
            m_waitingForHiddenView = true;
        }

        private void LateUpdate()
        {
            if (!m_waitingForHiddenView) return;
            bool hasBounds = false; var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var renderer in m_renderers)
                if (renderer != null) { if (!hasBounds) bounds = renderer.bounds; else bounds.Encapsulate(renderer.bounds); hasBounds = true; }
            bounds.Expand(1f);
            bool hasCamera = false;
            foreach (var player in NetworkPlayerOwnership.ClientPlayers)
            {
                if (player == null || !player.IsOwner || player.PlayerCamera == null) continue;
                hasCamera = true; var camera = player.PlayerCamera;
                if (FlameCouchSpawnVisibility.IsVisible(bounds, camera.transform.position,
                    FlameCouchSpawnVisibility.Frustum(camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.aspect, camera.farClipPlane))) return;
            }
            if (hasCamera) RestoreRenderers();
        }

        private void RestoreRenderers()
        {
            if (!m_waitingForHiddenView) return;
            for (int i = 0; i < m_renderers.Length; i++) if (m_renderers[i] != null) m_renderers[i].enabled = m_originalEnabled[i];
            m_waitingForHiddenView = false;
        }
        public override void OnStopClient() { RestoreRenderers(); base.OnStopClient(); }
    }
}
