using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Input;
using CouchGuys.ProceduralGeneration;
using FishNet.Component.Transforming;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    public sealed class FlameCouchRideTests
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/FlameCouchRide.prefab";
        public const string SettingsPath = "Assets/_Project/Settings/Vehicles/FlameCouchRideSettings.asset";

        [Test]
        public void SavedPurchaseUsesScriptedControllerSettingsAndFourIndividualSeatEntries()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var ride = prefab.GetComponent<FlameCouchController>();
            Assert.That(ride.Settings, Is.SameAs(AssetDatabase.LoadAssetAtPath<FlameCouchSettings>(SettingsPath)));
            Assert.That(ride.Settings.MainRoadPause, Is.EqualTo(3f));
            Assert.That(ride.Settings.MaximumSpeed, Is.GreaterThan(ride.Settings.DepotSpeed * 5));
            Assert.That(prefab.GetComponent<TruckController>(), Is.Null);
            Assert.That(prefab.GetComponent<NetworkTransform>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one * .94f));
            var registered = new SerializedObject(prefab.GetComponent<NetworkObject>()).FindProperty("NetworkBehaviours");
            Assert.That(registered.arraySize, Is.EqualTo(2));
            Assert.That(Enumerable.Range(0, 2).Select(i => registered.GetArrayElementAtIndex(i).objectReferenceValue), Does.Contain(ride));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(ride.GetSeat(i), Is.Not.Null); Assert.That(ride.GetEntry(i), Is.Not.Null);
                Assert.That(ride.GetSeat(i).forward.z, Is.GreaterThan(.99f));
                Assert.That(ride.GetEntry(i).position.z, Is.GreaterThan(ride.GetSeat(i).position.z + 1));
            }
            var purchase = AssetDatabase.LoadAssetAtPath<VehiclePurchaseBehaviour>("Assets/_Project/Settings/Shop/flamecouch_purchase.asset");
            Assert.That(purchase.VehiclePrefab, Is.SameAs(prefab.GetComponent<NetworkObject>()));
            Assert.That(new SerializedObject(purchase).FindProperty("m_allowStationaryPrefab").boolValue, Is.False);
            Assert.That(UphillExitRestrictionConfiguration.Load().Prefab.AllowsScriptedRide(ride), Is.True);
        }

        [Test]
        public void WaterRegionLaunchesEachSeatOntoItsOwnPartOfTheIsland()
        {
            const string path = "Assets/Scenes/WaterRegion.unity";
            Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path), Is.True);
            var couch = AssetDatabase.LoadAssetAtPath<FlameCouchController>(PrefabPath);
            Assert.That(new SerializedObject(couch).FindProperty("m_travelToWater").boolValue, Is.True);
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var roots = scene.GetRootGameObjects();
                var arrival = roots.SelectMany(root => root.GetComponentsInChildren<WaterRegionArrival>()).Single();
                var ground = roots.SelectMany(root => root.GetComponentsInChildren<MeshCollider>()).Single();
                for (int i = 0; i < 4; i++)
                {
                    var offset = couch.GetSeat(i).position - couch.transform.position;
                    var start = arrival.FlightPosition(i, offset, arrival.RevealSeconds);
                    var mid = arrival.FlightPosition(i, offset, (arrival.RevealSeconds + arrival.Duration) * .5f);
                    var end = arrival.FlightPosition(i, offset, arrival.Duration);
                    Assert.That(Vector3.Distance(start, arrival.CouchPosition(arrival.RevealSeconds) + arrival.Heading * offset), Is.LessThan(.001f));
                    Assert.That(mid.y, Is.GreaterThan(start.y));
                    Assert.That(Vector3.Distance(end, arrival.Landing(i)), Is.LessThan(.001f));
                    Assert.That(ground.enabled, Is.True);
                    var localEnd = ground.transform.InverseTransformPoint(end);
                    var bounds = ground.sharedMesh.bounds;
                    Assert.That(localEnd.y, Is.EqualTo(bounds.center.y).Within(.001f));
                    Assert.That(localEnd.x, Is.InRange(bounds.min.x, bounds.max.x));
                    Assert.That(localEnd.z, Is.InRange(bounds.min.z, bounds.max.z));
                    if (i > 0) Assert.That(Vector3.Distance(end, arrival.Landing(i - 1)), Is.GreaterThan(1.2f));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(CardinalDirection.North)] [TestCase(CardinalDirection.East)]
        [TestCase(CardinalDirection.South)] [TestCase(CardinalDirection.West)]
        public void RouteCrossesSavedGarageThenFollowsGeneratedSpineAndStopsAtTunnelEnd(CardinalDirection direction)
        {
            using (var fixture = FlameCouchRoadFixture.Create(direction, new Vector3(731, 8, -429)))
            {
                var settings = AssetDatabase.LoadAssetAtPath<FlameCouchSettings>(SettingsPath);
                Vector3 start = fixture.Depot.VehicleArrival.position;
                Assert.That(FlameCouchRoute.TryBuild(fixture.Generator, fixture.Depot, start, settings, out var route), Is.True);
                route.Sample(0, out var first, out _); Assert.That(Vector3.Distance(start, first), Is.LessThan(.001f));
                route.Sample(route.Length, out var end, out _);
                var generator = fixture.Generator;
                var pose = NeighbourhoodBorderGenerator.TunnelPose(generator, generator.SummitExitPortal);
                float extent = generator.SummitTunnelForwardExtent;
                Assert.That(extent, Is.EqualTo(1194f));
                Assert.That(extent, Is.EqualTo(settings.BlackoutLead + settings.FadeDistance));
                Assert.That(settings.BlackoutLead, Is.GreaterThan(1000f));
                Vector3 origin = pose.position + Vector3.up * settings.HoverClearance;
                Assert.That(Vector3.Distance(end, origin + pose.forward * extent), Is.LessThan(.001f));
                route.Sample(route.Length - extent, out var tunnelStart, out _);
                Assert.That(Vector3.Distance(tunnelStart, origin), Is.LessThan(.01f));
                route.Sample(route.Length - extent * .5f, out var middle, out _);
                Assert.That(Vector3.Distance(middle, origin + pose.forward * (extent * .5f)), Is.LessThan(.01f));
                Assert.That(settings.RideFade(extent), Is.Zero);
                Assert.That(settings.RideFade(settings.BlackoutLead + settings.FadeDistance * .5f), Is.EqualTo(.5f).Within(.001f));
                Assert.That(settings.RideFade(settings.BlackoutLead), Is.EqualTo(1f));
                Assert.That(settings.RideFade(0f), Is.EqualTo(1f));
                Assert.That(end.y, Is.GreaterThan(start.y + 70));
                Assert.That(route.JoinDistance, Is.GreaterThan(1f));
                for (float d = route.JoinDistance; d <= route.Length; d += 1.73f)
                {
                    route.Sample(d, out var point, out var forward);
                    Assert.That(Mathf.Abs(fixture.Generator.WorldToMapLocal(point).x), Is.LessThan(.002f), "left the middle road");
                    Assert.That(forward.sqrMagnitude, Is.EqualTo(1f).Within(.001f));
                    Assert.That(float.IsNaN(point.y), Is.False);
                }
                Directory.CreateDirectory("Artifacts");
                var door = fixture.Depot.VehicleGarageSafetyVolume;
                File.AppendAllText("Artifacts/FlameCouchRouteInspection.txt", direction + " door=" + door.bounds +
                    ", arrival=" + start + ", road=" + fixture.Generator.GeneratedStartingArea.RoadConnection.position +
                    ", joinDistance=" + route.JoinDistance + ", total=" + route.Length + "\n");
            }
        }

        [Test]
        public void DepartureClearsTheSavedDepotWallsAndOpenGarage()
        {
            using (var fixture = FlameCouchRoadFixture.Create(CardinalDirection.North, new Vector3(1000, 0, 1000)))
            {
                var ride = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
                try
                {
                    var settings = ride.GetComponent<FlameCouchController>().Settings;
                    Assert.That(FlameCouchRoute.TryBuild(fixture.Generator, fixture.Depot, fixture.Depot.VehicleArrival.position, settings, out var route), Is.True);
                    fixture.Depot.ApplyDoorStates(false, true, true); Physics.SyncTransforms();
                    var walls = fixture.Depot.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
                    float maximum = 0; string worst = "";
                    Action<Vector3, Quaternion> inspect = (position, rotation) =>
                    {
                        foreach (var box in ride.GetComponents<BoxCollider>()) foreach (var wall in walls)
                            if (Physics.ComputePenetration(box, position, rotation, wall, wall.transform.position, wall.transform.rotation, out _, out float depth) && depth > maximum)
                            { maximum = depth; worst = wall.name + " at " + position; }
                    };
                    for (float d = 0f; d <= route.JoinDistance; d += .25f)
                    {
                        route.Sample(d, out var position, out var forward); var rotation = route.Rotation(d);
                        Assert.That(Vector3.Dot(rotation * Vector3.up, Vector3.up), Is.GreaterThan(.9999f), "departure tilted the couch");
                        var planar = Vector3.ProjectOnPlane(forward, Vector3.up);
                        if (planar.sqrMagnitude > .000001f)
                            Assert.That(Vector3.Dot(rotation * Vector3.forward, planar.normalized), Is.GreaterThan(.9999f), "departure turned the couch sideways");
                        inspect(position, rotation);
                    }
                    Directory.CreateDirectory("Artifacts"); File.WriteAllText("Artifacts/FlameCouchGarageClearance.txt", maximum + " " + worst);
                    Assert.That(maximum, Is.LessThan(.08f), worst);
                }
                finally { Object.DestroyImmediate(ride); }
            }
        }

        [Test]
        public void GarageHeightOnlySegmentsNeverTipTheCouch()
        {
            var route = new FlameCouchRoute();
            route.Add(new Vector3(0, .18f, 0)); route.Add(new Vector3(0, .12f, 0)); route.Add(new Vector3(0, .12f, 10)); route.MarkRoadJoin();
            foreach (float d in new[] { 0f, .02f, .05f, .1f, 5f })
            {
                Assert.That(Vector3.Dot(route.Rotation(d) * Vector3.up, Vector3.up), Is.GreaterThan(.9999f));
                Assert.That(Vector3.Dot(route.Rotation(d) * Vector3.forward, Vector3.forward), Is.GreaterThan(.9999f));
            }
        }

        [Test]
        public void ScaledCouchStillFitsFourNormalSizeRobots()
        {
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            var robot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"));
            SharedPlayerTestVisuals.Attach(robot);
            try
            {
                string[] prefixes = { "Head", "Face", "Ear", "Neck", "Torso", "Chest", "Shoulder", "UpperArm", "Forearm", "Hand", "Elbow", "Hover", "Wrist", "Palm", "Finger", "Thumb" };
                var renderers = robot.GetComponentsInChildren<Renderer>(true).Where(r =>
                    r.gameObject.activeInHierarchy && (r is MeshRenderer || r is SkinnedMeshRenderer) && prefixes.Any(p => r.name.StartsWith(p)) && !r.name.Contains("Weapon")).ToArray();
                Assert.That(renderers.Length, Is.GreaterThan(0));
                Physics.SyncTransforms();
                var bounds = renderers[0].bounds; foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
                Assert.That(bounds.size.x, Is.InRange(1.1f, 1.3f), "Measure actual gameplay-size geometry, not stale renderer bounds");
                var ride = couch.GetComponent<FlameCouchController>();
                float pitch = Vector3.Distance(ride.GetSeat(0).position, ride.GetSeat(1).position);
                float sideClearance = 2.60545f * couch.transform.localScale.x - (pitch * 1.5f + bounds.size.x * .5f);
                Directory.CreateDirectory("Artifacts");
                File.WriteAllText("Artifacts/FlameCouchScaledRobotFit.txt", "Robot width=" + bounds.size.x + ", seat pitch=" + pitch + ", adjacent clearance=" + (pitch - bounds.size.x) + ", outer-arm clearance=" + sideClearance);
                Assert.That(pitch - bounds.size.x, Is.GreaterThan(.015f), "four robots overlap");
                Assert.That(sideClearance, Is.GreaterThan(.004f), "outer robots intersect the armrests");
            }
            finally { Object.DestroyImmediate(robot); Object.DestroyImmediate(couch); }
        }

        [Test]
        public void RealGeneratedTerrainUnderNetworkWorldRemainsValidSpawnGround()
        {
            var world = new GameObject("Networked suburbs ground regression");
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            try
            {
                var network = world.AddComponent<NetworkObject>();
                var generator = world.AddComponent<NeighbourhoodGenerator>();
                generator.ConfigureDecorative(AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset"));
                generator.Generate(12345);
                Assert.That(generator.GeneratedTerrain, Is.Not.Null);
                var terrain = generator.GeneratedTerrain.GetComponent<MeshCollider>();
                Assert.That(terrain.GetComponentInParent<NetworkObject>(), Is.SameAs(network));
                // Keep real generated terrain, remove roofs/props from this ground-filter
                // regression so it measures the networked world ownership distinction.
                foreach (var collider in world.GetComponentsInChildren<Collider>(true)) collider.enabled = collider == terrain;
                Physics.SyncTransforms();
                var vertices = terrain.sharedMesh.vertices; var triangles = terrain.sharedMesh.triangles;
                Vector3 sample = terrain.transform.TransformPoint((vertices[triangles[0]] + vertices[triangles[1]] + vertices[triangles[2]]) / 3f);
                Assert.That(Physics.Raycast(sample + Vector3.up * 10f, Vector3.down, out var actualHit, 20f), Is.True);
                Assert.That(actualHit.collider, Is.SameAs(terrain));
                var args = new object[] { sample, Vector3.zero };
                bool found = (bool)typeof(FlameCouchController).GetMethod("TryGround", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(couch.GetComponent<FlameCouchController>(), args);
                Directory.CreateDirectory("Artifacts");
                File.WriteAllText("Artifacts/FlameCouchNetworkWorldGround.txt", "Actual generated terrain under world NetworkObject: " + found + ", hit=" + args[1]);
                Assert.That(found, Is.True, "Generated terrain is world geometry even when its owning world root is networked");
            }
            finally { Object.DestroyImmediate(couch); Object.DestroyImmediate(world); }
        }

        [Test]
        public void SpawnVisibilityChecksBoundsAndOcclusionAcrossDifferentViews()
        {
            var type = typeof(FlameCouchController).Assembly.GetType("CouchGuys.Gameplay.Vehicles.FlameCouchSpawnVisibility");
            var frustum = type.GetMethod("Frustum", BindingFlags.Static | BindingFlags.NonPublic);
            var visible = type.GetMethod("IsVisible", BindingFlags.Static | BindingFlags.NonPublic);
            Vector3 eye = new Vector3(10000, 500, 10000);
            var planes = (Plane[])frustum.Invoke(null, new object[] { eye, Quaternion.identity, 60f, 1.777f, 500f, 0f });
            var front = new Bounds(eye + Vector3.forward * 20f, Vector3.one * 2f);
            var rear = new Bounds(eye - Vector3.forward * 20f, Vector3.one * 2f);
            Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.True);
            Assert.That((bool)visible.Invoke(null, new object[] { rear, eye, planes }), Is.False);
            var rearPlanes = (Plane[])frustum.Invoke(null, new object[] { eye, Quaternion.Euler(0,180,0), 60f, 1.777f, 500f, 0f });
            Assert.That((bool)visible.Invoke(null, new object[] { rear, eye, rearPlanes }), Is.True, "Another player looking backwards must veto a rear spawn");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var networkWorld = new GameObject("Networked world occlusion regression");
            networkWorld.AddComponent<NetworkObject>(); networkWorld.AddComponent<NeighbourhoodGenerator>();
            try
            {
                wall.transform.position = eye + Vector3.forward * 10f; wall.transform.localScale = new Vector3(20,20,1); Physics.SyncTransforms();
                Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.False);
                wall.GetComponent<Renderer>().enabled = false;
                Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.True, "Invisible collision cannot hide a spawn");
                wall.GetComponent<Renderer>().enabled = true;
                wall.transform.SetParent(networkWorld.transform, true); Physics.SyncTransforms();
                Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.False, "Opaque scenery under the networked world still occludes");
                var actor = new GameObject("Spawned actor is not scenery"); actor.transform.SetParent(networkWorld.transform); actor.AddComponent<NetworkObject>();
                wall.transform.SetParent(actor.transform, true); Physics.SyncTransforms();
                Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.True, "An actor's own NetworkObject must not become an occluder merely because it lives under the world");
                wall.transform.SetParent(networkWorld.transform, true);
                wall.transform.localScale = new Vector3(.2f,20,1); Physics.SyncTransforms();
                Assert.That((bool)visible.Invoke(null, new object[] { front, eye, planes }), Is.True, "A narrow occluder hiding only the centre cannot hide the whole enemy");
            }
            finally { Object.DestroyImmediate(wall); Object.DestroyImmediate(networkWorld); }
        }

        [Test]
        public void AmbushSettingsUseRegisteredExistingEnemyPrefabs()
        {
            var settings = AssetDatabase.LoadAssetAtPath<FlameCouchSettings>(SettingsPath);
            Assert.That(settings.EnableAmbush, Is.True);
            Assert.That(settings.AmbushThiefCount, Is.EqualTo(12)); Assert.That(settings.AmbushCarCount, Is.EqualTo(6));
            Assert.That(settings.AmbushThiefPrefabs.Length, Is.GreaterThan(0));
            foreach (var thief in settings.AmbushThiefPrefabs)
            {
                Assert.That(thief.GetComponent<CouchGuys.Gameplay.Enemies.ThiefNavigator>(), Is.Not.Null);
                Assert.That(thief.GetComponent<CouchGuys.Gameplay.Enemies.EnemyWeapon>(), Is.Not.Null);
                Assert.That(thief.GetComponent<FlameCouchAmbushMember>(), Is.Not.Null);
            }
            Assert.That(settings.AmbushRogueCarPrefab.GetComponent<CouchGuys.Gameplay.Enemies.RogueCar>(), Is.Not.Null);
            Assert.That(settings.AmbushRogueCarSettings.PlayerCollisionDamage, Is.Zero);
            Assert.That(settings.AmbushRogueCarSettings.PlayerKnockbackForce, Is.Zero);
        }

        [Test]
        public void SavedEngineLoopsUseBothRequestedSoundsAndSpeedResponse()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var emitters = new SerializedObject(prefab.GetComponent<FlameCouchController>()).FindProperty("m_engineAudio");
            Assert.That(emitters.arraySize, Is.EqualTo(2));
            string[] clips = { "spaceEngine_003", "freesound_community-thrusters_loopwav-14699" };
            for (int i = 0; i < 2; i++)
            {
                var emitter = (VehicleAudioEmitter)emitters.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(emitter, Is.Not.Null);
                var data = new SerializedObject(emitter);
                var voice = (AudioSource)data.FindProperty("m_engineLoopSource").objectReferenceValue;
                Assert.That(voice.clip.name, Is.EqualTo(clips[i]));
                Assert.That(voice.loop, Is.True); Assert.That(voice.playOnAwake, Is.False);
                Assert.That(voice.spatialBlend, Is.EqualTo(1f)); Assert.That(voice.dopplerLevel, Is.Zero);
                foreach (var property in new[] { "m_enginePitchBySpeed", "m_engineVolumeBySpeed" })
                {
                    var curve = data.FindProperty(property).animationCurveValue;
                    Assert.That(curve.Evaluate(1f), Is.GreaterThan(curve.Evaluate(.1f)));
                }
            }
        }

        [Test]
        public void SavedSmokeUsesFourPipeMarkersAndExistingSmokeMaterial()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var references = new SerializedObject(prefab.GetComponent<FlameCouchController>()).FindProperty("m_exhaustSmoke");
            Assert.That(references.arraySize, Is.EqualTo(4));
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Equipment/Jetpack/JetpackSmoke.prefab").GetComponentInChildren<ParticleSystemRenderer>(true).sharedMaterial;
            for (int i = 0; i < 4; i++)
            {
                var smoke = (ParticleSystem)references.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(smoke, Is.Not.Null);
                Assert.That(smoke.transform.parent.name, Is.EqualTo($"Exhaust_{i+1:00}"));
                Assert.That(smoke.transform.localPosition, Is.EqualTo(Vector3.zero));
                Assert.That(smoke.transform.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That(smoke.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
                Assert.That(smoke.main.loop, Is.True);
                Assert.That(smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.EqualTo(original));
            }
        }

        [Test]
        public void PassengerCameraKeepsItsOffsetAcrossUnevenVehicleSteps()
        {
            var target = new GameObject("Moving couch camera target");
            var rig = new GameObject("Passenger camera regression");
            try
            {
                target.transform.position = new Vector3(10000, 10000, 10000);
                var camera = rig.AddComponent<CouchGuys.CameraSystem.ThirdPersonCameraController>();
                camera.FollowVehicle(target.transform, 8f, .5f, 0f, -65f, 70f, 14f, 18f, .25f, compensateTranslation: true);
                var update = camera.GetType().GetMethod("UpdateVehicleCamera", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int i = 0; i < 120; i++) update.Invoke(camera, new object[] { 1f / 60f });
                Vector3 offset = rig.transform.position - target.transform.position;
                // Alternate held frames and 1.3 m steps (65 m/s at 50 Hz).
                for (int i = 0; i < 60; i++)
                {
                    if (i % 3 != 0) target.transform.position += Vector3.forward * 1.3f;
                    update.Invoke(camera, new object[] { i % 2 == 0 ? 1f / 60f : 1f / 144f });
                    Assert.That(Vector3.Distance(rig.transform.position - target.transform.position, offset), Is.LessThan(.005f), "Camera lags then catches up to couch translation");
                }
            }
            finally { Object.DestroyImmediate(rig); Object.DestroyImmediate(target); }
        }

        [Test]
        public void MissingGeneratedRoadOrGarageDoesNotStartAnOffRoadShortcut()
        {
            Assert.That(FlameCouchRoute.TryBuild(null, null, Vector3.zero,
                AssetDatabase.LoadAssetAtPath<FlameCouchSettings>(SettingsPath), out _), Is.False);
            var empty = new FlameCouchRoute(); empty.Sample(100, out var position, out var forward);
            Assert.That(position, Is.EqualTo(Vector3.zero)); Assert.That(forward, Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void RideInputKeepsEmotesAvailableWithoutRestoringNormalGameplayControls()
        {
            var go = new GameObject("Flame Couch input eligibility");
            try
            {
                var input = go.AddComponent<PlayerInputReader>();
                input.SetGameplaySuppressed(true); Assert.That(input.CanOpenEmoteWheel, Is.False);
                input.SetScriptedRideActive(true);
                Assert.That(input.GameplaySuppressionRequested, Is.True);
                Assert.That(input.CanOpenEmoteWheel, Is.True); Assert.That(input.CanContinueEmoteWheel, Is.True);
                input.SetEmoteWheelOpen(true); Assert.That(input.CanOpenEmoteWheel, Is.False);
                input.SetEmoteWheelOpen(false); input.SetScriptedRideActive(false);
                Assert.That(input.GameplaySuppressionRequested, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }

    // Generate the actual central-road elevation data without unrelated houses/scenery.
    internal sealed class FlameCouchRoadFixture : IDisposable
    {
        internal GameObject Root;
        internal NeighbourhoodGenerator Generator;
        internal DepotController Depot;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static FlameCouchRoadFixture Create(CardinalDirection direction, Vector3 offset)
        {
            var fixture = new FlameCouchRoadFixture { Root = new GameObject("Flame Couch road fixture") };
            var depot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"), fixture.Root.transform);
            var starting = depot.GetComponent<StartingArea>();
            Vector3 desired = direction == CardinalDirection.North ? Vector3.forward : direction == CardinalDirection.South ? Vector3.back : direction == CardinalDirection.East ? Vector3.right : Vector3.left;
            depot.transform.rotation = Quaternion.LookRotation(desired, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(starting.RoadConnection.forward, Vector3.up), Vector3.up));
            depot.transform.position = offset; fixture.Depot = depot.GetComponent<DepotController>();
            var generator = fixture.Root.AddComponent<NeighbourhoodGenerator>(); fixture.Generator = generator;
            var type = typeof(NeighbourhoodGenerator);
            type.GetMethod("ApplyRegionConfiguration", Hidden).Invoke(generator, new object[] { AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset") });
            type.GetField("m_startDirection", Hidden).SetValue(generator, direction);
            type.GetField("m_gridOrigin", Hidden).SetValue(generator, starting.RoadConnection.position);
            type.GetField("m_generateOnStart", Hidden).SetValue(generator, false);
            type.GetField("<GeneratedStartingArea>k__BackingField", Hidden).SetValue(generator, starting);
            type.GetMethod("GenerateGuaranteedCentralRoad", Hidden).Invoke(generator, null);
            type.GetMethod("GenerateUphillExitRoad", Hidden).Invoke(generator, null);
            type.GetMethod("CalculateRoadConnections", Hidden).Invoke(generator, null);
            var coordinates = (List<GridCoordinate>)type.GetField("m_roadOrder", Hidden).GetValue(generator);
            var roads = (List<GeneratedRoad>)generator.GeneratedRoads;
            foreach (var coordinate in coordinates)
            {
                var go = new GameObject("Road " + coordinate); go.transform.SetParent(fixture.Root.transform);
                go.transform.position = generator.GridToWorld(coordinate);
                var road = go.AddComponent<GeneratedRoad>(); road.Initialise(coordinate, RoadConnections.None); roads.Add(road);
            }
            type.GetField("<IsGenerationReady>k__BackingField", Hidden).SetValue(generator, true);
            Physics.SyncTransforms(); return fixture;
        }
        public void Dispose() { if (Root != null) Object.DestroyImmediate(Root); }
    }
}
