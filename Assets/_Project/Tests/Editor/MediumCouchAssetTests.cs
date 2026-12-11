using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class MediumCouchAssetTests
    {
        [Test]
        public void MediumVisualsHaveValidMaterialsLodsAndCollisionProfiles()
        {
            CouchGuys.Editor.MediumCouchAuthoring.Validate();
        }

        [Test]
        public void MediumSelectionResolvesOnlyItsSavedPrefabsAndPreservesOtherTiers()
        {
            var couch = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab")
                .GetComponent<CouchCarryController>();
            var medium = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/MediumDelivery.asset");
            var easy = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/EasyDelivery.asset");
            var hard = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/HardDelivery.asset");
            var data = new SerializedObject(couch);
            Assert.That(data.FindProperty("m_mediumDeliveryVisuals").objectReferenceValue, Is.SameAs(medium));
            Assert.That(data.FindProperty("m_easyDeliveryVisuals").objectReferenceValue, Is.SameAs(easy));
            Assert.That(medium.CouchVisualCount, Is.EqualTo(3));
            Assert.That(Enumerable.Range(0, 3).Select(medium.GetCouchVisual).Distinct().Count(), Is.EqualTo(3));
            Assert.That(easy.CouchVisualCount, Is.EqualTo(10));
            Assert.That(hard.CouchVisualCount, Is.EqualTo(3));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var range = typeof(CouchCarryController).GetMethod("GetModelVariantRange", flags);
            var resolve = typeof(CouchCarryController).GetMethod("ResolveModelVariant", flags);
            object[] args = { DeliveryTier.Medium, 0, 0 };
            range.Invoke(couch, args);
            int first = (int)args[1], count = (int)args[2];
            Assert.That(count, Is.EqualTo(3));
            for (int i = 0; i < count; i++)
                Assert.That(resolve.Invoke(couch, new object[] { first + i }), Is.SameAs(medium.GetCouchVisual(i)));
            Assert.That(resolve.Invoke(couch, new object[] { first + count }), Is.SameAs(hard.GetCouchVisual(0)));
            Assert.That(resolve.Invoke(couch, new object[] { first + count + hard.CouchVisualCount }), Is.Null);
        }
    }
}
