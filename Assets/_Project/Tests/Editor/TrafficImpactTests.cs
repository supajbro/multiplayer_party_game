using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Object.Synchronizing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class TrafficImpactTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_object;
        private GameObject m_trafficCar;
        private CarSettings m_carSettings;

        [TestCase(0f)]
        [TestCase(4f)]
        [TestCase(10f)]
        [TestCase(100f)]
        public void HoverboardTakesHalfTruckDamageWithTheSameThresholdAndCap(float speed)
        {
            var settings = AssetDatabase.LoadAssetAtPath<MagneticHoverboardSettings>(
                "Assets/Settings/Vehicles/MagneticHoverboardSettings.asset");
            Assert.That(settings.DamageSettings, Is.Not.Null);
            var truck = settings.DamageSettings;
            float truckDamage = Mathf.Min(Mathf.Max(0f, speed - truck.MinimumCollisionDamageSpeed) *
                truck.CollisionDamageMultiplier, truck.MaximumCollisionDamage);
            Assert.That(settings.CollisionDamage(speed), Is.EqualTo(truckDamage * .5f).Within(.001f));
            Assert.That(settings.BulletDamage(100f), Is.EqualTo(100f * truck.BulletDamageMultiplier * .5f));
            Assert.That(settings.BulletDamage(-100f), Is.Zero);
        }

        [Test]
        public void HoverboardCompoundCollidersShareOneWeaponDamageTarget()
        {
            m_object = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab"));
            var board = m_object.GetComponent<MagneticHoverboardController>();
            foreach (var collider in m_object.GetComponentsInChildren<Collider>(true))
                Assert.That(RocketProjectile.FindDamageTarget(collider), Is.SameAs(board));
        }

        [TearDown]
        public void TearDown()
        {
            if (m_object != null) Object.DestroyImmediate(m_object);
            if (m_trafficCar != null) Object.DestroyImmediate(m_trafficCar);
            if (m_carSettings != null) Object.DestroyImmediate(m_carSettings);
        }

        private TrafficVehicleController RecoveryCar(out PlayerHealth player)
        {
            m_trafficCar = new GameObject("Recovery traffic car");
            m_trafficCar.AddComponent<Rigidbody>();
            m_trafficCar.AddComponent<BoxCollider>();
            var car = m_trafficCar.AddComponent<TrafficVehicleController>();
            m_carSettings = ScriptableObject.CreateInstance<CarSettings>();
            typeof(TrafficVehicleController).GetField("m_settings", Private).SetValue(car, m_carSettings);
            m_object = new GameObject("Knocked down player");
            player = m_object.AddComponent<PlayerHealth>();
            m_object.transform.position = Vector3.forward * 3f;
            SetKnockedDown(player, true);
            Call(car, "TrackKnockedDownPlayer", player);
            return car;
        }

        private static void SetKnockedDown(PlayerHealth player, bool down) =>
            ((SyncVar<bool>)typeof(PlayerHealth).GetField("m_knockedDown", Private).GetValue(player)).Value = down;

        private static object Call(TrafficVehicleController car, string method, params object[] args) =>
            typeof(TrafficVehicleController).GetMethod(method, Private).Invoke(car, args);

        [Test]
        public void CarWaitsForRecoveryThenTwoFullSecondsEvenIfPlayerWalksAway()
        {
            var car = RecoveryCar(out var player);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 10f), Is.True);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 100f), Is.True,
                "The delay must start on recovery, rather than on impact.");
            SetKnockedDown(player, false);
            player.transform.position = Vector3.right * 10f;
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 101f), Is.True);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 102.99f), Is.True);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 103f), Is.False);
            Assert.That(Call(car, "IsRecoveringFromThisCar", player), Is.False);
        }

        [TestCase(0f, 0f, true)]
        [TestCase(0f, 3f, true)]
        [TestCase(0f, -3f, false)]
        [TestCase(4f, 3f, false)]
        [TestCase(0f, 30f, false)]
        public void CarBrakesOnlyWhileItsVictimRemainsInFront(float sideways, float forward, bool brakes)
        {
            var car = RecoveryCar(out var player);
            m_trafficCar.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            player.transform.position = m_trafficCar.transform.TransformPoint(new Vector3(sideways, 0f, forward));
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 10f), Is.EqualTo(brakes));
        }

        [Test]
        public void LeavingTheLaneWhileDownReleasesBrakeAndPoolResetClearsRecovery()
        {
            var car = RecoveryCar(out var player);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 10f), Is.True);
            player.transform.position = Vector3.right * 5f;
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 11f), Is.False);
            Assert.That(Call(car, "IsRecoveringFromThisCar", player), Is.True,
                "Continued chassis contact must not reapply the impact during recovery.");
            Call(car, "ResetSimulationServer");
            Assert.That(Call(car, "IsRecoveringFromThisCar", player), Is.False);
        }

        [Test]
        public void UnhitPlayersDoNotMakeTrafficYieldAndRemovedVictimsDoNotBlockIt()
        {
            var car = RecoveryCar(out var player);
            Call(car, "ResetSimulationServer");
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 10f), Is.False);
            Call(car, "TrackKnockedDownPlayer", player);
            player.gameObject.SetActive(false);
            Assert.That(Call(car, "UpdatePlayerRecoveryYield", 11f), Is.False);
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(225f)]
        public void TrafficImpulseReplacesOpposingPlayerVelocity(float heading)
        {
            m_object = new GameObject("Traffic impact player");
            m_object.SetActive(false);
            var controller = m_object.AddComponent<ThirdPersonPlayerController>();
            Vector3 direction = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            controller.ApplyExternalImpulse(-direction * 30f + Vector3.right * 5f);
            typeof(ThirdPersonPlayerController).GetField("m_currentSpeed", Private).SetValue(controller, 6f);

            controller.ApplyExternalImpulse(direction * 13f, true);

            Assert.That((ReadVelocity(controller) - direction * 13f).sqrMagnitude, Is.LessThan(0.0001f));
            Assert.That((float)typeof(ThirdPersonPlayerController).GetField("m_currentSpeed", Private)
                .GetValue(controller), Is.Zero);
            Assert.That((float)typeof(ThirdPersonPlayerController).GetField("m_vehicleImpactUntil", Private)
                .GetValue(controller), Is.GreaterThan(Time.time));
            Assert.That(controller.MovementLocked, Is.False, "Impact recovery must not latch the regular movement lock.");
        }

        [Test]
        public void OrdinaryPlayerImpulsesRemainAdditive()
        {
            m_object = new GameObject("Ordinary impact player");
            m_object.SetActive(false);
            var controller = m_object.AddComponent<ThirdPersonPlayerController>();
            controller.ApplyExternalImpulse(Vector3.forward * 3f);
            controller.ApplyExternalImpulse(Vector3.right * 4f);
            Assert.That(ReadVelocity(controller), Is.EqualTo(new Vector3(4f, 0f, 3f)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ThiefTrafficImpulseOverridesPreviousPushWithoutChangingOtherImpacts(bool directional)
        {
            m_object = new GameObject("Traffic impact thief");
            m_object.SetActive(false);
            var health = m_object.AddComponent<ThiefHealth>();
            ((SyncVar<float>)typeof(ThiefHealth).GetField("m_currentHealth", Private)
                .GetValue(health)).Value = 100f;
            var velocity = typeof(ThiefHealth).GetField("m_knockbackVelocity", Private);
            velocity.SetValue(health, Vector3.back * 20f);

            // Exercise the impact calculation without requiring a spawned network session.
            typeof(ThiefHealth).GetMethod("ApplyImpactServer", Private).Invoke(health,
                new object[] { 0f, Vector3.forward, 13f, 0f, true, directional });

            Assert.That((Vector3)velocity.GetValue(health),
                Is.EqualTo(Vector3.forward * (directional ? 13f : -7f)));
            Assert.That(health.IsBeingKnockedBack, Is.True);
        }

        private static Vector3 ReadVelocity(ThirdPersonPlayerController controller) =>
            (Vector3)typeof(ThirdPersonPlayerController).GetField("m_externalVelocity", Private).GetValue(controller);
    }
}
