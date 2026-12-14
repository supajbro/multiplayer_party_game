using System.Reflection;
using CouchGuys.Player;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CouchGuys.Gameplay.Couch;

namespace CouchGuys.Tests.Editor
{
    public sealed class SpeedBoostTests
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static void BindOffline(PlayerSpeedBoost boost)
        {
            typeof(NetworkBehaviour).GetField("_networkObjectCache", Private).SetValue(boost,boost.GetComponent<NetworkObject>());
            typeof(PlayerSpeedBoost).GetField("m_settings", Private).SetValue(boost,
                AssetDatabase.LoadAssetAtPath<PlayerSpeedBoostSettings>("Assets/_Project/Settings/PlayerSpeedBoostSettings.asset"));
        }
        [Test]
        public void SharedCargoAveragesBoostsAcrossAttachedCarriers()
        {
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab"));
            var first = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"));
            var second = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"));
            try
            {
                var carry = couch.GetComponent<CouchCarryController>();
                BindOffline(first.GetComponent<PlayerSpeedBoost>());
                BindOffline(second.GetComponent<PlayerSpeedBoost>());
                var occupants = (System.Array)typeof(CouchCarryController).GetField("m_serverOccupants",Private).GetValue(carry);
                occupants.SetValue(first.GetComponent<PlayerCouchCarrier>(),0);
                float Multiplier() => (float)typeof(CouchCarryController).GetMethod("GetCarrierBoostMultiplier",Private).Invoke(carry,null);
                void Boost(GameObject player)
                {
                    var boost = player.GetComponent<PlayerSpeedBoost>();
                    ((SyncVar<float>)typeof(PlayerSpeedBoost).GetField("m_remaining",Private).GetValue(boost)).Value=60f;
                    typeof(PlayerSpeedBoost).GetField("m_receivedAt",Private).SetValue(boost,Time.time);
                }
                Assert.That(Multiplier(),Is.EqualTo(1f));
                Boost(first); Assert.That(Multiplier(),Is.EqualTo(2f));
                occupants.SetValue(second.GetComponent<PlayerCouchCarrier>(),1);
                Assert.That(Multiplier(),Is.EqualTo(1.5f));
                Boost(second);Assert.That(Multiplier(),Is.EqualTo(2f));
            }
            finally { Object.DestroyImmediate(first);Object.DestroyImmediate(second);Object.DestroyImmediate(couch); }
        }
        [TestCase("Player")]
        [TestCase("Players/Player")]
        [TestCase("Players/WheeliePlayer")]
        public void HumanPlayerPrefabsShareThreeMinuteBoostSettings(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/" + path + ".prefab");
            Assert.That(prefab.GetComponent<PlayerSpeedBoost>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<PlayerSpeedBoost>().Settings, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<PlayerSpeedBoostSettings>("Assets/_Project/Settings/PlayerSpeedBoostSettings.asset")));
            Assert.That(prefab.GetComponent<PlayerSpeedBoost>().Duration, Is.EqualTo(180f));
        }
        [Test]
        public void ClientCountdownExpiresAndRestoresBothMultipliersWithoutChangingBaseMovement()
        {
            var root = new GameObject("Boost test", typeof(NetworkObject), typeof(PlayerSpeedBoost));
            try
            {
                var boost = root.GetComponent<PlayerSpeedBoost>();
                BindOffline(boost);
                var remaining = (SyncVar<float>)typeof(PlayerSpeedBoost).GetField("m_remaining", Private).GetValue(boost);
                remaining.Value = 180f;
                typeof(PlayerSpeedBoost).GetField("m_receivedAt", Private).SetValue(boost, Time.time);
                Assert.That(boost.SpeedMultiplier, Is.EqualTo(2f));
                Assert.That(boost.JumpHeightMultiplier, Is.EqualTo(2f));
                Assert.That(boost.Fraction, Is.EqualTo(1f).Within(.001f));
                typeof(PlayerSpeedBoost).GetField("m_receivedAt", Private).SetValue(boost, Time.time - 90f);
                Assert.That(boost.Fraction, Is.EqualTo(.5f).Within(.001f));
                typeof(PlayerSpeedBoost).GetField("m_receivedAt", Private).SetValue(boost, Time.time - 181f);
                Assert.That(boost.Remaining, Is.Zero);
                Assert.That(boost.SpeedMultiplier, Is.EqualTo(1f));
                Assert.That(boost.JumpHeightMultiplier, Is.EqualTo(1f));
            }
            finally { Object.DestroyImmediate(root); }
        }
        [Test]
        public void SavedHudUsesRadialFillAndHidesAfterExpiry()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab"));
            try
            {
                var view = root.GetComponent<PlayerWeaponHudView>();
                var panel = root.transform.Find("Hotbar/SpeedBoost");
                Assert.That(panel, Is.Not.Null);
                var fill = panel.Find("Remaining").GetComponent<Image>();
                Assert.That(fill.type, Is.EqualTo(Image.Type.Filled));
                Assert.That(fill.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
                view.PresentSpeedBoost(.5f);
                Assert.That(panel.gameObject.activeSelf, Is.True);
                Assert.That(fill.fillAmount, Is.EqualTo(.5f));
                view.PresentSpeedBoost(0f);
                Assert.That(panel.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
