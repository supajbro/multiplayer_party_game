using CouchGuys.Gameplay.Delivery;
using CouchGuys.Networking;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.UI
{
    [DefaultExecutionOrder(310)]
    public sealed class DeliveryHouseArrow : MonoBehaviour
    {
        [SerializeField] private DeliveryArrowGraphic m_graphic;
        [SerializeField] private Canvas m_canvas;
        [SerializeField, Min(0f)] private float m_roofClearance = 1.1f;
        [SerializeField, Min(0f)] private float m_bobAmplitude = .25f;
        [SerializeField, Min(.1f)] private float m_bobPeriod = 2.8f;
        [SerializeField, Min(.001f)] private float m_worldScale = .04f;
        [SerializeField, Min(1f)] private float m_minimumHeightPixels = 38f;
        [SerializeField, Min(1f)] private float m_maximumHeightPixels = 56f;
        private DeliveryDestination m_destination;
        private Vector3 m_anchor;
        private float m_phase;

        public void Bind(DeliveryDestination destination, Color colour)
        {
            bool changed = m_destination != destination;
            m_destination = destination;
            if (m_graphic != null) m_graphic.color = colour;
            if (changed) m_phase = 0f;
            m_anchor = RoofPosition(destination);
            transform.position = m_anchor + Vector3.up * m_roofClearance;
        }

        public static Vector3 RoofPosition(DeliveryDestination destination)
        {
            if (destination == null) return Vector3.zero;
            var property = destination.GetComponent<GeneratedProperty>();
            Transform visual = property != null && property.VisualRoot != null
                ? property.VisualRoot : destination.transform;
            bool found = false;
            Bounds bounds = default;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return found ? new Vector3(bounds.center.x, bounds.max.y, bounds.center.z)
                : destination.transform.position + Vector3.up * 6f;
        }

        private void LateUpdate()
        {
            Camera camera = NetworkPlayerOwnership.LocalPlayer != null
                ? NetworkPlayerOwnership.LocalPlayer.PlayerCamera : null;
            Present(camera, Time.deltaTime);
        }

        // Also used by non-interactive rendering to sample the actual prefab and motion.
        public void Present(Camera camera, float deltaTime)
        {
            bool visible = m_destination != null && m_destination.isActiveAndEnabled &&
                camera != null && camera.isActiveAndEnabled;
            if (m_canvas != null) m_canvas.enabled = visible;
            if (!visible) return;
            m_phase = Mathf.Repeat(m_phase + deltaTime, Mathf.Max(.1f, m_bobPeriod));
            transform.position = m_anchor + Vector3.up * (m_roofClearance +
                Mathf.Sin(m_phase / Mathf.Max(.1f, m_bobPeriod) * Mathf.PI * 2f) * m_bobAmplitude);
            transform.rotation = camera.transform.rotation;
            float depth = Vector3.Dot(transform.position - camera.transform.position, camera.transform.forward);
            if (depth <= camera.nearClipPlane) { if (m_canvas != null) m_canvas.enabled = false; return; }
            float viewHeight = camera.orthographic ? camera.orthographicSize * 2f :
                2f * depth * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float pixels = camera.pixelHeight / Mathf.Max(.001f, viewHeight);
            float height = ((RectTransform)transform).rect.height;
            float scale = Mathf.Clamp(m_worldScale,
                m_minimumHeightPixels / Mathf.Max(1f, height * pixels),
                Mathf.Max(m_minimumHeightPixels, m_maximumHeightPixels) / Mathf.Max(1f, height * pixels));
            transform.localScale = Vector3.one * scale;
        }
    }
}
