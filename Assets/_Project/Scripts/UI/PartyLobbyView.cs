using System;
using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace CouchGuys.UI
{
    /// <summary>Updates the four authored cards; all geometry lives in the saved screen prefab.</summary>
    public sealed class PartyLobbyView : MonoBehaviour
    {
        [Serializable]
        public sealed class Card
        {
            public GameObject Root;
            public GameObject Occupied;
            public Button Invite;
            public TMP_Text Name, Role, Robot, Status;
            public Graphic LocalBorder;
            public RectTransform PreviewBounds;
            public GameObject EmptyLabel;
            public Graphic ReadyMark;
            public GameObject Hologram, HostBadge, EndCap, Connector;
        }

        [Header("Dock dimensions in reference canvas units")]
        public Vector2 Pair = new Vector2(760, 324);
        public Vector2 Trio = new Vector2(558, 306);
        public Vector2 Quartet = new Vector2(430, 302);
        public float DockBottom = -274;
        [Tooltip("Left anchors for checked and unchecked status text on the dock display.")]
        public Vector2 StatusInsets = new Vector2(.619f, .57f);
        private int m_memberCount;
        private static readonly int ProjectionClock = Shader.PropertyToID("_CrewProjectionClock");

        private void Update()
        {
            // The lobby can run while gameplay time is paused.
            Shader.SetGlobalVector(ProjectionClock, new Vector4(Time.unscaledTime, GameSettings.ReducedMotion ? 0 : 1, 0, 0));
        }

        private void OnDisable() => Shader.SetGlobalVector(ProjectionClock, Vector4.zero);

        public Button ChangeRobot;
        public TMP_Text Visibility;
        public Card[] Cards = Array.Empty<Card>();
        public Color ReadyColor = new Color32(137, 230, 165, 255);
        public Color WaitingColor = new Color32(255, 191, 71, 255);
        [Header("Saved crew presentation")]
        public TMP_Text Title;
        public Vector2 LogoPosition = Vector2.zero;
        public Vector2 LogoSize = new Vector2(250, 133);
        public Vector2 PromptPosition = Vector2.zero;
        public Button PrimaryAction, InviteAction, LeaveAction;
        public TMP_Text ActionMessage;
        public Graphic PrimarySurface, ActionIcon;
        public Color PrimaryColor = new Color32(255, 174, 30, 255);
        public Color DisabledColor = new Color32(53, 76, 90, 255);
        public Color PrimaryTextColor = new Color32(20, 41, 54, 255);
        public Color DisabledTextColor = new Color32(255, 243, 216, 255);
        public Color ErrorColor = new Color32(255, 130, 117, 255);

        public void Present(IReadOnlyList<LobbyCrewMember> members, int capacity, PlayerCharacterCatalog catalog, bool loading)
        {
            m_memberCount = members.Count;
            capacity = Mathf.Clamp(capacity, 1, Cards.Length);
            var size = capacity <= 2 ? Pair : capacity == 3 ? Trio : Quartet;
            for (int i = 0; i < Cards.Length; i++)
            {
                var card = Cards[i];
                bool occupied = i < members.Count;
                card.Root.SetActive(i < capacity);
                if (card.Connector != null)
                {
                    var dock = (RectTransform)card.Root.transform;
                    dock.sizeDelta = size;
                    dock.anchoredPosition = new Vector2((i - (capacity - 1) * .5f) * size.x, DockBottom);
                    card.Connector.SetActive(i < capacity - 1);
                    card.EndCap.SetActive(i == capacity - 1);
                    card.Hologram.SetActive(!occupied);
                    card.HostBadge.SetActive(occupied && members[i].IsHost);
                }
                card.Occupied.SetActive(occupied);
                card.Invite.gameObject.SetActive(!occupied);
                card.Invite.interactable = !loading;
                if (card.EmptyLabel != null) card.EmptyLabel.SetActive(!occupied);
                card.LocalBorder.enabled = occupied && members[i].IsLocal;
                if (card.ReadyMark != null)
                {
                    card.ReadyMark.gameObject.SetActive(occupied && !loading && (members[i].IsReady || members[i].IsHost));
                    card.ReadyMark.color = ReadyColor;
                }
                if (!occupied) continue;
                var member = members[i];
                card.Name.text = member.Name;
                card.Role.text = member.IsHost ? (member.IsLocal ? "HOST / YOU" : "HOST") : member.IsLocal ? "YOU" : "CREW";
                card.Robot.text = catalog != null && catalog.Count > 0 ? catalog[catalog.FindIndex(member.CharacterId)].DisplayName : "Selecting robot";
                bool ready = !loading && (member.IsReady || member.IsHost);
                card.Status.text = loading ? "Loading..." : ready ? "Ready" : "Not ready";
                card.Status.color = ready ? ReadyColor : WaitingColor;
                if (card.Connector != null)
                {
                    // Use the checkmark space for longer status messages.
                    card.Status.rectTransform.anchorMin = new Vector2(ready ? StatusInsets.x : StatusInsets.y, card.Status.rectTransform.anchorMin.y);
                    card.Status.alignment = ready ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
                }
            }
            ChangeRobot.interactable = !loading;
        }

        public void PresentActions(bool owner, bool localReady, bool hosting, bool allReady, bool loading, bool hasSpace, string statusError = null)
        {
            if (PrimaryAction == null) return;
            PrimaryAction.interactable = !loading && (!owner || hosting && allReady);
            var label = PrimaryAction.GetComponent<DepotMenuButton>().Label;
            label.text = loading ? "Loading..." : owner ? "Start Game" : localReady ? "Unready" : "Ready Up";
            label.color = PrimaryAction.interactable ? PrimaryTextColor : DisabledTextColor;
            if (ActionIcon != null) ActionIcon.color = label.color;
            if (PrimarySurface != null) PrimarySurface.color = PrimaryAction.interactable ? PrimaryColor : DisabledColor;
            InviteAction.interactable = !loading && hasSpace;
            LeaveAction.interactable = !loading;
            if (!loading) LinkControls();
            ActionMessage.text = loading ? "Loading the neighbourhood..." : owner
                ? allReady ? (m_memberCount == 1 ? "You can start solo" : "Everyone is ready!") : "Waiting for your crew to ready up."
                : localReady ? "You're ready. Waiting for the host." : "Choose your robot, then ready up.";
            ActionMessage.color = string.IsNullOrEmpty(statusError) ? DisabledTextColor : ErrorColor;
            if (!string.IsNullOrEmpty(statusError)) ActionMessage.text = statusError;
            // Keep focus on this page when a roster update disables the selected action.
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(transform) &&
                (!selected.activeInHierarchy || selected.TryGetComponent<Selectable>(out var control) && !control.IsInteractable()))
                EventSystem.current.SetSelectedGameObject(loading ? null : ChangeRobot.gameObject);
            else if (selected == null && !loading && isActiveAndEnabled && GetComponent<DepotMenuPage>().Group.interactable && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(PrimaryAction.interactable ? PrimaryAction.gameObject : ChangeRobot.gameObject);
        }

        // Keep the invite row reachable when Start is disabled or a friend fills a bay.
        private void LinkControls()
        {
            Button first = null, last = null;
            var primary = PrimaryAction.interactable ? PrimaryAction : null;
            foreach (var card in Cards)
            {
                if (!card.Root.activeSelf || !card.Invite.gameObject.activeSelf) continue;
                if (first == null) first = card.Invite;
                if (last != null)
                {
                    var previous = last.navigation;
                    previous.selectOnRight = card.Invite;
                    last.navigation = previous;
                }
                card.Invite.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnLeft = last, selectOnUp = LeaveAction,
                    selectOnDown = primary != null ? primary : ChangeRobot
                };
                last = card.Invite;
            }
            ChangeRobot.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = first != null ? first : LeaveAction,
                selectOnRight = primary != null ? primary : first
            };
            PrimaryAction.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = ChangeRobot, selectOnUp = last != null ? last : LeaveAction
            };
            LeaveAction.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnDown = last != null ? last : primary != null ? primary : ChangeRobot
            };
        }
    }
}
