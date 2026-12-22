using System.Collections;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CouchGuys.Tests.Editor
{
    public sealed class CouchTrickPhysicsTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;

        [TestCase(.825f, false, 1)]
        [TestCase(1.41f, false, 1)]
        [TestCase(.825f, true, 0)]
        public void BatSweepHitsVisibleCouchOnce(float height, bool blocked, int expected)
        {
            var bat = Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath);
            Assert.That(bat.SweepProfile, Is.Not.Null);
            var attacker = new GameObject("Batter");
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab"));
            try
            {
                attacker.transform.position = Vector3.right * 100f;
                root.transform.position = attacker.transform.position + Vector3.forward * 1.5f;
                var couch = root.GetComponent<CouchCarryController>();
                couch.CouchRigidbody.isKinematic = false;
                var box = root.GetComponent<BoxCollider>();
                box.size = new Vector3(2.1f, height, .9f);
                box.center = Vector3.up * (height * .5f);
                if (blocked)
                {
                    var wall = new GameObject("Wall");
                    wall.transform.SetParent(root.transform, false);
                    wall.transform.localPosition = Vector3.back * .75f + Vector3.up;
                    wall.AddComponent<Rigidbody>().isKinematic = true;
                    wall.AddComponent<BoxCollider>().size = new Vector3(4, 3, .1f);
                }
                Physics.SyncTransforms();
                var victims = new System.Collections.Generic.HashSet<Component>();
                int hits = 0;
                for (int i = 0; i <= 16; i++)
                    BaseballBatCombat.Sweep(attacker.transform.position + Vector3.up * 1.05f,
                        attacker.transform, Vector3.forward, Mathf.Lerp(BaseballBatAssets.ActiveStart,
                            BaseballBatAssets.ActiveEnd, i / 16f), bat, ~0, victims, (target, away, point) =>
                        {
                            Assert.That(target, Is.EqualTo(couch));
                            Assert.That(away, Is.EqualTo(Vector3.forward));
                            hits++;
                        });
                Assert.That(hits, Is.EqualTo(expected));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(attacker);
            }
        }

        [TestCase(2, 2, 1f, 2.5f, true)]
        [TestCase(2, 1, 1f, 2.5f, false)]
        [TestCase(2, 2, .7f, 2.5f, false)]
        [TestCase(2, 2, 1f, .3f, false)]
        [TestCase(2, 2, 1f, -3f, false)]
        public void RamNeedsSharedSprintAndForwardSpeed(int count, int sprint, float agreement, float speed, bool expected)
        {
            var check = typeof(CouchCarryController).GetMethod("CanRam", Static);
            Assert.That(check.Invoke(null, new object[] { count, sprint, agreement, speed, 2f }), Is.EqualTo(expected));
        }

        [TestCase(2, 2, 2f, 0f, true)]
        [TestCase(2, 2, .5f, 0f, false)]
        [TestCase(2, 1, 1f, 1f, false)]
        [TestCase(2, 2, 2f, .7f, false)]
        [TestCase(4, 4, 4f, 1f, false)]
        public void SpinRequiresStrongBalancedOpposition(int count, int moving, float strength, float agreement, bool expected)
        {
            var check = typeof(CouchCarryController).GetMethod("OpposingPulls", Static);
            Assert.That(check.Invoke(null, new object[] { count, moving, strength, agreement }), Is.EqualTo(expected));
        }

        [TestCase(false, 100f, 100f)]
        [TestCase(false, 17.5f, 17.5f)]
        [TestCase(true, 100f, 0f)]
        public void DirectRamsAreLethalAndSpinsOnlyPush(bool spinning, float health, float damage)
        {
            var check = typeof(CouchCarryController).GetMethod("CharacterImpactDamage", Static);
            Assert.That(check.Invoke(null, new object[] { spinning, health }), Is.EqualTo(damage));
        }

        [Test]
        public void RamSweepIncludesPedestrianTriggerCapsules()
        {
            var pedestrian = new GameObject("Pedestrian trigger");
            try
            {
                pedestrian.transform.position = new Vector3(123f, 45f, 678f);
                var capsule = pedestrian.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                Physics.SyncTransforms();
                var contacts = new Collider[8];
                var sweep = typeof(CouchCarryController).GetMethod("FindTrickContacts", Static);
                sweep.Invoke(null, new object[] { pedestrian.transform.position, Vector3.one, Quaternion.identity, contacts });
                Assert.That(contacts, Does.Contain(capsule));
            }
            finally { Object.DestroyImmediate(pedestrian); }
        }

        [TestCase("Door")]
        [TestCase("Fence")]
        public void BreakableBoardsHaveSavedReferences(string kind)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Environment/CouchRam" + kind + ".prefab");
            var obstacle = prefab.GetComponent<CouchRamObstacle>();
            var data = new SerializedObject(obstacle);
            Assert.That(data.FindProperty("m_blocker").objectReferenceValue, Is.EqualTo(prefab.GetComponent<BoxCollider>()));
            var boards = data.FindProperty("m_boards");
            Assert.That(boards.arraySize, Is.GreaterThan(4));
            for (int i = 0; i < boards.arraySize; i++)
            {
                var board = (Transform)boards.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(board.GetComponent<MeshRenderer>().sharedMaterial, Is.Not.Null);
                Assert.That(board.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            }
        }

        [UnityTest]
        public IEnumerator LandingSupportsTurningSurfAndJumpDetaches()
        {
            yield return new EnterPlayMode();
            var root = new GameObject("Test couch");
            var player = new GameObject("Test surfer");
            var settings = ScriptableObject.CreateInstance<CouchCarrySettings>();
            try
            {
                root.SetActive(false);
                root.transform.position = Vector3.one * 100f;
                root.AddComponent<BoxCollider>().size = new Vector3(4, 1, 4);
                var couch = root.AddComponent<CouchCarryController>();
                // Standalone physics scene, with no prefab collection or network session.
                var networkObject = root.GetComponent<FishNet.Object.NetworkObject>();
                typeof(FishNet.Object.NetworkObject).GetField("SceneId", Instance).SetValue(networkObject, 1UL);
                typeof(CouchCarryController).GetField("m_settings", Instance).SetValue(couch, settings);
                root.SetActive(true);
                // The temporary object isn't owned by a scene manager during teardown.
                typeof(FishNet.Object.NetworkObject).GetField("SceneId", Instance).SetValue(networkObject, 0UL);
                player.transform.position = root.transform.position + new Vector3(1f, 1.55f, 0f);
                player.AddComponent<CharacterController>();
                var motor = player.AddComponent<ThirdPersonPlayerController>();
                var vertical = motor.GetType().GetField("m_verticalVelocity", Instance);
                var move = motor.GetType().GetMethod("MoveWithExitRestriction", Instance);
                vertical.SetValue(motor, -6f);
                Physics.SyncTransforms();
                move.Invoke(motor, new object[] { Vector3.down * .3f });
                Assert.That(motor.IsGrounded, Is.True);
                Assert.That(motor.VerticalSpeed, Is.LessThanOrEqualTo(0f));
                root.transform.position += Vector3.right * .3f;
                root.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                Physics.SyncTransforms();
                move.Invoke(motor, new object[] { Vector3.down * .1f });
                Vector3 local = root.transform.InverseTransformPoint(player.transform.position);
                Assert.That(local.x, Is.EqualTo(1f).Within(.04f));
                Assert.That(local.z, Is.EqualTo(0f).Within(.04f));
                Assert.That(motor.IsGrounded, Is.True);
                Vector3 before = player.transform.position;
                vertical.SetValue(motor, 5f);
                root.transform.position += Vector3.right * .5f;
                Physics.SyncTransforms();
                move.Invoke(motor, new object[] { Vector3.up * .25f });
                Assert.That(player.transform.position.x, Is.EqualTo(before.x).Within(.01f));
                Assert.That(motor.IsGrounded, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(settings);
            }
            yield return new ExitPlayMode();
        }
    }
}
