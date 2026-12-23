using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class BatGroupTests
    {
        [Test]
        public void RobotSwingHitsGroundedPlayerAtApproachDistance()
        {
            var robot = AssetDatabase.LoadAssetAtPath<BaseballBatRobot>("Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab");
            var player = AssetDatabase.LoadAssetAtPath<CharacterController>("Assets/_Project/Prefabs/Players/Player.prefab");
            var bat = Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath);
            using var serialized = new SerializedObject(robot);
            float height = serialized.FindProperty("m_strikeHeight").floatValue;
            var attacker = new GameObject("Bat robot");
            var actor = new GameObject("Standing player");
            try
            {
                attacker.transform.position = new Vector3(50, 20, 50);
                var health = actor.AddComponent<PlayerHealth>();
                var capsule = actor.AddComponent<CharacterController>();
                capsule.radius = player.radius;
                capsule.height = player.height;
                capsule.center = player.center;
                var origin = attacker.transform.position + Vector3.up * height;
                foreach (float distance in new[] { 1.1f, bat.Range - bat.SweepRadius + capsule.radius })
                {
                    actor.transform.position = attacker.transform.position + Vector3.forward * distance
                        + Vector3.up * (capsule.height * .5f - capsule.center.y);
                    Physics.SyncTransforms();
                    var victims = new HashSet<Component>();
                    int hits = 0;
                    for (int i = 0; i <= 13; i++)
                        BaseballBatCombat.Sweep(origin, attacker.transform, Vector3.forward,
                            Mathf.Lerp(BaseballBatAssets.ActiveStart, BaseballBatAssets.ActiveEnd, i / 13f),
                            bat, ~0, victims, (target, away, point) => { if (target == health) hits++; });
                    Assert.That(hits, Is.EqualTo(1), $"Standing player at {distance} m");
                }
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(attacker);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SwingHitsEachCharacterOnceAndStopsAtWalls(bool players)
        {
            var bat = Resources.Load<BaseballBatAssets>(BaseballBatAssets.ResourcesPath);
            Assert.That(bat, Is.Not.Null);
            var root = new GameObject("Bat group test");
            try
            {
                var attacker = new GameObject("Attacker").transform;
                attacker.SetParent(root.transform);
                attacker.position = new Vector3(50, 20, 50);
                var enemies = new List<Component>();
                var hits = new List<Component>();
                var victims = new HashSet<Component>();
                for (int i = 0; i < 4; i++)
                {
                    var actor = new GameObject("Character");
                    actor.transform.SetParent(root.transform);
                    actor.transform.position = attacker.position + new Vector3(.12f, 1.3f, .65f + i * .35f);
                    enemies.Add(players ? actor.AddComponent<PlayerHealth>() : actor.AddComponent<ThiefHealth>());
                    actor.AddComponent<BoxCollider>().size = new Vector3(.32f, 1f, .25f);
                }
                var wall = new GameObject("Thin wall");
                wall.transform.SetParent(root.transform);
                wall.transform.position = attacker.position + new Vector3(0, 1.3f, 1.52f);
                wall.AddComponent<BoxCollider>().size = new Vector3(3, 3, .02f);

                void Swing()
                {
                    Physics.SyncTransforms();
                    victims.Clear();
                    hits.Clear();
                    for (int i = 0; i <= 20; i++)
                        BaseballBatCombat.Sweep(attacker.position + Vector3.up * 1.05f, attacker, Vector3.forward,
                            Mathf.Lerp(BaseballBatAssets.ActiveStart, BaseballBatAssets.ActiveEnd, i / 20f),
                            bat, ~0, victims, (target, away, point) => hits.Add(target));
                }

                Swing();
                CollectionAssert.AreEquivalent(enemies.GetRange(0, 3), hits);
                wall.SetActive(false);
                Swing();
                CollectionAssert.AreEquivalent(enemies, hits);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
