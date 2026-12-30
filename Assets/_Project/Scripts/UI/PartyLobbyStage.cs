using System;
using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.UI
{
    /// <summary>Saved rings and saved robot variants, switched without constructing hierarchies.</summary>
    public sealed class PartyLobbyStage : MonoBehaviour
    {
        [Serializable]
        public sealed class Slot
        {
            public GameObject Root;
            [NonSerialized] public int ShownRobot = -1;
            [NonSerialized] public RobotColour ShownColour;
            [Tooltip("Matches the order in PlayerCharacters. All variants are saved prefab instances.")]
            public GameObject[] Robots = Array.Empty<GameObject>();
            [Tooltip("Conservative local envelope including idle animation, hands, antennae and the floor ring. Validate when replacing models.")]
            public Bounds PreviewEnvelope = new Bounds(new Vector3(0, 1.5f, 0), new Vector3(3.2f, 3.1f, 2.4f));
        }
        public Slot[] Slots = Array.Empty<Slot>();
        public GameObject SoloRing;
        [Tooltip("Saved solo-ring geometry; the home menu scales it independently of the robot.")]
        public Transform SoloSelectionRing;
        public GameObject[] SoloRobots = Array.Empty<GameObject>();
        [SerializeField, Min(1)] private float m_presentationDepth = 16;
        [SerializeField, Range(0, 1)] private float m_ringViewportHeight = .235f;
        [SerializeField, Min(1)] private float m_referenceScreenHeight = 1080;
        [SerializeField, Min(0)] private float m_previewPadding = 16;
        private readonly Vector3[] m_corners = new Vector3[4];
        private Rect[] m_lastRegions;
        private Matrix4x4 m_lastCamera;
        private Matrix4x4 m_lastProjection;

        public void AlignWithCards(Camera camera, PartyLobbyView view)
        {
            if (camera == null || view == null) return;
            var canvas = view.GetComponentInParent<Canvas>();
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            bool cameraChanged = m_lastCamera != camera.worldToCameraMatrix || m_lastProjection != camera.projectionMatrix;
            m_lastCamera = camera.worldToCameraMatrix;
            m_lastProjection = camera.projectionMatrix;
            if (m_lastRegions == null || m_lastRegions.Length != Slots.Length) m_lastRegions = new Rect[Slots.Length];
            for (int i = 0; i < Slots.Length && i < view.Cards.Length; i++)
            {
                if (view.Cards[i].PreviewBounds != null)
                {
                    view.Cards[i].PreviewBounds.GetWorldCorners(m_corners);
                    var min = RectTransformUtility.WorldToScreenPoint(uiCamera, m_corners[0]);
                    var max = RectTransformUtility.WorldToScreenPoint(uiCamera, m_corners[2]);
                    float padding = m_previewPadding * canvas.scaleFactor;
                    var region = Rect.MinMaxRect(min.x + padding, min.y + padding, max.x - padding, max.y - padding);
                    if (cameraChanged || region != m_lastRegions[i])
                    {
                        FitPreview(camera, Slots[i], region);
                        m_lastRegions[i] = region;
                    }
                    continue;
                }
                var rect = view.Cards[i].Root.transform as RectTransform;
                var screen = RectTransformUtility.WorldToScreenPoint(uiCamera, rect.TransformPoint(rect.rect.center));
                var viewport = camera.ScreenToViewportPoint(screen);
                Slots[i].Root.transform.localScale = Vector3.one * (canvas.scaleFactor * m_referenceScreenHeight / Mathf.Max(1, camera.pixelHeight));
                Slots[i].Root.transform.position = camera.ViewportToWorldPoint(new Vector3(viewport.x, m_ringViewportHeight, m_presentationDepth));
            }
        }

        private void FitPreview(Camera camera, Slot slot, Rect region)
        {
            if (region.width <= 0 || region.height <= 0) return;
            var root = slot.Root.transform;
            root.localScale = Vector3.one;
            root.position = camera.ScreenToWorldPoint(new Vector3(region.center.x, region.center.y, m_presentationDepth));
            // Fit a saved animation envelope, not the current pose: no breathing/idle scale pumping.
            for (int pass = 0; pass < 2; pass++)
            {
                var projected = ProjectEnvelope(camera, slot);
                root.localScale *= Mathf.Min(region.width / Mathf.Max(1, projected.width), region.height / Mathf.Max(1, projected.height));
            }
            var fitted = ProjectEnvelope(camera, slot);
            var from = camera.ScreenToWorldPoint(new Vector3(fitted.center.x, fitted.yMin, m_presentationDepth));
            var to = camera.ScreenToWorldPoint(new Vector3(region.center.x, region.yMin, m_presentationDepth));
            root.position += to - from;
        }

        private static Rect ProjectEnvelope(Camera camera, Slot slot)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            var bounds = slot.PreviewEnvelope;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var point = camera.WorldToScreenPoint(slot.Root.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z))));
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public void SetLobbyVisible(bool visible)
        {
            foreach (var slot in Slots) slot.Root.SetActive(visible);
            if (SoloRing != null) SoloRing.SetActive(!visible);
        }

        public void Present(IReadOnlyList<LobbyCrewMember> members, int capacity, PlayerCharacterCatalog catalog)
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                var slot = Slots[i];
                slot.Root.SetActive(i < capacity);
                int selected = i < members.Count && catalog != null ? catalog.FindIndex(members[i].CharacterId) : -1;
                for (int j = 0; j < slot.Robots.Length; j++) slot.Robots[j].SetActive(j == selected);
                if (selected >= 0 && selected < slot.Robots.Length &&
                    (slot.ShownRobot != selected || slot.ShownColour != members[i].Colour))
                {
                    slot.ShownColour = members[i].Colour;
                    RobotPalette.Apply(slot.Robots[selected], slot.ShownColour);
                }
                slot.ShownRobot = selected;
            }
        }
    }
}
