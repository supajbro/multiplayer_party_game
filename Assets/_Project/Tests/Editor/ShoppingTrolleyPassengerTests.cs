using System.Collections.Generic;
using System.Reflection;
using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class ShoppingTrolleyPassengerTests
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const string SettingsPath = "Assets/_Project/Settings/ShoppingTrolley/ShoppingTrolleySettings.asset";
        readonly List<GameObject> m_objects = new();
        ShoppingTrolleyController m_cart;
        ShoppingTrolleySettings m_settings;
        static readonly Vector3 Origin = new(10000, 1000, 10000);

        GameObject Create(string name, Vector3 position)
        {
            var obj = new GameObject(name);
            obj.transform.position = position;
            m_objects.Add(obj);
            return obj;
        }

        [SetUp]
        public void Setup()
        {
            Create("Ground", Origin + Vector3.down * .5f).AddComponent<BoxCollider>().size = new Vector3(30, 1, 30);
            m_cart = Create("Trolley", Origin + Vector3.up * .01f).AddComponent<ShoppingTrolleyController>();
            m_settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ShoppingTrolleySettings>(SettingsPath));
            typeof(ShoppingTrolleyController).GetField("m_settings", Fields).SetValue(m_cart, m_settings);
            // Use a distinct pusher: null driver/player NetworkObjects would compare equal in edit mode.
            var driver = Create("Pusher", Origin + Vector3.back * 2).AddComponent<NetworkObject>();
            ((SyncVar<NetworkObject>)typeof(ShoppingTrolleyController).GetField("m_driver", Fields).GetValue(m_cart)).Value = driver;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in m_objects) Object.DestroyImmediate(obj);
            m_objects.Clear();
            Object.DestroyImmediate(m_settings);
            Physics.SyncTransforms();
        }

        PlayerShoppingTrolleyInteractor Passenger(string prefabName, Vector3 localFeet)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Players/{prefabName}.prefab");
            var source = prefab.GetComponent<CharacterController>();
            var player = Create("Passenger", Origin).AddComponent<PlayerShoppingTrolleyInteractor>();
            var capsule = player.GetComponent<CharacterController>();
            capsule.height = source.height;
            capsule.radius = source.radius;
            capsule.center = source.center;
            capsule.skinWidth = source.skinWidth;
            typeof(PlayerShoppingTrolleyInteractor).GetField("m_capsule", Fields).SetValue(player, capsule);
            Place(player, localFeet);
            return player;
        }

        void Place(PlayerShoppingTrolleyInteractor player, Vector3 localFeet)
        {
            var capsule = player.GetComponent<CharacterController>();
            player.transform.position = m_cart.transform.TransformPoint(localFeet) -
                Vector3.up * (capsule.center.y - capsule.height * .5f);
        }

        bool Move(Vector3 delta, float turn = 0)
        {
            Physics.SyncTransforms();
            object[] args = { m_cart.transform.position, delta,
                Quaternion.Euler(0, turn, 0) * m_cart.transform.rotation, Vector3.zero };
            bool moved = (bool)typeof(ShoppingTrolleyController).GetMethod("TryMove", Fields).Invoke(m_cart, args);
            if (moved) m_cart.transform.SetPositionAndRotation((Vector3)args[3], (Quaternion)args[2]);
            return moved;
        }

        [Test]
        public void SavedPassengerHeightMatchesPhysicalBasketFloor()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Environment/ShoppingTrolley/ShoppingTrolley.prefab");
            BoxCollider floor = null;
            foreach (var box in prefab.GetComponentsInChildren<BoxCollider>(true))
                if (box.name == "BasketFloor") floor = box;
            Assert.That(floor, Is.Not.Null);
            Vector3 top = prefab.transform.InverseTransformPoint(
                floor.transform.TransformPoint(floor.center + Vector3.up * floor.size.y * .5f));
            Assert.That(m_settings.BasketFloor, Is.EqualTo(top.y).Within(.001f));
            Assert.That(m_cart.ContainsFeet(m_cart.transform.TransformPoint(top), false), Is.True);
        }

        [TestCase("Player")]
        [TestCase("WheeliePlayer")]
        [TestCase("HoverDeliveryPlayer")]
        public void UnattachedPassengersCannotBlockForwardReverseOrTurning(string prefabName)
        {
            Assert.That(Move(Vector3.forward * .05f), Is.True, "Empty baseline");
            Vector3 feet = new(.1f, .62f, .1f);
            var passenger = Passenger(prefabName, feet);
            var second = Passenger(prefabName, new Vector3(-.1f, .62f, -.1f));
            Assert.That(passenger.RidingTrolley, Is.Null, "Exercise the interval before the ride RPC");
            Assert.That(m_cart.ContainsFeet(passenger.Feet, false), Is.True);
            foreach (float direction in new[] { 1f, -1f })
                for (int i = 0; i < 60; i++)
                {
                    Place(passenger, feet);
                    Place(second, new Vector3(-.1f, .62f, -.1f));
                    Assert.That(Move(m_cart.transform.forward * (direction * .05f), 2), Is.True,
                        $"Blocked with passengers, direction={direction}, step={i}");
                }
            // Jump/landing and the expanded exit region must not wedge the trolley either.
            Place(passenger, new Vector3(.6f, 1.1f, 0));
            Place(second, new Vector3(0, .62f, 0));
            Assert.That(Move(Vector3.forward * .05f), Is.True);
        }

        [Test]
        public void ExternalPlayersAndSolidWallsStillBlockMovement()
        {
            var passenger = Passenger("Player", new Vector3(0, .62f, 0));
            Assert.That(Move(Vector3.forward * .05f), Is.True);
            Place(passenger, new Vector3(0, 0, 1.1f));
            Assert.That(Move(Vector3.forward * .05f), Is.False, "An outside player is still an obstacle");
            passenger.gameObject.SetActive(false);
            Assert.That(Move(Vector3.forward * .05f), Is.True);
            Create("Wall", m_cart.transform.position + new Vector3(0, 1, 1.02f))
                .AddComponent<BoxCollider>().size = new Vector3(4, 2, .2f);
            Assert.That(Move(Vector3.forward * .05f), Is.False, "Walls still stop an occupied or empty trolley");
        }
    }
}
