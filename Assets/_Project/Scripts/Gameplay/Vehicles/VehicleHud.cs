using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Vehicle interaction prompts; truck health is presented by the saved player HUD.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(PlayerTruckInteractor))]
    [DisallowMultipleComponent]
    public sealed class VehicleHud : MonoBehaviour
    {
        private PlayerTruckInteractor m_interactor;
        private PlayerCouchCarrier m_carrier;

        private void Awake() { m_interactor = GetComponent<PlayerTruckInteractor>(); m_carrier = GetComponent<PlayerCouchCarrier>(); }

        private TruckController m_promptTruck;
        private int m_promptSeat = -2;
        private string m_entryPrompt;

        // Preserve the existing priority and labels; cache the only composed label.
        public string GetInteractionPrompt(out float progress, out float duration)
        {
            progress = m_interactor.HoldProgress;
            duration = 0f;
            if (m_interactor.HasFlameCouchInteraction) { progress = 0f; return m_interactor.WorldInteractionPrompt; }
            if (TryGetComponent(out PlayerShoppingTrolleyInteractor trolley))
            { string prompt=trolley.InteractionPrompt; if(!string.IsNullOrEmpty(prompt)){progress=0;return prompt;} }
            if (TryGetComponent(out PlayerHoverboardInteractor hoverboard))
            {
                string hoverboardPrompt = hoverboard.InteractionPrompt;
                if (!string.IsNullOrEmpty(hoverboardPrompt)) { progress = 0f; return hoverboardPrompt; }
            }
            TruckController truck = m_interactor.CurrentTruck;
            if (truck != null)
            {
                duration = truck.Settings.ExitHoldDuration;
                return duration > 0f ? "Hold E to Exit" : "Press E to Exit";
            }
            string world = m_interactor.WorldInteractionPrompt;
            if (!string.IsNullOrEmpty(world)) return world;
            string sled = m_carrier != null ? m_carrier.SledInteractionPrompt : null;
            if (!string.IsNullOrEmpty(sled))
            {
                progress = m_carrier.LoadProgress;
                duration = m_carrier.LoadDuration;
                return sled;
            }
            truck = m_interactor.NearbyTruck;
            if (truck == null) return null;
            int seat = truck.FindEntrySeat(m_interactor.transform.position);
            if (truck != m_promptTruck || seat != m_promptSeat)
            {
                m_promptTruck = truck;
                m_promptSeat = seat;
                string action = truck.Settings.EnterHoldDuration > 0f ? "Hold" : "Press";
                m_entryPrompt = $"{action} E to {(seat == 0 ? "Drive" : "Ride in")} {truck.Settings.DisplayName}";
            }
            duration = truck.Settings.EnterHoldDuration;
            return m_entryPrompt;
        }

    }
}
