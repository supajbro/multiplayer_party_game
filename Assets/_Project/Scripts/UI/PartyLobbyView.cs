using System;
using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        }

        public Button ChangeRobot;
        public TMP_Text Visibility;
        public Card[] Cards = Array.Empty<Card>();
        public Color ReadyColor = new Color32(137, 230, 165, 255);
        public Color WaitingColor = new Color32(255, 191, 71, 255);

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
                card.LocalBorder.enabled = occupied && members[i].IsLocal;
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
    }
}
