using CouchGuys.Feedback;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class SpeedBoostAudioTests
    {
        [Test]
        public void OrbHasSavedSpatialAuraAudibleOnApproach()
        {
            var orb = AssetDatabase.LoadAssetAtPath<SpeedBoostOrb>("Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab");
            var source = (AudioSource)new SerializedObject(orb).FindProperty("m_auraSource").objectReferenceValue;
            Assert.That(source, Is.Not.Null);
            Assert.That(source.gameObject, Is.SameAs(orb.gameObject));
            Assert.That(AssetDatabase.GetAssetPath(source.clip), Is.EqualTo(
                "Assets/_Project/Audio/Misc/tommasomotteran-holy-aura-resonance-magical-energy-loop-533856.mp3"));
            Assert.That(source.loop, Is.True);
            Assert.That(source.playOnAwake, Is.False, "Client spawning starts audio; dedicated servers stay silent.");
            Assert.That(source.spatialBlend, Is.EqualTo(1f));
            Assert.That(source.rolloffMode, Is.EqualTo(AudioRolloffMode.Linear));
            Assert.That(source.minDistance, Is.EqualTo(10f));
            Assert.That(source.maxDistance, Is.EqualTo(45f));
            Assert.That(source.dopplerLevel, Is.Zero);
            Assert.That(source.ignoreListenerVolume, Is.False);
            float gainAtTwentyFiveMetres = source.volume * (1f - Mathf.InverseLerp(source.minDistance, source.maxDistance, 25f));
            Assert.That(gainAtTwentyFiveMetres, Is.GreaterThan(.3f), "The aura should carry beyond the pillow surface.");
        }

        [Test]
        public void PickupUsesBassImpactThroughExistingEffectsVoice()
        {
            var settings = AssetDatabase.LoadAssetAtPath<InteractionAudioSettings>(
                "Assets/_Project/Resources/Audio/InteractionAudioSettings.asset");
            var cue = settings.Find(InteractionCue.SpeedBoostPickup);
            Assert.That(cue, Is.Not.Null);
            Assert.That(settings.VoicePrefab, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(cue.Clip), Is.EqualTo(
                "Assets/_Project/Audio/Misc/black_kumizhi-cyberpunk-bass-impact-effect-479138.mp3"));
            Assert.That(cue.Volume * settings.MasterVolume, Is.GreaterThan(0f));
            Assert.That(cue.PitchVariation, Is.Zero);
        }
    }
}
