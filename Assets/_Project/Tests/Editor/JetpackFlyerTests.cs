using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    public sealed class JetpackFlyerTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_root;
        private JetpackFlyerController m_flyer;
        private JetpackFlyerSettings m_settings;
        private Vector3 Origin => new(10000f, 10000f, 10000f);

        [SetUp]
        public void SetUp()
        {
            m_root = new GameObject("Jetpack flight test");
            m_root.transform.position = Origin;
            m_settings = Object.Instantiate(Resources.Load<JetpackFlyerSettings>(JetpackFlyerSettings.ResourcesPath));
            var go = new GameObject("Flyer");
            go.transform.SetParent(m_root.transform, false);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(.05f, 1f, .11f);
            capsule.radius = .50116324f;
            capsule.height = 1.9995015f;
            var flightHitbox = go.AddComponent<CapsuleCollider>();
            flightHitbox.center = capsule.center;
            flightHitbox.radius = .75f;
            flightHitbox.height = 2.5f;
            m_flyer = go.AddComponent<JetpackFlyerController>();
            go.GetComponent<Rigidbody>().isKinematic = true;
            Set(m_flyer, "m_body", go.GetComponent<Rigidbody>());
            Set(m_flyer, "m_bodyCollider", capsule);
            Set(m_flyer, "m_flightHitCollider", flightHitbox);
            Set(m_flyer, "m_settings", m_settings);
            Set(m_flyer, "m_roamBounds", new Bounds(Origin, Vector3.one * 200f));
            Set(m_flyer, "m_speed", 9f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_root);
            Object.DestroyImmediate(m_settings);
        }

        [Test]
        public void SavedPrefabHasLargerShootableBodyAndLowerSlowerTuning()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/AI/JetpackFlyer.prefab");
            var data = new SerializedObject(prefab.GetComponent<JetpackFlyerController>());
            var capsule = (CapsuleCollider)data.FindProperty("m_flightHitCollider").objectReferenceValue;
            Assert.That(capsule.enabled && !capsule.isTrigger, Is.True);
            Assert.That(capsule.radius, Is.EqualTo(.75f));
            Assert.That(capsule.height, Is.EqualTo(2.5f));
            var body = (CapsuleCollider)data.FindProperty("m_bodyCollider").objectReferenceValue;
            Assert.That(body, Is.Not.SameAs(capsule));
            Assert.That(body.radius, Is.EqualTo(.50116324f).Within(.00001f));
            Assert.That(body.height, Is.EqualTo(1.9995015f).Within(.00001f));
            Assert.That(m_settings.MinimumAltitude, Is.EqualTo(6f));
            Assert.That(m_settings.MaximumAltitude, Is.EqualTo(10f));
            for (int i = 0; i < 32; i++) Assert.That(m_settings.FlightSpeed, Is.InRange(6f, 9f));
            // The generous edge of the body must be a valid bullet target.
            Assert.That(Physics.Raycast(Origin + new Vector3(.7f, 1f, -5f), Vector3.forward,
                out RaycastHit hit, 10f), Is.True);
            Assert.That(hit.collider, Is.SameAs(typeof(JetpackFlyerController)
                .GetField("m_flightHitCollider", Private).GetValue(m_flyer)));
            Assert.That(CouchGuys.Gameplay.Pedestrians.PedestrianController.IsBulletHit(hit.collider), Is.True);
        }

        [Test]
        public void FlightClimbsBeforeWallAndDoesNotClimbIntoOverhang()
        {
            Box(new Vector3(0f, 0f, 5f), new Vector3(10f, 10f, 1f));
            Set(m_flyer, "m_waypoint", Origin + Vector3.forward * 30f);
            Vector3 next = Next(.02f);
            Assert.That(next.z, Is.EqualTo(Origin.z));
            Assert.That(next.y, Is.GreaterThan(Origin.y));
            Box(new Vector3(0f, 2.5f, 0f), new Vector3(10f, .2f, 10f));
            Assert.That(Next(.02f), Is.EqualTo(Origin), "Stop when the climb is obstructed.");
        }

        [Test]
        public void FlightKeepsWholeBodyAboveRoofBeforeDescending()
        {
            // Roof top is 0.4m below the feet. It blocks the proposed descent,
            // but leaves enough room to move horizontally off the roof.
            Box(new Vector3(0f, -.9f, 0f), new Vector3(8f, 1f, 8f));
            Set(m_flyer, "m_waypoint", Origin + new Vector3(0f, -20f, 20f));
            Vector3 next = Next(.5f);
            Assert.That(next.y, Is.EqualTo(Origin.y));
            Assert.That(next.z, Is.GreaterThan(Origin.z));
        }

        [Test]
        public void DescentIsGradualInClearAir()
        {
            Set(m_flyer, "m_waypoint", Origin + new Vector3(0f, -20f, 20f));
            Vector3 next = Next(.5f);
            Assert.That(next.y, Is.EqualTo(Origin.y - m_settings.DescentSpeed * .5f).Within(.002f));
            Assert.That(Vector3.Distance(next, Origin), Is.LessThanOrEqualTo(9f * .5f));
        }

        [Test]
        public void CrashDisablesFlightHitboxAndLeavesBodyWithinPickupReach()
        {
            var body = (CapsuleCollider)typeof(JetpackFlyerController).GetField("m_bodyCollider", Private).GetValue(m_flyer);
            var hitbox = (Collider)typeof(JetpackFlyerController).GetField("m_flightHitCollider", Private).GetValue(m_flyer);
            SetState(JetpackFlyerController.FlightState.Falling);
            // Presentation is also applied on remote clients and late joins.
            typeof(JetpackFlyerController).GetMethod("ApplyPresentation", Private).Invoke(m_flyer, null);
            Assert.That(hitbox.enabled, Is.False);
            Assert.That(body.enabled && !body.isTrigger, Is.True);
            Assert.That(m_flyer.CanRecover, Is.False, "A falling body cannot be looted.");

            m_flyer.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Physics.SyncTransforms();
            m_flyer.transform.position += Vector3.up * (Origin.y - body.bounds.min.y);
            Physics.SyncTransforms();
            var playerFeet = new Vector3(body.bounds.max.x + .45f, Origin.y, body.bounds.center.z);
            Assert.That(Vector3.Distance(playerFeet, m_flyer.InteractionPosition), Is.LessThan(1.8f),
                "Player must reach the existing prompt range from the end of a fallen body.");
            SetState(JetpackFlyerController.FlightState.Landed);
            var settled = typeof(JetpackFlyerController).GetField("m_settled", Private | BindingFlags.Public).GetValue(m_flyer);
            settled.GetType().GetProperty("Value").SetValue(settled, true);
            Assert.That(m_flyer.CanRecover, Is.True);
            SetState(JetpackFlyerController.FlightState.Recovered);
            Assert.That(m_flyer.CanRecover, Is.False, "A claimed pack cannot be recovered again.");
            SetState(JetpackFlyerController.FlightState.Flying);
            typeof(JetpackFlyerController).GetMethod("ApplyPresentation", Private).Invoke(m_flyer, null);
            Assert.That(hitbox.enabled, Is.True);
        }

        [Test]
        public void ReticleRecognisesFlyingTargetButRespectsWallsAndFallenBodies()
        {
            var cameraObject = new GameObject("Aim camera");
            cameraObject.transform.SetParent(m_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1f, -10f);
            var camera = cameraObject.AddComponent<Camera>();
            var detector = cameraObject.AddComponent<ReticleTargetDetector>();
            Set(detector, "m_aimCamera", camera);
            Physics.SyncTransforms();
            Assert.That(detector.Detect(30f), Is.EqualTo(ReticleTargetType.Enemy));
            Assert.That(detector.Detect(3f), Is.EqualTo(ReticleTargetType.Neutral));
            var wall = Box(new Vector3(0f, 1f, -5f), new Vector3(4f, 4f, .3f));
            Assert.That(detector.Detect(30f), Is.EqualTo(ReticleTargetType.Neutral));
            Object.DestroyImmediate(wall);
            SetState(JetpackFlyerController.FlightState.Falling);
            Physics.SyncTransforms();
            Assert.That(detector.Detect(30f), Is.EqualTo(ReticleTargetType.Neutral));
        }

        private GameObject Box(Vector3 offset, Vector3 size)
        {
            var go = new GameObject("Flight obstruction");
            go.transform.SetParent(m_root.transform, false);
            go.transform.localPosition = offset;
            go.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
            return go;
        }
        private Vector3 Next(float deltaTime) => (Vector3)typeof(JetpackFlyerController)
            .GetMethod("CalculateNextFlightPosition", Private).Invoke(m_flyer, new object[] { deltaTime });
        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, Private).SetValue(target, value);
        private void SetState(JetpackFlyerController.FlightState value)
        {
            var state = typeof(JetpackFlyerController).GetField("m_state", Private | BindingFlags.Public).GetValue(m_flyer);
            state.GetType().GetProperty("Value").SetValue(state, value);
        }

        // Explicit batch entry point; never runs on import or rewrites assets.
        public static void RunBatch()
        {
            string report = Path.GetFullPath(Path.Combine(Application.dataPath, "../JetpackFlyerFixValidation.txt"));
            File.WriteAllText(report, "Jetpack flyer flight and targeting checks\n");
            var tests = new JetpackFlyerTests();
            try
            {
                foreach (var method in typeof(JetpackFlyerTests).GetMethods())
                {
                    if (!Attribute.IsDefined(method, typeof(TestAttribute))) continue;
                    try
                    {
                        tests.SetUp();
                        method.Invoke(tests, null);
                        File.AppendAllText(report, "PASS: " + method.Name + "\n");
                    }
                    finally { tests.TearDown(); }
                }
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                File.AppendAllText(report, "FAIL: " + error + "\n");
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }
    }
}
