using System.Linq;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Water;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class WaterRegionTests
    {
        [Test]
        public void DeliveryIslandsStayInTheirColourBandsAndShelterTheBoat()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/WaterRegion.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var region = roots.SelectMany(r => r.GetComponentsInChildren<WaterRegionGenerator>()).Single();
                var ocean = roots.SelectMany(r => r.GetComponentsInChildren<OceanWaves>()).Single();
                var boat = roots.SelectMany(r => r.GetComponentsInChildren<WaterBoatMotor>()).Single();
                Assert.That(new SerializedObject(boat).FindProperty("m_oceanSurface").objectReferenceValue, Is.SameAs(ocean));
                Assert.That(new SerializedObject(region).FindProperty("m_ocean").objectReferenceValue, Is.SameAs(ocean));
                Assert.That(ocean.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(10000));

                for (int seed = 0; seed < 32; seed++)
                {
                    var sites = region.Layout(seed);
                    ocean.SetShelters(sites, region.transform.position);
                    int deliveries = 0;
                    foreach (var site in sites)
                    {
                        if (!site.Asset.TryGetComponent(out IslandDelivery island)) continue;
                        deliveries++;
                        float radius = site.Position.magnitude;
                        if (island.Tier == DeliveryTier.Easy) Assert.That(radius, Is.InRange(407.99f, 454.01f));
                        else if (island.Tier == DeliveryTier.Medium) Assert.That(radius, Is.InRange(799.99f, 1010.01f));
                        else Assert.That(radius, Is.InRange(1439.99f, 1630.01f));
                        var shore = region.transform.position + site.Position - site.Position.normalized * site.Radius;
                        Assert.That(ocean.Height(shore, 3f), Is.EqualTo(ocean.transform.position.y).Within(.001f));
                    }
                    Assert.That(deliveries, Is.EqualTo(region.EasyCount + region.MediumCount + 1));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void OffshoreWavesGrowTallerAndSteeperAtCruisingSpeed()
        {
            var surface = new GameObject();
            try
            {
                var ocean = surface.AddComponent<OceanWaves>();
                float previousHeight = 0, previousSpeed = 0;
                foreach (float radius in new[] { 300f, 900f, 1500f })
                {
                    float height = 0, speed = 0, last = 0;
                    for (int i = 0; i < 5000; i++)
                    {
                        float time = i * .02f;
                        float angle = 17.78f * time / radius;
                        var point = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
                        float y = ocean.Height(point, time);
                        height += Mathf.Abs(y);
                        if (i > 0) speed += Mathf.Abs(y - last) / .02f;
                        last = y;
                    }
                    Assert.That(height, Is.GreaterThan(previousHeight * 1.5f));
                    Assert.That(speed, Is.GreaterThan(previousSpeed * 1.5f));
                    previousHeight = height;
                    previousSpeed = speed;
                }
            }
            finally { Object.DestroyImmediate(surface); }
        }
    }
}
