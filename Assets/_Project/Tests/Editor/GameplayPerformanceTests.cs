using System;
using System.Reflection;
using CouchGuys.Feedback;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Traffic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    public sealed class GameplayPerformanceTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void DenseQueriesGrowAndReuseStorageWithoutStaleHits()
        {
            var type = typeof(TrafficVehicleController).Assembly.GetType("CouchGuys.Gameplay.PhysicsQueryBuffer", true);
            object queries = Activator.CreateInstance(type);
            var root = new GameObject("Dense query test");
            try
            {
                Vector3 origin = new Vector3(45000, 500, 45000);
                for (int i = 1; i <= 40; i++)
                {
                    var cube = new GameObject();
                    cube.transform.SetParent(root.transform);
                    cube.transform.position = origin + Vector3.forward * i * 2;
                    cube.AddComponent<BoxCollider>();
                }
                Physics.SyncTransforms();
                var ray = type.GetMethod("Raycast", Instance, null, new[] { typeof(Ray), typeof(float),
                    typeof(int), typeof(QueryTriggerInteraction) }, null);
                ArraySegment<RaycastHit> Cast(float range) => (ArraySegment<RaycastHit>)ray.Invoke(queries,
                    new object[] { new Ray(origin, Vector3.forward), range, ~0, QueryTriggerInteraction.Ignore });
                var hits = Cast(90);
                Assert.That(hits.Count, Is.EqualTo(40));
                var shortRay = Cast(3);
                Assert.That(shortRay.Count, Is.EqualTo(1));
                Assert.That(shortRay.Array, Is.SameAs(hits.Array));
                var sphere = (ArraySegment<RaycastHit>)type.GetMethod("SphereCast", Instance).Invoke(queries,
                    new object[] { origin, .1f, Vector3.forward, 90f, ~0, QueryTriggerInteraction.Ignore });
                Assert.That(sphere.Count, Is.EqualTo(40));
                var overlap = (ArraySegment<Collider>)type.GetMethod("OverlapSphere", Instance).Invoke(queries,
                    new object[] { origin, 90f, ~0, QueryTriggerInteraction.Ignore });
                Assert.That(overlap.Count, Is.EqualTo(40));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void DebrisReusesEveryPieceWithOriginalLocalPose()
        {
            var settings = Resources.Load<GardenGnomeSettings>("GardenGnomeSettings");
            var spawn = typeof(GardenGnomeDebris).GetMethod("Spawn", Static);
            var pool = Object.Instantiate(Resources.Load<LocalEffectSettings>("Feedback/LocalEffects").PoolPrefab);
            var current = typeof(LocalEffectPool).GetField("s_current", Static);
            var previous = current.GetValue(null);
            try
            {
                current.SetValue(null, pool);
                void Spawn(Vector3 position) => spawn.Invoke(null, new object[] { settings, pool.gameObject.scene,
                    position, Quaternion.identity, Vector3.one, Vector3.up, 123u });
                Spawn(Vector3.zero);
                var debris = pool.GetComponentInChildren<GardenGnomeDebris>();
                var pieces = (Transform[])typeof(GardenGnomeDebris).GetField("m_pieces", Instance).GetValue(debris);
                Assert.That(pieces.Length, Is.Positive);
                foreach (var piece in pieces)
                {
                    piece.localPosition = Vector3.one * 200;
                    piece.localRotation = Quaternion.Euler(45, 45, 45);
                    piece.localScale = Vector3.zero;
                }
                var timed = (System.Collections.IList)typeof(LocalEffectPool).GetField("m_timed", Instance).GetValue(pool);
                timed[0].GetType().GetField("Expires", Instance).SetValue(timed[0], -1f);
                typeof(LocalEffectPool).GetMethod("LateUpdate", Instance).Invoke(pool, null);
                Assert.That(debris.gameObject.activeSelf, Is.False);
                Spawn(Vector3.right);
                Assert.That(pool.GetComponentInChildren<GardenGnomeDebris>(), Is.SameAs(debris));
                var original = (Transform[])typeof(GardenGnomeDebris).GetField("m_pieces", Instance)
                    .GetValue(settings.FracturedPrefab);
                for (int i = 0; i < pieces.Length; i++)
                {
                    Assert.That(pieces[i].localPosition, Is.EqualTo(original[i].localPosition));
                    Assert.That(pieces[i].localScale, Is.EqualTo(original[i].localScale));
                    Assert.That(Quaternion.Angle(pieces[i].localRotation, original[i].localRotation), Is.LessThan(.1f));
                }
            }
            finally
            {
                current.SetValue(null, previous);
                Object.DestroyImmediate(pool.gameObject);
            }
        }

        [TestCase("VFX/HoverboardBlastSphere")]
        [TestCase("VFX/HoverboardExplosionSmoke")]
        [TestCase("Feedback/CrashImpact")]
        [TestCase("Feedback/DeliveryBurst")]
        [TestCase("Weapons/WeaponAudioVoice")]
        [TestCase("Environment/Gnomes/NormalGnome_Fractured")]
        public void PooledPresentationHasNoNetworkOrPhysicsState(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/" + name + ".prefab");
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponentInChildren<FishNet.Object.NetworkObject>(true), Is.Null);
            Assert.That(prefab.GetComponentInChildren<Collider>(true), Is.Null);
            foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
                Assert.That(ps.main.stopAction, Is.Not.EqualTo(ParticleSystemStopAction.Destroy));
        }
    }
}
