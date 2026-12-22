using CouchGuys.Feedback;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class LocalEffectPoolTests
    {
        [Test]
        public void PoolStagesInactiveAndTracersHaveNoGameplayComponents()
        {
            var settings = Resources.Load<LocalEffectSettings>("Feedback/LocalEffects");
            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.PoolPrefab, Is.Not.Null);
            var pool = new SerializedObject(settings.PoolPrefab);
            var staging = pool.FindProperty("m_inactive").objectReferenceValue as Transform;
            Assert.That(staging, Is.Not.Null);
            Assert.That(staging.IsChildOf(settings.PoolPrefab.transform), Is.True);
            Assert.That(staging.gameObject.activeSelf, Is.False);
            var tracer = pool.FindProperty("m_tracer").objectReferenceValue as EnemyBulletVisual;
            Assert.That(tracer, Is.Not.Null);
            Assert.That(tracer.GetComponentInChildren<Collider>(true), Is.Null);
            Assert.That(tracer.GetComponentInChildren<NetworkObject>(true), Is.Null);
            Assert.That(tracer.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            Assert.That(tracer.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.Null);
        }

        [TestCase("Weapons/RocketExplosionVfx")]
        [TestCase("Vehicles/VehicleExplosionVfx")]
        public void ExplosionVariantsCanBeReplayedLocally(string asset)
        {
            var set = AssetDatabase.LoadAssetAtPath<ExplosionVfxSet>($"Assets/_Project/Settings/{asset}.asset");
            var variants = new SerializedObject(set).FindProperty("m_prefabs");
            Assert.That(variants.arraySize, Is.Positive);
            for (int i = 0; i < variants.arraySize; i++)
            {
                var prefab = variants.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                Assert.That(prefab, Is.Not.Null);
                Assert.That(prefab.GetComponentInChildren<NetworkObject>(true), Is.Null);
                foreach (var system in prefab.GetComponentsInChildren<ParticleSystem>(true))
                    Assert.That(system.main.stopAction, Is.Not.EqualTo(ParticleSystemStopAction.Destroy), system.name);
            }
        }
    }
}
