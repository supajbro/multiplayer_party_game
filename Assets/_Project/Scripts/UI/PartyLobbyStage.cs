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
            [Tooltip("Matches the order in PlayerCharacters. All variants are saved prefab instances.")]
            public GameObject[] Robots = Array.Empty<GameObject>();
        }
        public Slot[] Slots = Array.Empty<Slot>();
        public GameObject SoloRing;
        [Tooltip("Saved solo-ring geometry; the home menu scales it independently of the robot.")]
        public Transform SoloSelectionRing;
        public GameObject[] SoloRobots = Array.Empty<GameObject>();
        [SerializeField, Min(1)] private float m_presentationDepth = 16;
        [SerializeField, Range(0, 1)] private float m_ringViewportHeight = .235f;
        [SerializeField, Min(1)] private float m_referenceScreenHeight = 1080;

        public void AlignWithCards(Camera camera, PartyLobbyView view)
        {
            if (camera == null || view == null) return;
            var canvas = view.GetComponentInParent<Canvas>();
            var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            for (int i = 0; i < Slots.Length && i < view.Cards.Length; i++)
            {
                var rect = view.Cards[i].Root.transform as RectTransform;
                var screen = RectTransformUtility.WorldToScreenPoint(uiCamera, rect.TransformPoint(rect.rect.center));
                var viewport = camera.ScreenToViewportPoint(screen);
                Slots[i].Root.transform.localScale = Vector3.one * (canvas.scaleFactor * m_referenceScreenHeight / Mathf.Max(1, camera.pixelHeight));
                Slots[i].Root.transform.position = camera.ViewportToWorldPoint(new Vector3(viewport.x, m_ringViewportHeight, m_presentationDepth));
            }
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
            }
        }
    }
}
