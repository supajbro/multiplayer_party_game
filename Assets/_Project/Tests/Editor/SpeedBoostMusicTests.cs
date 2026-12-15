using System.Reflection;
using CouchGuys.Gameplay.Depot;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class SpeedBoostMusicTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_root;
        private NeighbourhoodMusic m_music;
        private AudioSource m_source;
        private AudioClip m_clip;

        private void Set(string field, object value) => typeof(NeighbourhoodMusic).GetField(field, Private).SetValue(m_music, value);
        private float Get(string field) => (float)typeof(NeighbourhoodMusic).GetField(field, Private).GetValue(m_music);
        private void Tick(bool active, float delta) => typeof(NeighbourhoodMusic).GetMethod("TickBoostMusic", Private).Invoke(m_music, new object[] { active, delta });

        [SetUp]
        public void SetUp()
        {
            m_root = new GameObject("Boost music test");
            m_source = m_root.AddComponent<AudioSource>();
            m_music = m_root.AddComponent<NeighbourhoodMusic>();
            m_clip = AudioClip.Create("Test loop", 44100, 1, 44100, false);
            Set("m_boostSource", m_source);
            Set("m_boostClip", m_clip);
            typeof(NeighbourhoodMusic).GetMethod("Awake", Private).Invoke(m_music, null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_root);
            Object.DestroyImmediate(m_clip);
        }

        [Test]
        public void SavedDepotHasDedicatedLoopingBoostSource()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab");
            var music = new SerializedObject(prefab.GetComponent<NeighbourhoodMusic>());
            var source = (AudioSource)music.FindProperty("m_boostSource").objectReferenceValue;
            var clip = (AudioClip)music.FindProperty("m_boostClip").objectReferenceValue;
            Assert.That(source, Is.Not.Null);
            Assert.That(source, Is.Not.SameAs(music.FindProperty("m_source").objectReferenceValue));
            Assert.That(source, Is.Not.SameAs(music.FindProperty("m_rogueSource").objectReferenceValue));
            Assert.That(source.clip, Is.SameAs(clip));
            Assert.That(source.loop, Is.True);
            Assert.That(source.playOnAwake, Is.False);
            Assert.That(source.spatialBlend, Is.Zero);
            Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo("Assets/_Project/Audio/Jingles/couch_guys_double_boost_loop.wav"));
        }

        [Test]
        public void BoostWaitsForNormalMusicThenFadesOutBeforeRestoringIt()
        {
            Tick(true, .75f);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(.5f).Within(.001f));
            Assert.That(Get("m_boostLevel"), Is.Zero);
            Tick(true, .75f);
            Assert.That(Get("m_normalMusicGain"), Is.Zero);
            Tick(true, 2f);
            Assert.That(Get("m_boostLevel"), Is.EqualTo(1f));
            Tick(true, 1f); // Refreshing the active boost must not restart its envelope.
            Assert.That(Get("m_boostLevel"), Is.EqualTo(1f));
            Tick(false, 1f);
            Assert.That(Get("m_boostLevel"), Is.EqualTo(.5f).Within(.001f));
            Assert.That(Get("m_normalMusicGain"), Is.Zero);
            Tick(false, 1f);
            Assert.That(Get("m_boostLevel"), Is.Zero);
            Tick(false, 2.5f);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(1f));
            Assert.That(m_source.volume, Is.Zero);
        }

        [Test]
        public void EarlyExpiryAndRecollectionReverseFromCurrentGain()
        {
            Tick(true, .75f);
            Tick(false, .25f);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(.6f).Within(.001f));
            Tick(true, .3f);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(.4f).Within(.001f));
            Tick(true, 3f);
            Tick(false, 1f);
            Tick(true, .5f);
            Assert.That(Get("m_boostLevel"), Is.EqualTo(.75f).Within(.001f));
            typeof(NeighbourhoodMusic).GetMethod("Suspend", Private).Invoke(m_music, null);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(1f));
            Assert.That(Get("m_boostLevel"), Is.Zero);
            Assert.That(m_source.volume, Is.Zero);
        }

        [Test]
        public void MissingBoostClipLeavesNormalMusicAudible()
        {
            Set("m_boostClip", null);
            Tick(true, 10f);
            Assert.That(Get("m_normalMusicGain"), Is.EqualTo(1f));
            Assert.That(Get("m_boostLevel"), Is.Zero);
        }
    }
}
