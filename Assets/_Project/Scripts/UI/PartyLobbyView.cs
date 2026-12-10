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
        }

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
        public Graphic PrimarySurface;
        public Color PrimaryColor = new Color32(255, 174, 30, 255);
        public Color DisabledColor = new Color32(53, 76, 90, 255);
        public Color PrimaryTextColor = new Color32(20, 41, 54, 255);
        public Color DisabledTextColor = new Color32(255, 243, 216, 255);
        public Color ErrorColor = new Color32(255, 130, 117, 255);

        public void Present(IReadOnlyList<LobbyCrewMember> members, int capacity, PlayerCharacterCatalog catalog, bool loading)
        {
            for (int i = 0; i < Cards.Length; i++)
            {
                var card = Cards[i];
                bool occupied = i < members.Count;
                card.Root.SetActive(i < capacity);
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
                card.Role.text = member.IsHost ? (member.IsLocal ? "HOST  /  YOU" : "HOST") : member.IsLocal ? "YOU" : "CREW MEMBER";
                card.Robot.text = catalog != null && catalog.Count > 0 ? catalog[catalog.FindIndex(member.CharacterId)].DisplayName : "Selecting robot";
                card.Status.text = loading ? "Loading..." : member.IsReady || member.IsHost ? "Ready" : "Not ready";
                card.Status.color = member.IsReady || member.IsHost ? ReadyColor : WaitingColor;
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
            if (PrimarySurface != null) PrimarySurface.color = PrimaryAction.interactable ? PrimaryColor : DisabledColor;
            InviteAction.interactable = !loading && hasSpace;
            LeaveAction.interactable = !loading;
            ActionMessage.text = loading ? "Loading the neighbourhood..." : owner
                ? allReady ? "Everyone is ready. Let's go!" : "Waiting for your crew to ready up."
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
    }
}
