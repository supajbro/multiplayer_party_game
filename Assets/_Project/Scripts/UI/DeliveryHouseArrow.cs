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
        [SerializeField, Min(0f)] private float m_roofClearance = .65f;
        [SerializeField, Min(0f)] private float m_bobAmplitude = .25f;
        [SerializeField, Min(.1f)] private float m_bobPeriod = 2.8f;
        [SerializeField, Min(.001f)] private float m_worldScale = .04f;
        [SerializeField, Min(1f)] private float m_minimumHeightPixels = 82f;
        [SerializeField, Min(1f)] private float m_maximumHeightPixels = 102f;
        private DeliveryDestination m_destination;
        private Vector3 m_anchor;
        private float m_phase;
        private int m_hudFrame = -1;

        // The local HUD draws a timed badge in place of the standalone world beacon.
        public Vector3 ClaimAnchor()
        {
            m_hudFrame = Time.frameCount;
            return m_anchor + Vector3.up * m_roofClearance;
        }

        public void Bind(DeliveryDestination destination, Color colour)
        {
            bool changed = m_destination != destination;
            m_destination = destination;
            if (m_graphic != null) m_graphic.color = colour;
            if (changed) m_phase = 0f;
            m_anchor = RoofPosition(destination);
            if (changed && m_canvas != null) m_canvas.enabled = false;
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
            bool visible = m_hudFrame != Time.frameCount && m_destination != null && m_destination.isActiveAndEnabled &&
                camera != null && camera.isActiveAndEnabled;
            if (!visible)
            {
                if (m_canvas != null) m_canvas.enabled = false;
                return;
            }
            m_phase = Mathf.Repeat(m_phase + deltaTime, Mathf.Max(.1f, m_bobPeriod));
            var roof = m_anchor + Vector3.up * (m_roofClearance +
                Mathf.Sin(m_phase / Mathf.Max(.1f, m_bobPeriod) * Mathf.PI * 2f) * m_bobAmplitude);

            var target = camera.WorldToViewportPoint(roof);
            if (target.z <= camera.nearClipPlane)
            {
                if (m_canvas != null) m_canvas.enabled = false;
                return;
            }

            if (m_canvas != null) m_canvas.enabled = true;
            // Project onto a plane just inside the camera so foreground scenery cannot hide a waypoint.
            float depth = target.z;
            target.z = camera.nearClipPlane + .05f;

            float viewHeight = camera.orthographic ? camera.orthographicSize * 2f :
                2f * depth * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            float height = ((RectTransform)transform).rect.height;
            float resolution = Mathf.Max(.75f, camera.pixelHeight / 1080f);
            float pixels = Mathf.Clamp(height * m_worldScale * camera.pixelHeight / viewHeight,
                m_minimumHeightPixels * resolution, Mathf.Max(m_minimumHeightPixels, m_maximumHeightPixels) * resolution);
            // Keep the badge intact when approaching a roof near the top of the view.
            if (target.y <= 1f)
                target.y = Mathf.Min(target.y, .98f - pixels / Mathf.Max(1, camera.pixelHeight));
            transform.SetPositionAndRotation(camera.ViewportToWorldPoint(target), camera.transform.rotation);
            float planeHeight = camera.orthographic ? viewHeight : viewHeight * target.z / depth;
            transform.localScale = Vector3.one * (pixels * planeHeight / Mathf.Max(1, camera.pixelHeight) / height);
        }
    }
}
