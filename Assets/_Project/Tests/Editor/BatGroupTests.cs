using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class BatGroupTests
    {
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
