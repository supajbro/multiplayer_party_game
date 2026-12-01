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

        public void Bind(ulong id, string host, int current, int maximum, bool busy, UnityEngine.Events.UnityAction join)
        {
            LobbyId = id;
            HostName.text = host;
            PlayerCount.text = $"{current} / {maximum}";
            ActionLabel.text = current >= maximum ? "Full" : "Join";
            JoinButton.interactable = !busy && maximum > 0 && current < maximum;
            JoinButton.onClick.RemoveAllListeners();
            JoinButton.onClick.AddListener(join);
        }
    }
}
