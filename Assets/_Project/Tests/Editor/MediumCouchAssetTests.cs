using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Sled;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class MediumCouchAssetTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ResizedMediumCouchFitsEveryDockAndAppliesSurfaceAlignedGrabPoints(int variant)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab"));
            var sledRoot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Sled.prefab"));
            try
            {
                var couch = root.GetComponent<CouchCarryController>();
                var sled = sledRoot.GetComponent<SledController>();
                root.transform.SetPositionAndRotation(new Vector3(12, 3, -8), Quaternion.Euler(0, 37, 0));
                typeof(CouchCarryController).GetMethod("Awake", flags).Invoke(couch, null);
                object[] range = { DeliveryTier.Medium, 0, 0 };
                typeof(CouchCarryController).GetMethod("GetModelVariantRange", flags).Invoke(couch, range);
                typeof(CouchCarryController).GetMethod("ApplyModelVariant", flags).Invoke(couch, new object[] { (int)range[1] + variant });
                var medium = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/MediumDelivery.asset");
                var profile = medium.GetCouchVisual(variant).GetComponent<CouchVisualBounds>();
                var cargoBounds = (Bounds)typeof(CouchCarryController).GetProperty("CargoBounds", flags).GetValue(couch);
                Assert.That(Vector3.Distance(cargoBounds.size, profile.CollisionBounds.size), Is.LessThan(.001f));
                Assert.That(cargoBounds.size.x, Is.InRange(2.239f, 2.241f));
                Assert.That(cargoBounds.size.z, Is.LessThanOrEqualTo(1.101f));
                Assert.That(sled.CanFitCouch(couch), Is.True);
                Assert.That(sled.GetCouchLoadingStatus(couch), Does.StartWith("Bring couch close"));
                Assert.That((int)typeof(SledController).GetMethod("FindAvailableDock", flags)
                    .Invoke(sled, new object[] { couch, false }), Is.GreaterThanOrEqualTo(0));

                var renderer = root.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name.EndsWith("LOD0"));
                var mesh = renderer.gameObject.AddComponent<MeshCollider>();
                mesh.sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Physics.SyncTransforms();
                for (int i = 0; i < 4; i++)
                {
                    Assert.That(profile.TryGetGrabPosition(i, out var saved), Is.True);
                    var actual = root.transform.InverseTransformPoint(couch.GetPoint(i).transform.position);
                    Assert.That(Vector3.Distance(actual, saved), Is.LessThan(.001f), "Saved overrides reach the live carry points.");
                    Assert.That(actual.y, Is.InRange(.2f, .4f));
                    float side = i < 2 ? -1f : 1f;
                    var ray = new Ray(root.transform.TransformPoint(actual), root.transform.TransformDirection(Vector3.back * side));
                    Assert.That(mesh.Raycast(ray, out var hit, .12f), Is.True, $"Grab {i} must meet the actual model surface.");
                    Assert.That(hit.distance, Is.InRange(.06f, .07f));
                }
                // Every saved dock can be selected without rebuilding its hierarchy.
                var docks = new SerializedObject(sled).FindProperty("m_couchDocks");
                for (int i = 0; i < sled.CouchDockCount; i++)
                {
                    var point = (Transform)docks.GetArrayElementAtIndex(i).objectReferenceValue;
                    root.transform.position = point.position;
                    Assert.That((int)typeof(SledController).GetMethod("FindAvailableDock", flags)
                        .Invoke(sled, new object[] { couch, false }), Is.EqualTo(i));
                }
                root.transform.localScale = Vector3.one * 2f;
                Assert.That(sled.CanFitCouch(couch), Is.False);
                Assert.That(sled.GetCouchLoadingStatus(couch), Is.EqualTo("Couch too large for sled"));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(sledRoot); }
        }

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
