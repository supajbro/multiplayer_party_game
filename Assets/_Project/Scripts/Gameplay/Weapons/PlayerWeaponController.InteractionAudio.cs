using CouchGuys.Feedback;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        public bool InteractionGrappleAttached => m_grappleAttached.Value;
        public bool InteractionRailgunCharging => RailgunEquipped && m_railgunState.Value.Charging;
        public bool InteractionThrowCharging => m_releaseSlot >= 0 && CanReleaseItemLocally;
        public bool InteractionThrowReady => InteractionThrowCharging && Time.unscaledTime - m_releaseStartedAt >= ThrowHoldDuration;
        public float InteractionThrowFraction => InteractionThrowCharging ? Mathf.Clamp01((Time.unscaledTime - m_releaseStartedAt) / ThrowHoldDuration) : 0f;

        [Server]
        internal void PlayPickupAudioServer()
        {
            if (Owner.IsValid) PlayInteractionAudioTargetRpc(Owner, InteractionCue.Pickup);
        }

        [Server]
        private void PlayReleaseAudioServer(bool thrown, bool stored)
        {
            PlayReleaseAudioObserversRpc(stored ? InteractionCue.CargoLoad : thrown ? InteractionCue.Throw : InteractionCue.Drop);
        }

        [TargetRpc]
        private void PlayInteractionAudioTargetRpc(NetworkConnection owner, InteractionCue cue)
        {
            if (IsOwner) InteractionAudioVoice.Play(cue, transform.position, 1f, true);
        }

        [ObserversRpc]
        private void PlayReleaseAudioObserversRpc(InteractionCue cue) => InteractionAudioVoice.Play(cue, transform.position);
    }
}
