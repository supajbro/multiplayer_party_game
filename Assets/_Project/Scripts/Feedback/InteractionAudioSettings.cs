using System;
using UnityEngine;

namespace CouchGuys.Feedback
{
    public enum InteractionCue
    {
        Grab, Release, CargoLoad, CargoUnload, CouchImpact, CouchDrag,
        Pickup, Equip, ReloadStart, ReloadComplete, ThrowCharge, ThrowReady, Throw, Drop,
        Shutdown, Reboot, Revive, Exhausted, Recharged, TruckEnter, TruckExit,
        BoardEnter, BoardExit, TrolleyGrab, TrolleyRelease, TrolleyRoll,
        GrappleAttach, GrapplePull, GrappleRelease, Depleted,
        RailgunCharge, RailgunBeam, Overheat, Cooled, Recycle, Emote, Hit, Elimination, HealingUse,
        SpeedBoostPickup, FenceBump, FenceBreak, GrillBreak, GrillLidImpact
    }

    [CreateAssetMenu(menuName = "Couch Guys/Interaction Audio")]
    public sealed class InteractionAudioSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Cue
        {
            public InteractionCue Id;
            public AudioClip Clip;
            [Range(0f, 1f)] public float Volume = .5f;
            [Range(0f, .2f)] public float PitchVariation = .04f;
            [Min(.1f)] public float MinimumDistance = 1.5f;
            [Min(1f)] public float MaximumDistance = 22f;
        }

        public InteractionAudioVoice VoicePrefab;
        [Range(0f, 1f)] public float MasterVolume = .8f;
        [Range(8, 96)] public int MaximumVoices = 40;
        [Min(.01f)] public float FadeSeconds = .09f;
        public Cue[] Cues = Array.Empty<Cue>();

        public Cue Find(InteractionCue id)
        {
            foreach (var cue in Cues) if (cue != null && cue.Id == id) return cue;
            return null;
        }
    }
}
