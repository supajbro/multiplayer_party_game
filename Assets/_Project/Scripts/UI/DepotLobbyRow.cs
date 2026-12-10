using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    public sealed class DepotLobbyRow : MonoBehaviour
    {
        public Button JoinButton;
        public TMP_Text HostName;
        public TMP_Text PlayerCount;
        public TMP_Text ActionLabel;
        public ulong LobbyId { get; private set; }
        public bool IsFull { get; private set; }

        public void Bind(ulong id, string host, int current, int maximum, bool busy, UnityEngine.Events.UnityAction join)
        {
            LobbyId = id;
            HostName.text = host;
            PlayerCount.text = $"{current} / {maximum}";
            IsFull = maximum <= 0 || current >= maximum;
            ActionLabel.text = IsFull ? "Full" : "Join";
            SetAvailable(!busy);
            JoinButton.onClick.RemoveAllListeners();
            JoinButton.onClick.AddListener(join);
        }

        public void SetAvailable(bool available) => JoinButton.interactable = available && !IsFull;
    }
}
