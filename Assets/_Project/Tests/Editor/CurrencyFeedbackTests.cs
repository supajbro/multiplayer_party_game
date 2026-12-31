using CouchGuys.Gameplay.Weapons;
using CouchGuys.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class CurrencyFeedbackTests
    {
        [TestCase(.016f)] // The count has moved by less than one visible dollar.
        [TestCase(.14f)]
        public void LatePickupCueNeverRewindsTheCounter(float lead)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab");
            var hud = Object.Instantiate(prefab).GetComponent<PlayerWeaponHudView>();
            var settings = GameSettings.Current;
            float previous = settings[SettingKey.ReducedMotion];
            try
            {
                settings[SettingKey.ReducedMotion] = 0;
                var label = hud.m_currencyText;
                hud.PresentCurrency(425, 0f);
                Color neutral = label.color;
                hud.PresentCurrency(450, lead);
                string current = label.text;

                hud.ShowCashGain(425, 25);
                hud.PresentCurrency(450, .2f);
                Assert.That(label.text, Is.EqualTo(current));
                Assert.That(label.color, Is.EqualTo(neutral));

                hud.PresentCurrency(450, .75f);
                hud.PresentCurrency(450, .2f);
                Assert.That(label.color.g, Is.GreaterThan(label.color.r));
                hud.PresentCurrency(450, 1f);
                Assert.That(label.text, Is.EqualTo("$ 450"));

                hud.PresentCurrency(400, .1f);
                Assert.That(label.color.r, Is.GreaterThan(label.color.g));
            }
            finally
            {
                settings[SettingKey.ReducedMotion] = previous;
                Object.DestroyImmediate(hud.gameObject);
            }
        }
    }
}
