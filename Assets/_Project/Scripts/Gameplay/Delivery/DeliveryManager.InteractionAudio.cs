using CouchGuys.Feedback;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Delivery
{
    public sealed partial class DeliveryManager
    {
        [Server]
        internal void PlayRecyclingAudioServer(Vector3 position) => PlayRecyclingAudioObserversRpc(position);

        // Use the persistent manager so the cue survives the recycled pickup's despawn.
        [ObserversRpc]
        private void PlayRecyclingAudioObserversRpc(Vector3 position) =>
            InteractionAudioVoice.Play(InteractionCue.Recycle, position);
    }
}
