using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Enemies;
using FishNet.Object;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.ProceduralGeneration;
using FishNet.Object.Synchronizing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    public sealed class MultipleDeliveryTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private GameObject m_host;
        private DeliveryManager m_manager;

        private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Fields).Invoke(target, args);

        [SetUp]
        public void SetUp()
        {
            m_host = new GameObject("MultipleDeliveryTest");
            m_host.SetActive(false);
            m_manager = m_host.AddComponent<DeliveryManager>();
            Set(m_manager, "m_generator", m_host.GetComponent<NeighbourhoodGenerator>());
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_host);

        [TestCase("Easy", 0, 2000, 1500)]
        [TestCase("Medium", 500, 7500, 5500)]
        [TestCase("Hard", 2000, 20000, 14000)]
        public void SuburbsPayoutsPreserveOtherRegionsAndEntryCosts(string name, int cost, int suburbs, int standard)
        {
            var tier = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(
                $"Assets/_Project/Settings/Delivery/{name}Delivery.asset");
            Assert.That(tier.PurchasePrice, Is.EqualTo(cost));
            Assert.That(tier.RewardForRegion("suburbs"), Is.EqualTo(suburbs));
            Assert.That(tier.RewardForRegion("countryside"), Is.EqualTo(standard));
            Assert.That(tier.RewardForRegion(null), Is.EqualTo(standard));
        }

        [Test]
        public void EveryHouseTierIsEligibleInEveryZoneRegardlessOfRouteLengthOrTerrain()
        {
            var house = new GameObject("Delivery eligibility house");
            try
            {
                var property = house.AddComponent<GeneratedProperty>();
                var destination = house.AddComponent<DeliveryDestination>();
                var tiers = new[] { "Easy", "Medium", "Hard" }
                    .Select(name => AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(
                        $"Assets/_Project/Settings/Delivery/{name}Delivery.asset")).ToArray();
                Assert.That(tiers, Has.All.Not.Null);
                for (int houseTier = 0; houseTier < tiers.Length; houseTier++)
                {
                    property.SetEasyDeliveryHouse(houseTier == 0);
                    destination.Initialise(house.transform,
                        houseTier == 2 ? DeliveryDestinationType.Mansion : DeliveryDestinationType.Standard,
                        "House", 1f, 1f, true);
                    foreach (SuburbZone zone in System.Enum.GetValues(typeof(SuburbZone)))
                    foreach (float distance in new[] { 0f, 120f, 300f, 12000f })
                    {
                        destination.SetRouteMetrics(new DeliveryRouteMetrics(true, GridCoordinate.Zero,
                            distance, distance, 12000f, 65f, 0, 0, 0f, 0f, 100f,
                            DeliveryDifficultyZone.Final, zone));
                        for (int tier = 0; tier < tiers.Length; tier++)
                            Assert.That(tiers[tier].IsDestinationEligible(destination), Is.EqualTo(tier == houseTier),
                                $"House tier {houseTier}, delivery tier {tier}, zone {zone}, distance {distance}");
                    }
                }
            }
            finally { Object.DestroyImmediate(house); }
        }

        [Test]
        public void HouseEligibilityStillRequiresAReachableRouteAndValidDeliveryPoint()
        {
            var house = new GameObject("Invalid delivery house");
            try
            {
                house.AddComponent<GeneratedProperty>().SetEasyDeliveryHouse(true);
                var destination = house.AddComponent<DeliveryDestination>();
                var tier = AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(
                    "Assets/_Project/Settings/Delivery/EasyDelivery.asset");
                Assert.That(tier, Is.Not.Null);
                Assert.That(tier.IsDestinationEligible(null), Is.False);
                destination.Initialise(house.transform, DeliveryDestinationType.Standard, "House", 1f, 1f, true);
                Assert.That(tier.IsDestinationEligible(destination), Is.False);
                destination.SetRouteMetrics(new DeliveryRouteMetrics(false, GridCoordinate.Zero,
                    20f, 20f, 0f, 0f, 0, 0, 0f, 0f, 0f, DeliveryDifficultyZone.Easy));
                Assert.That(tier.IsDestinationEligible(destination), Is.False);
                destination.SetRouteMetrics(new DeliveryRouteMetrics(true, GridCoordinate.Zero,
                    20f, 20f, 0f, 0f, 0, 0, 0f, 0f, 0f, DeliveryDifficultyZone.Easy));
                destination.Initialise(null, DeliveryDestinationType.Standard, "House", 1f, 1f, true);
                Assert.That(tier.IsDestinationEligible(destination), Is.False);
                destination.Initialise(house.transform, DeliveryDestinationType.Standard, "House", 1f, 1f, false);
                Assert.That(tier.IsDestinationEligible(destination), Is.False);
            }
            finally { Object.DestroyImmediate(house); }
        }

        [Test]
        public void ExhaustedDifficultyCannotReuseReservedHousesOrBlockOtherDifficulties()
        {
            Set(m_manager, "m_candidatesReady", true);
            var candidates = Get<List<int>[]>(m_manager, "m_tierCandidates");
            candidates[0].AddRange(new[] { 0, 1 });
            candidates[1].Add(2);
            candidates[2].Add(3);
            var reservations = Get<HashSet<int>>(m_manager, "m_usedDestinationIndices");
            reservations.Add(0);
            Assert.That(Call(m_manager, "SelectDestinationIndex", 0), Is.EqualTo(1));
            reservations.Add(1);
            Assert.That(Call(m_manager, "SelectDestinationIndex", 0), Is.EqualTo(-1));
            Assert.That(Call(m_manager, "SelectDestinationIndex", 1), Is.EqualTo(2));
            Assert.That(Call(m_manager, "SelectDestinationIndex", 2), Is.EqualTo(3));
            reservations.Remove(0);
            Assert.That(Call(m_manager, "SelectDestinationIndex", 0), Is.EqualTo(0));
        }

        [TestCase("truck", "m_loadedTruck")]
        [TestCase("sled", "m_mountedSled")]
        [TestCase("hoverboard", "m_mountedHoverboard")]
        public void UnattendedCargoUsesVehicleRadiusAndDeliveryIdentity(string kind, string attachment)
        {
            var vehicle = new GameObject(kind);
            vehicle.SetActive(false);
            var couchObject = new GameObject("Matching cargo");
            couchObject.SetActive(false);
            var otherObject = new GameObject("Other cargo");
            otherObject.SetActive(false);
            var destinationObject = new GameObject("Recipient destination");
            try
            {
                if (kind == "truck") vehicle.AddComponent<TruckController>();
                else if (kind == "sled") vehicle.AddComponent<SledController>();
                else vehicle.AddComponent<MagneticHoverboardController>();
                var networkVehicle = vehicle.GetComponent<NetworkObject>();
                var couch = couchObject.AddComponent<CouchCarryController>();
                var other = otherObject.AddComponent<CouchCarryController>();
                Get<SyncVar<int>>(couch, "m_deliveryId").Value = 11;
                Get<SyncVar<int>>(other, "m_deliveryId").Value = 12;
                Get<SyncVar<NetworkObject>>(couch, attachment).Value = networkVehicle;
                Get<SyncVar<NetworkObject>>(other, attachment).Value = networkVehicle;
                var destination = destinationObject.AddComponent<DeliveryDestination>();
                destination.Initialise(destinationObject.transform, DeliveryDestinationType.Standard, "Test", 1f, 1f, true);
                var job = new DeliveryInstance { Id = 11, TierIndex = 0, Status = DeliveryState.Transport };
                vehicle.transform.position = Vector3.right * 5f;
                couch.transform.position = Vector3.right * 20f; // Cargo offsets do not change vehicle range.
                Assert.That(Receive(job, couch, destination), Is.True);
                Assert.That(Receive(job, other, destination), Is.False);
                job.Id = 12;
                Assert.That(Receive(job, other, destination), Is.True); // Same tier, independent delivery.
                Assert.That(Get<SyncVar<NetworkObject>>(other, attachment).Value, Is.SameAs(networkVehicle));
                vehicle.transform.position = Vector3.right * 5.01f;
                Assert.That(Receive(job, other, destination), Is.False);
                Set(m_manager, "m_vehicleDeliveryRadius", 6f);
                Assert.That(Receive(job, other, destination), Is.True);
                job.Status = DeliveryState.Accepted;
                Assert.That(Receive(job, other, destination), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(couchObject);
                Object.DestroyImmediate(otherObject);
                Object.DestroyImmediate(vehicle);
                Object.DestroyImmediate(destinationObject);
            }
        }

        [Test]
        public void EnemyTruckCargoCannotAutoDeliver()
        {
            var vehicle = new GameObject("Enemy truck");
            vehicle.SetActive(false);
            var cargo = new GameObject("Stolen couch");
            cargo.SetActive(false);
            var recipient = new GameObject("Destination");
            try
            {
                var truck = vehicle.AddComponent<TruckController>();
                Set(truck, "m_getaway", vehicle.AddComponent<GetawayTruckController>());
                var couch = cargo.AddComponent<CouchCarryController>();
                Get<SyncVar<int>>(couch, "m_deliveryId").Value = 1;
                Get<SyncVar<NetworkObject>>(couch, "m_loadedTruck").Value = vehicle.GetComponent<NetworkObject>();
                var destination = recipient.AddComponent<DeliveryDestination>();
                destination.Initialise(recipient.transform, DeliveryDestinationType.Standard, "Test", 1f, 1f, true);
                Assert.That(Receive(new DeliveryInstance { Id = 1, Status = DeliveryState.Transport }, couch, destination), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(cargo);
                Object.DestroyImmediate(vehicle);
                Object.DestroyImmediate(recipient);
            }
        }

        private bool Receive(DeliveryInstance job, CouchCarryController couch, DeliveryDestination destination)
        {
            object[] args = { job, couch, destination, false };
            return (bool)m_manager.GetType().GetMethod("CanReceiveCouch", Fields).Invoke(m_manager, args);
        }

        [Test]
        public void ThievesUseLoadedSledGripsAndConfiguredSpeedWithoutChangingDeliveryIdentity()
        {
            var sledObject = new GameObject("Thief sled");
            sledObject.SetActive(false);
            var cargoObject = new GameObject("Assigned delivery couch");
            cargoObject.SetActive(false);
            var settings = ScriptableObject.CreateInstance<SledSettings>();
            try
            {
                var sled = sledObject.AddComponent<SledController>();
                var couch = cargoObject.AddComponent<CouchCarryController>();
                var sledCarry = sled.CarryController;
                Set(sledCarry, "m_sledSettings", settings);
                Get<SyncVar<int>>(couch, "m_deliveryId").Value = 42;
                Get<SyncVar<NetworkObject>>(couch, "m_mountedSled").Value = sledObject.GetComponent<NetworkObject>();
                var target = typeof(ThiefNavigator).GetMethod("GetTheftCarryTarget", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(target.Invoke(null, new object[] { couch }), Is.SameAs(sledCarry));
                Assert.That(couch.DeliveryId, Is.EqualTo(42));
                float couchSpeed = (float)Call(couch, "GetConfiguredMoveSpeed", 1);
                Assert.That((float)Call(sledCarry, "GetConfiguredMoveSpeed", 1),
                    Is.EqualTo(couchSpeed * settings.MovementSpeedMultiplier).Within(.001f));
                Get<SyncVar<NetworkObject>>(couch, "m_mountedSled").Value = null;
                Assert.That(target.Invoke(null, new object[] { couch }), Is.SameAs(couch));
                Assert.That(target.Invoke(null, new object[] { null }), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(cargoObject);
                Object.DestroyImmediate(sledObject);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void GetawayClearanceIgnoresSourceSledButKeepsOtherVehiclesAsObstacles()
        {
            var sledObject = new GameObject("Source sled");
            sledObject.SetActive(false);
            var cargoObject = new GameObject("Mounted couch");
            cargoObject.SetActive(false);
            var obstacle = new GameObject("Other vehicle");
            obstacle.SetActive(false);
            try
            {
                var sled = sledObject.AddComponent<SledController>();
                var sledCollider = sledObject.AddComponent<BoxCollider>();
                var otherCollider = obstacle.AddComponent<BoxCollider>();
                var couch = cargoObject.AddComponent<CouchCarryController>();
                Get<SyncVar<NetworkObject>>(couch, "m_mountedSled").Value = sledObject.GetComponent<NetworkObject>();
                var plannerType = typeof(GetawayTruckController).Assembly.GetType("CouchGuys.Gameplay.Vehicles.CouchClearancePath", true);
                object planner = System.Activator.CreateInstance(plannerType, true);
                Set(planner, "m_couch", couch);
                Assert.That((bool)Call(planner, "Ignore", sledCollider), Is.True);
                Assert.That((bool)Call(planner, "Ignore", otherCollider), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(cargoObject);
                Object.DestroyImmediate(sledObject);
                Object.DestroyImmediate(obstacle);
            }
        }

        [Test]
        public void DeliveryPingTransfersFocusWithoutLosingTheNumberOrCriticalTimer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<PlayerWeaponHudView>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab");
            var view = Object.Instantiate(prefab);
            try
            {
                var timer = view.m_deliveryTimerTemplate;
                timer.Bind(23, "23");
                timer.ShowIdentifier(true);
                timer.Present(view, 7.2f, 180f, true);
                Assert.That(timer.transform.localScale.x, Is.GreaterThan(1f));
                Assert.That(Get<TMPro.TMP_Text>(timer, "m_routeLabel").text, Is.EqualTo("DELIVER HERE"));
                Assert.That(Get<TMPro.TMP_Text>(timer, "m_countdown").text, Is.EqualTo("00:08"));
                timer.Present(view, 7f, 180f, false, true, true);
                Assert.That(Get<TMPro.TMP_Text>(timer, "m_routeLabel").text, Is.EqualTo("ON BOARD"));
                Assert.That(timer.transform.localScale.x, Is.EqualTo(1f));
                timer.Present(view, 6f, 180f, false, false, true);
                Assert.That(timer.GetComponent<CanvasGroup>().alpha, Is.LessThan(1f));
                Assert.That(Get<TMPro.TMP_Text>(timer, "m_identifier").text, Is.EqualTo("23"));
                timer.Present(view, 5f, 180f, false);
                Assert.That(timer.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
                Assert.That(timer.transform.localScale.x, Is.EqualTo(1f));
            }
            finally { Object.DestroyImmediate(view.gameObject); }
        }

        [TestCase(1920, 1080)]
        [TestCase(1280, 720)]
        public void SnapshotReconstructsFiveDistinctPingTimersWithoutDuplicates(int width, int height)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<PlayerWeaponHudView>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab");
            Assert.That(prefab, Is.Not.Null);
            var view = Object.Instantiate(prefab);
            try
            {
                view.gameObject.SetActive(false);
                view.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                ((RectTransform)view.transform).sizeDelta = new Vector2(width, height);
                var hud = m_host.AddComponent<PlayerWeaponHud>();
                Set(hud, "m_view", view);
                Set(hud, "m_delivery", m_manager);
                var deliveries = Get<SyncList<DeliveryInstance>>(m_manager, "m_deliveries");
                int[] tiers = { 2, 0, 1, 0, 2 };
                for (int i = 0; i < tiers.Length; i++)
                    deliveries.Add(new DeliveryInstance { Id = i + 1, TierIndex = tiers[i], CouchObjectId = -1 });
                Call(hud, "SyncDeliveryTimers");
                Call(hud, "LayoutDeliveryTimers");
                var timers = Get<Dictionary<int, DeliveryTimerHudView>>(hud, "m_deliveryTimers");
                var original = timers.ToDictionary(pair => pair.Key, pair => pair.Value);
                Assert.That(timers.Count, Is.EqualTo(5));
                Assert.That(view.m_deliveryCount.text, Is.EqualTo("5"));
                Assert.That(view.m_deliveryEmptyState.activeSelf, Is.False);
                Assert.That(view.m_deliveryTimerTemplate.gameObject.activeSelf, Is.False);
                Assert.That(view.GetComponentsInChildren<DeliveryTimerHudView>(true).Length, Is.EqualTo(6));
                var bounds = view.m_deliveryTimerContent.rect;
                foreach (Vector3 target in new[] { new Vector3(.5f, .6f, 1f), new Vector3(.5f, .5f, -1f),
                             new Vector3(-1f, .9f, 1f), new Vector3(2f, .9f, 1f), new Vector3(.5f, 2f, 1f) })
                {
                    var occupied = new List<Rect>();
                    foreach (var pair in timers)
                    {
                        var timer = pair.Value;
                        Assert.That(timer.DeliveryId, Is.EqualTo(pair.Key));
                        Assert.That(timer.transform.parent, Is.EqualTo(view.m_deliveryTimerContent));
                        timer.Place(target, occupied, view.m_deliveryTimerSpacing);
                        Assert.That(occupied.Count, Is.GreaterThan(0));
                        Rect badge = occupied.Last();
                        Assert.That(bounds.Contains(badge.min) && bounds.Contains(badge.max), Is.True);
                        Assert.That(occupied.Take(occupied.Count - 1).Any(other => other.Overlaps(badge)), Is.False);
                        Assert.That(((RectTransform)timer.transform).anchoredPosition, Is.EqualTo(badge.center));
                    }
                    Assert.That(occupied.Count, Is.EqualTo(5));
                }
                Call(hud, "SyncDeliveryTimers");
                Assert.That(view.GetComponentsInChildren<DeliveryTimerHudView>(true).Length, Is.EqualTo(6));
                foreach (var entry in original) Assert.That(timers[entry.Key], Is.SameAs(entry.Value));
            }
            finally { Object.DestroyImmediate(view.gameObject); }
        }
    }
}
