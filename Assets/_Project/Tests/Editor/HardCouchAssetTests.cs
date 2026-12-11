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
    public sealed class HardCouchAssetTests
    {
        [Test]
        public void LuxuryAssetsHaveValidLodsMaterialsAndEditableBounds()
        {
            CouchGuys.Editor.HardCouchAuthoring.Validate();
        }

        [Test]
        public void EveryHardCouchFitsTheActualSledDockAndHasReachableGrabPositions()
        {
            var sled=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Sled.prefab").GetComponent<SledController>();
            var half=new SerializedObject(sled).FindProperty("m_dockHalfExtents").vector2Value;
            var hard=AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/HardDelivery.asset");
            Assert.That(hard.CouchVisualCount,Is.EqualTo(3));
            for(int i=0;i<hard.CouchVisualCount;i++)
            {
                var prefab=hard.GetCouchVisual(i);var profile=prefab.GetComponent<CouchVisualBounds>();
                Assert.That(prefab.transform.localScale,Is.EqualTo(Vector3.one));
                var bounds=profile.CollisionBounds;
                Assert.That(bounds.size.x,Is.LessThan(half.x*2-.015f));
                Assert.That(bounds.size.z,Is.LessThan(half.y*2-.015f));
                Assert.That(Mathf.Abs(bounds.min.y),Is.LessThan(.002f));
                for(int k=0;k<4;k++)
                {
                    Assert.That(profile.TryGetGrabPosition(k,out var p),Is.True);
                    Assert.That(Mathf.Abs(p.x),Is.LessThan(bounds.extents.x));
                    Assert.That(p.y,Is.InRange(.2f,.4f));
                    Assert.That(k<2?p.z<bounds.min.z:p.z>bounds.max.z,Is.True);
                }
            }
        }

        [Test]
        public void HardSelectionIsSerializedAndDisjointFromEasyAndMedium()
        {
            var couch=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab").GetComponent<CouchCarryController>();
            var data=new SerializedObject(couch);
            var hard=AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/HardDelivery.asset");
            Assert.That(data.FindProperty("m_hardDeliveryVisuals").objectReferenceValue,Is.SameAs(hard));
            var pool=Enumerable.Range(0,3).Select(hard.GetCouchVisual).ToArray();
            Assert.That(pool.Distinct().Count(),Is.EqualTo(3));Assert.That(pool,Has.None.Null);
            foreach(string tier in new[]{"Easy","Medium"})
            {
                var other=AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>($"Assets/_Project/Settings/Delivery/{tier}Delivery.asset");
                Assert.That(pool.Intersect(Enumerable.Range(0,other.CouchVisualCount).Select(other.GetCouchVisual)),Is.Empty);
            }
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            object[] args={DeliveryTier.Hard,0,0};typeof(CouchCarryController).GetMethod("GetModelVariantRange",flags).Invoke(couch,args);
            Assert.That((int)args[1],Is.EqualTo(16));Assert.That((int)args[2],Is.EqualTo(3));
            for(int i=0;i<3;i++)Assert.That(typeof(CouchCarryController).GetMethod("ResolveModelVariant",flags).Invoke(couch,new object[]{16+i}),Is.SameAs(pool[i]));
        }
    }
}
