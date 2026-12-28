using System.Collections.Generic;
using System.Reflection;
using CouchGuys.Gameplay.ShoppingTrolley;
using NUnit.Framework;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class ShoppingTrolleyTerrainTests
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly Vector3 Origin = new(10000f, 1000f, 10000f);
        readonly List<GameObject> m_objects = new();
        ShoppingTrolleyController m_cart;
        ShoppingTrolleySettings m_settings;

        GameObject Box(string name, Vector3 centre, Vector3 size)
        {
            var obj = new GameObject(name);
            m_objects.Add(obj);
            obj.transform.position = Origin + centre;
            obj.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        [SetUp]
        public void Setup()
        {
            var obj = new GameObject("Trolley terrain test");
            m_objects.Add(obj);
            obj.transform.position = Origin + Vector3.up * .01f;
            m_cart = obj.AddComponent<ShoppingTrolleyController>();
            m_settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<ShoppingTrolleySettings>(
                "Assets/_Project/Settings/ShoppingTrolley/ShoppingTrolleySettings.asset"));
            typeof(ShoppingTrolleyController).GetField("m_settings", Hidden).SetValue(m_cart, m_settings);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var obj in m_objects) Object.DestroyImmediate(obj);
            m_objects.Clear();
            Object.DestroyImmediate(m_settings);
            Physics.SyncTransforms();
        }

        bool Move(Vector3 delta)
        {
            Physics.SyncTransforms();
            object[] args = { m_cart.transform.position, delta, m_cart.transform.rotation, Vector3.zero };
            bool result = (bool)typeof(ShoppingTrolleyController).GetMethod("TryMove", Hidden).Invoke(m_cart, args);
            if (result) m_cart.transform.SetPositionAndRotation((Vector3)args[3], (Quaternion)args[2]);
            return result;
        }

        [TestCase(30f)]
        [TestCase(-30f)]
        [TestCase(20f)]
        [TestCase(-20f)]
        public void TrolleyCrossesSlopesWithoutGroundBlockingItsHull(float angle)
        {
            var ramp = Box("Ramp", Vector3.zero, new Vector3(20f, 1f, 30f));
            ramp.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
            ramp.transform.position = Origin - ramp.transform.up * .5f;
            m_cart.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
            Assert.That(Move(Vector3.zero), Is.True);
            for (int i = 0; i < 80; i++)
                Assert.That(Move(Vector3.forward * .05f), Is.True, $"Stuck at slope step {i}.");
            Assert.That(m_cart.transform.position.y - Origin.y,
                Is.EqualTo(4f * Mathf.Tan(angle * Mathf.Deg2Rad) + .01f).Within(.01f));
        }

        [TestCase(30f, true)]
        [TestCase(40f, false)]
        public void TrolleyChecksSlopeAcrossDiagonalApproaches(float angle, bool allowed)
        {
            var ramp = Box("Diagonal climb", Vector3.zero, new Vector3(20f, 1f, 30f));
            ramp.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
            ramp.transform.position = Origin - ramp.transform.up * .5f;
            m_cart.transform.rotation = ramp.transform.rotation * Quaternion.Euler(0f, 45f, 0f);
            for (int i = 0; i < 40; i++)
            {
                Assert.That(Move(Vector3.forward * .1f), Is.EqualTo(allowed), $"Diagonal step {i}");
                if (!allowed) break;
            }
        }

        [TestCase(.2f, true)]
        [TestCase(.4f, false)]
        [TestCase(2f, false)]
        public void TrolleyClimbsSmallCurbsAndStopsAtHighStepsAndWalls(float height, bool allowed)
        {
            Box("Ground", new Vector3(0f, -.5f, 0f), new Vector3(20f, 1f, 20f));
            Box("Step", new Vector3(0f, height * .5f, 4f), new Vector3(10f, height, 4f));
            bool moved = true;
            for (int i = 0; i < 80; i++)
                if (!Move(Vector3.forward * .05f)) { moved = false; break; }
            Assert.That(moved, Is.EqualTo(allowed));
            if (allowed)
            {
                Assert.That(m_cart.transform.position.y - Origin.y, Is.EqualTo(height + .01f).Within(.01f));
                for (int i = 0; i < 80; i++) Assert.That(Move(Vector3.back * .05f), Is.True);
                Assert.That(m_cart.transform.position.y - Origin.y, Is.EqualTo(.01f).Within(.01f));
            }
        }

        [TestCase(2f, 0f)]
        [TestCase(3.464102f, 0f)]
        [TestCase(3.464102f, 45f)]
        public void TrolleyCrossesFlatToSlopeTransitionInBothDirections(float rise, float yaw)
        {
            Box("Ground", new Vector3(0f, -.5f, 0f), new Vector3(20f, 1f, 30f));
            m_cart.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var ramp = new GameObject("Sloped ground");
            m_objects.Add(ramp);
            ramp.transform.position = Origin;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-5f, 0f, 2f), new Vector3(5f, 0f, 2f),
                    new Vector3(-5f, rise, 8f), new Vector3(5f, rise, 8f) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
            try
            {
                mesh.RecalculateNormals();
                ramp.AddComponent<MeshCollider>().sharedMesh = mesh;
                for (int i = 0; i < 100; i++) Assert.That(Move(Vector3.forward * .05f), Is.True, $"Uphill step {i}");
                for (int i = 0; i < 100; i++) Assert.That(Move(Vector3.back * .05f), Is.True, $"Downhill step {i}");
                Assert.That(m_cart.transform.position.y - Origin.y, Is.EqualTo(.01f).Within(.01f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void TrolleyRefusesUnsupportedGround()
        {
            Assert.That(Move(Vector3.forward * .05f), Is.False);
        }
    }
}
