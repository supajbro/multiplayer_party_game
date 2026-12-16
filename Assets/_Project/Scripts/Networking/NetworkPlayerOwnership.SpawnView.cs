using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Networking
{
    public sealed partial class NetworkPlayerOwnership
    {
        private float m_nextSpawnViewReport;
        private float m_spawnViewReceivedAt = float.NegativeInfinity;
        private Vector3 m_spawnViewPosition, m_spawnViewForward;
        private Plane[] m_spawnViewPlanes;

        private void ReportSpawnView()
        {
            if (!IsClientInitialized || !IsOwner || m_playerCamera == null ||
                !m_playerCamera.isActiveAndEnabled || Time.unscaledTime < m_nextSpawnViewReport) return;
            m_nextSpawnViewReport = Time.unscaledTime + .1f;
            var eye = m_playerCamera.transform;
            ReportSpawnViewServerRpc(eye.position, eye.rotation, m_playerCamera.fieldOfView,
                m_playerCamera.aspect, m_playerCamera.farClipPlane);
        }

        [ServerRpc]
        private void ReportSpawnViewServerRpc(Vector3 position, Quaternion rotation, float fieldOfView, float aspect, float farClip)
        {
            StoreSpawnView(position, rotation, fieldOfView, aspect, farClip);
        }

        private void StoreSpawnView(Vector3 position, Quaternion rotation, float fieldOfView, float aspect, float farClip)
        {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z) ||
                !float.IsFinite(rotation.x) || !float.IsFinite(rotation.y) || !float.IsFinite(rotation.z) || !float.IsFinite(rotation.w) ||
                !float.IsFinite(fieldOfView) || !float.IsFinite(aspect) || !float.IsFinite(farClip) ||
                fieldOfView < 1f || fieldOfView > 170f || aspect < .1f || aspect > 10f || farClip < 1f ||
                (position - transform.position).sqrMagnitude > 100f * 100f ||
                Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) > .01f) return;
            m_spawnViewPosition = position;
            m_spawnViewForward = rotation * Vector3.forward;
            // Widen the frustum to leave a margin for camera motion between reports.
            var projection = Matrix4x4.Perspective(Mathf.Min(179f, fieldOfView + 10f), aspect, .01f, Mathf.Min(10000f, farClip));
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            m_spawnViewPlanes = GeometryUtility.CalculateFrustumPlanes(projection * view);
            m_spawnViewReceivedAt = Time.unscaledTime;
        }

        public bool TryGetServerSpawnView(out Vector3 position, out Vector3 forward, out Plane[] planes)
        {
            // The host can use its current camera; a remote camera is only meaningful on its owner.
            if (IsServerInitialized && IsClientInitialized && IsOwner && m_playerCamera != null && m_playerCamera.isActiveAndEnabled)
                StoreSpawnView(m_playerCamera.transform.position, m_playerCamera.transform.rotation,
                    m_playerCamera.fieldOfView, m_playerCamera.aspect, m_playerCamera.farClipPlane);
            position = m_spawnViewPosition;
            forward = m_spawnViewForward;
            planes = m_spawnViewPlanes;
            return IsServerInitialized && planes != null && Time.unscaledTime - m_spawnViewReceivedAt <= .5f;
        }
    }
}
