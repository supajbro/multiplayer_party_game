using System;
using System.Reflection;
using CouchGuys.Gameplay.Vehicles;
using FishNet.Component.Transforming;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    public sealed class VehicleDestructionTests
    {
        [TestCase("Assets/_Project/Prefabs/Vehicles/Truck.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/ThiefGetawayTruck.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/PoliceCar.prefab")]
        [TestCase("Assets/_Project/Prefabs/Enemies/RogueCar.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab")]
        [TestCase("Assets/_Project/Prefabs/Vehicles/Flamecouch.prefab")]
        [TestCase("Assets/_Project/Prefabs/Enemies/HoverboardRaiders/HoverboardRaider.prefab")]
        public void WreckUsesVehicleEffectSetAndServerTransform(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var destruction = prefab.GetComponent<VehicleDestruction>();
            Assert.That(destruction, Is.Not.Null, path);
            var serialized = new SerializedObject(destruction);
            var audio = serialized.FindProperty("m_explosionAudioPrefab").objectReferenceValue as AudioSource;
            Assert.That(audio, Is.Not.Null, "Each vehicle must have a saved explosion audio voice.");
            Assert.That(AssetDatabase.GetAssetPath(audio),
                Is.EqualTo("Assets/_Project/Prefabs/Vehicles/VehicleExplosionAudio.prefab"));
            Assert.That(audio.clip, Is.Not.Null);
            Assert.That(audio.clip.name, Is.EqualTo("sfxmint-impact-explosion-40"));
            Assert.That(audio.spatialBlend, Is.EqualTo(1f));
            Assert.That(audio.rolloffMode, Is.EqualTo(AudioRolloffMode.Linear));
            Assert.That(audio.minDistance, Is.EqualTo(5f));
            Assert.That(audio.maxDistance, Is.EqualTo(80f));
            Assert.That(audio.playOnAwake || audio.loop, Is.False);
            Assert.That(audio.dopplerLevel, Is.Zero);
            Vector2 pitch = serialized.FindProperty("m_explosionPitchRange").vector2Value;
            Assert.That(pitch.x, Is.GreaterThan(0f));
            Assert.That(pitch.y, Is.GreaterThan(pitch.x));
            var explosion = serialized.FindProperty("m_explosion").objectReferenceValue;
            Assert.That(AssetDatabase.GetAssetPath(explosion),
                Is.EqualTo("Assets/_Project/Settings/Vehicles/VehicleExplosionVfx.asset"));
            var effects = new SerializedObject(explosion).FindProperty("m_prefabs");
            Assert.That(effects.arraySize, Is.EqualTo(3));
            for (int i = 0; i < effects.arraySize; i++)
            {
                var effect = effects.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                Assert.That(effect, Is.Not.Null, "Explosion prefab reference must resolve.");
                Assert.That(AssetDatabase.GetAssetPath(effect), Is.EqualTo(
                    $"Assets/ThirdParty/Mirza Beig/Cinematic Explosions FREE/Prefabs/Explosions/Explosion {i + 1}.prefab"));
                Assert.That(effect.GetComponentsInChildren<ParticleSystem>().Length, Is.GreaterThan(0));
            }
            var network = new SerializedObject(prefab.GetComponent<NetworkObject>());
            var behaviours = network.FindProperty("NetworkBehaviours");
            int occurrences = 0;
            for (int i = 0; i < behaviours.arraySize; i++)
                if (behaviours.GetArrayElementAtIndex(i).objectReferenceValue == destruction) occurrences++;
            Assert.That(occurrences, Is.EqualTo(1), "The shared RPC component must be registered exactly once.");
            var transform = new SerializedObject(prefab.GetComponent<NetworkTransform>());
            Assert.That(transform.FindProperty("_clientAuthoritative").boolValue, Is.False);
            Assert.That(transform.FindProperty("_synchronizePosition").boolValue, Is.True);
            Assert.That(transform.FindProperty("_synchronizeRotation").boolValue, Is.True);
        }

        [Test]
        public void DispatchedPoliceCarIsRegisteredForExplosionRpc()
        {
            var settings = Resources.Load<Gameplay.Traffic.PoliceSettings>("Traffic/PoliceSettings");
            var registry = AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.SinglePrefabObjects>(
                "Assets/_Project/Settings/NetworkSpawnablePrefabs.asset");
            Assert.That(settings.Car, Is.Not.Null);
            Assert.That(registry.Prefabs, Has.Exactly(1).EqualTo(settings.Car));
        }

        [TestCase(160f)]
        [TestCase(2400f)]
        public void KinematicWreckLaunchesTumblesAndFallsOntoGround(float mass)
        {
            Scene scene = SceneManager.CreateScene("Wreck physics " + Guid.NewGuid(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try
            {
                var floor = new GameObject("Ground");
                SceneManager.MoveGameObjectToScene(floor, scene);
                floor.transform.position = Vector3.down * .5f;
                floor.AddComponent<BoxCollider>().size = new Vector3(200f, 1f, 200f);
                var wreck = new GameObject("Wreck");
                SceneManager.MoveGameObjectToScene(wreck, scene);
                wreck.transform.position = Vector3.up;
                wreck.AddComponent<BoxCollider>();
                var body = wreck.AddComponent<Rigidbody>();
                body.mass = mass;
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
                body.constraints = RigidbodyConstraints.FreezeAll;
                var settings = new VehicleDestructionSettings(16f, 4f, 8f);
                typeof(VehicleDestruction).GetMethod("Launch", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { body, settings, Vector3.right * 4f, new Vector3(.8f, 0f, .6f) });
                PhysicsScene physics = scene.GetPhysicsScene();
                physics.Simulate(.02f);
                Assert.That(body.isKinematic, Is.False);
                Assert.That(body.useGravity && body.detectCollisions, Is.True);
                Assert.That(body.constraints, Is.EqualTo(RigidbodyConstraints.None));
                Assert.That(body.linearVelocity.y, Is.GreaterThan(15f));
                Assert.That(body.linearVelocity.x, Is.GreaterThan(3.8f));
                Assert.That(body.angularVelocity.magnitude, Is.GreaterThan(7f));
                for (int i = 0; i < 49; i++) physics.Simulate(.02f);
                Assert.That(body.position.y, Is.GreaterThan(8f));
                Assert.That(Quaternion.Angle(body.rotation, Quaternion.identity), Is.GreaterThan(10f));
                for (int i = 0; i < 500; i++) physics.Simulate(.02f);
                Assert.That(body.position.y, Is.InRange(.45f, 1f), "The wreck must fall and collide with the ground.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
