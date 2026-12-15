using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Shop;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Component.Transforming;
using FishNet.Managing.Object;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class GrappleGunTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void WorldPullAcceleratesAndTensionPreservesTangentialSwing()
        {
            var settings = ScriptableObject.CreateInstance<GrappleGunSettings>();
            try
            {
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_trajectoryCorrection").floatValue = 0f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var calculate = typeof(ThirdPersonPlayerController).GetMethod("CalculateWorldGrappleVelocity",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Vector3 velocity = (Vector3)calculate.Invoke(null, new object[] {
                    new Vector3(-5f, 0f, 8f), Vector3.right, Vector3.zero, true, settings, .02f });
                Assert.That(velocity.x, Is.EqualTo(settings.PlayerPullAcceleration * .02f).Within(.001f));
                Assert.That(velocity.z, Is.EqualTo(8f).Within(.001f));
                for (int i = 0; i < 200; i++)
                    velocity = (Vector3)calculate.Invoke(null, new object[] {
                        velocity, Vector3.right, Vector3.forward, true, settings, .02f });
                Assert.That(velocity.magnitude, Is.EqualTo(settings.PlayerMaximumSpeed).Within(.001f));
                Assert.That(velocity.z, Is.GreaterThan(8f), "Air steering builds tangential momentum.");
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void OneShotTrajectoryCorrectsDriftTowardAttachment()
        {
            var settings = ScriptableObject.CreateInstance<GrappleGunSettings>();
            try
            {
                var calculate = typeof(ThirdPersonPlayerController).GetMethod("CalculateWorldGrappleVelocity",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Vector3 velocity = (Vector3)calculate.Invoke(null, new object[] {
                    Vector3.forward * 8f, Vector3.right, Vector3.zero, true, settings, .02f });
                Assert.That(velocity.x, Is.GreaterThan(0f));
                Assert.That(velocity.z, Is.InRange(0f, 7.99f), "Automatic pulling corrects sideways drift toward the shot.");
                Assert.That(settings.MaximumPullDuration, Is.GreaterThan(settings.Cooldown));
                Assert.That(settings.TargetArrivalDistance, Is.GreaterThan(0f));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [TestCase(1f)]
        [TestCase(.5f)]
        [TestCase(0f)]
        public void WorldReleaseRetainsConfiguredMomentum(float preservation)
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            var settings = ScriptableObject.CreateInstance<GrappleGunSettings>();
            try
            {
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_releaseMomentum").floatValue = preservation;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var motor = player.GetComponent<ThirdPersonPlayerController>();
                var set = typeof(ThirdPersonPlayerController).GetMethod("SetWorldGrapple", PrivateInstance);
                set.Invoke(motor, new object[] { true, player.transform.position + Vector3.up * 20f, settings });
                var horizontal = typeof(ThirdPersonPlayerController).GetField("m_externalVelocity", PrivateInstance);
                var vertical = typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", PrivateInstance);
                Assert.That((float)vertical.GetValue(motor), Is.EqualTo(settings.PlayerLaunchSpeed).Within(.001f),
                    "Attaching starts the configured launch without waiting for another input sample.");
                horizontal.SetValue(motor, Vector3.forward * 20f);
                vertical.SetValue(motor, 12f);
                set.Invoke(motor, new object[] { false, Vector3.zero, settings });
                Assert.That((Vector3)horizontal.GetValue(motor), Is.EqualTo(Vector3.forward * 20f * preservation));
                Assert.That((float)vertical.GetValue(motor), Is.EqualTo(12f * preservation));
                Assert.That((float)typeof(ThirdPersonPlayerController).GetField("m_grappleFlightUntil", PrivateInstance)
                    .GetValue(motor), Is.GreaterThan(Time.time));
                // Repeated release notifications must never damp momentum a second time.
                set.Invoke(motor, new object[] { false, Vector3.zero, settings });
                Assert.That((float)vertical.GetValue(motor), Is.EqualTo(12f * preservation));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(settings); }
        }

        [Test]
        public void SavedGunHasEditableRopeAndWorldSettings()
        {
            var gun = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/GrappleGun.prefab");
            var rope = gun.GetComponentInChildren<LineRenderer>(true);
            Assert.That(rope, Is.Not.Null);
            Assert.That(rope.useWorldSpace, Is.True);
            Assert.That(rope.positionCount, Is.EqualTo(16));
            Assert.That(rope.enabled, Is.False);
            Assert.That(rope.sharedMaterial, Is.EqualTo(Resources.Load<Material>("Weapons/GrappleRope")));
            var settings = AssetDatabase.LoadAssetAtPath<GrappleGunSettings>("Assets/_Project/Settings/Weapons/GrappleGun.asset");
            Assert.That(settings.MaximumRange, Is.GreaterThan(0f));
            Assert.That(settings.BreakDistance, Is.GreaterThanOrEqualTo(settings.MaximumRange));
            Assert.That(settings.ArrivalDistance, Is.LessThan(settings.MaximumRange));
        }

        [Test]
        public void GrappleSettingsAreAssignedToNetworkPlayer()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GrappleGunSettings>("Assets/_Project/Settings/Weapons/GrappleGun.asset");
            Assert.That(settings, Is.Not.Null);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
            Assert.That(new SerializedObject(player.GetComponent<PlayerWeaponController>())
                .FindProperty("m_grappleSettings").objectReferenceValue, Is.EqualTo(settings));
        }

        [TestCase(0f, -10f, 0f, 1f)]
        [TestCase(0f, 10f, 0f, -1f)]
        [TestCase(10f, 0f, 1f, 0f)]
        [TestCase(-10f, 0f, -1f, 0f)]
        public void SwipeThrowsInItsDirectionWithStationaryCamera(float yaw, float pitch, float horizontal, float vertical)
        {
            var settings = ScriptableObject.CreateInstance<GrappleGunSettings>();
            try
            {
                Vector2 sweep = Vector2.zero;
                Vector2 gesture = new Vector2(yaw, pitch);
                Assert.That(settings.TryCalculateFlick(gesture, Vector3.forward, 0.2f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(gesture, Vector3.forward, 0.04f, ref sweep, out Vector3 medium), Is.True);
                Assert.That(medium.x * horizontal + medium.y * vertical, Is.GreaterThan(0f));
                Assert.That(medium.z, Is.GreaterThan(0f));
                Assert.That(settings.TryCalculateFlick(gesture * 3f, Vector3.forward, 0.04f, ref sweep, out Vector3 fast), Is.True);
                Assert.That(fast.magnitude, Is.GreaterThan(medium.magnitude));
                Assert.That(fast.magnitude, Is.LessThanOrEqualTo(settings.MaximumTargetSpeed));
                Assert.That(settings.TryCalculateFlick(gesture, Vector3.forward, 0f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(gesture, Vector3.forward, 1f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(new Vector2(float.NaN, 0f), Vector3.forward, 0.04f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(new Vector2(10f, 0f), Vector3.right, 0.04f, ref sweep, out Vector3 turned), Is.True);
                Assert.That(turned.z, Is.LessThan(0f));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void TinySwipesAndReversalsDoNotThrowAndPowerIsConfigurable()
        {
            var settings = ScriptableObject.CreateInstance<GrappleGunSettings>();
            try
            {
                Vector2 sweep = Vector2.zero;
                Vector2 jitter = new Vector2(0f, -1f);
                Assert.That(settings.TryCalculateFlick(jitter, Vector3.forward, 0.005f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(-jitter, Vector3.forward, 0.005f, ref sweep, out _), Is.False);
                Assert.That(sweep.magnitude, Is.EqualTo(1f).Within(0.001f));
                Assert.That(settings.TryCalculateFlick(new Vector2(4f, 0f), Vector3.forward, 0.02f, ref sweep, out _), Is.False);
                Assert.That(settings.TryCalculateFlick(new Vector2(-4f, 0f), Vector3.forward, 0.02f, ref sweep, out _), Is.False);
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_minimumPower").floatValue = 5f;
                serialized.FindProperty("m_maximumPower").floatValue = 5f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(settings.TryCalculateFlick(new Vector2(0f, -30f), Vector3.forward, 0.04f, ref sweep, out Vector3 impulse), Is.True);
                Assert.That(impulse.magnitude, Is.EqualTo(5f).Within(0.001f));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void PlayerFlickAddsMomentumAndUsesGravityVelocityForTakeoff()
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            try
            {
                var motor = player.GetComponent<ThirdPersonPlayerController>();
                var velocity = typeof(ThirdPersonPlayerController).GetField("m_externalVelocity", PrivateInstance);
                var vertical = typeof(ThirdPersonPlayerController).GetField("m_verticalVelocity", PrivateInstance);
                velocity.SetValue(motor, Vector3.left * 3f);
                vertical.SetValue(motor, 2f);
                typeof(ThirdPersonPlayerController).GetMethod("ApplyGrappleFlick", PrivateInstance)
                    .Invoke(motor, new object[] { new Vector3(0f, 10f, 20f), 40f, 3f, 1.5f, 1f });
                Assert.That((Vector3)velocity.GetValue(motor), Is.EqualTo(new Vector3(-3f, 0f, 20f)));
                Assert.That((float)vertical.GetValue(motor), Is.EqualTo(12f));
            }
            finally { Object.DestroyImmediate(player); }
        }

        [TestCase(1f)]
        [TestCase(50f)]
        [TestCase(0.01f)]
        public void EquippedMuzzleRemainsAtGunBarrelUnderScaledRig(float rigScale)
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            try
            {
                // Reproduce a weapon socket beneath an imported, scaled skeleton.
                var socket = new GameObject("ScaledWeaponSocket").transform;
                socket.SetParent(player.transform, false);
                socket.localPosition = new Vector3(0f, 1f, 0f);
                socket.localScale = Vector3.one * rigScale;
                var pistol = new GameObject("TestPistol").transform;
                pistol.SetParent(socket, false);
                var controller = player.GetComponent<PlayerWeaponController>();
                // The player now ships with a saved equipped gun. Remove that instance
                // before testing the legacy attachment fallback beneath a scaled socket.
                foreach (Transform child in player.GetComponentsInChildren<Transform>(true))
                    if (child != null && child.name == "Weapon_GrappleGun") Object.DestroyImmediate(child.gameObject);
                typeof(PlayerWeaponController).GetField("m_weaponModels", PrivateInstance)
                    .SetValue(controller, new Transform[] { pistol, null, null, null });
                typeof(PlayerWeaponController).GetMethod("EnsureGrappleModel", PrivateInstance).Invoke(controller, null);

                Transform model = socket.Find("Weapon_GrappleGun");
                Assert.That(model, Is.Not.Null);
                Transform muzzle = model.Find("Muzzle");
                Vector3 barrelOffset = muzzle.position - model.position;
                var source = Resources.Load<GrappleGunAssets>("Weapons/GrappleGunAssets").EquippedPrefab;
                Assert.That(barrelOffset.magnitude, Is.EqualTo(source.transform.Find("Muzzle").localPosition.magnitude).Within(0.001f));
                Assert.That(Vector3.Distance(model.lossyScale, source.transform.localScale), Is.LessThan(0.001f));
                Assert.That(model.GetComponentsInChildren<MeshFilter>().All(filter => filter.sharedMesh != null), Is.True);
            }
            finally { Object.DestroyImmediate(player); }
        }

        [Test]
        public void DroppedGrappleGunReusesTheActualWeaponMeshesAndLODs()
        {
            var pickup = Resources.Load<GameObject>("WeaponPickups/GrappleGun");
            var model = pickup.transform.Find("Weapon_GrappleGun");
            Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(model.gameObject),
                Is.EqualTo("Assets/_Project/Prefabs/Weapons/GrappleGun.prefab"));
            var filters = pickup.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length, Is.EqualTo(12));
            foreach (var filter in filters)
                Assert.That(AssetDatabase.GetAssetPath(filter.sharedMesh),
                    Is.EqualTo("Assets/_Project/Models/Weapons/GrappleGun/CG_GrappleGun.fbx"));
            var lods = model.GetComponent<LODGroup>().GetLODs();
            Assert.That(lods.Length, Is.EqualTo(3));
            foreach (var lod in lods) Assert.That(lod.renderers.Length, Is.EqualTo(4));
        }

        [Test]
        public void PickupShopAndVisualAssetsAreReadyForNetworkSpawning()
        {
            GameObject pickup = Resources.Load<GameObject>("WeaponPickups/GrappleGun");
            Assert.That(pickup, Is.Not.Null);
            Assert.That(pickup.GetComponent<WeaponPickup>(), Is.Not.Null);
            Assert.That(pickup.GetComponent<Rigidbody>().isKinematic, Is.False);
            Assert.That(pickup.GetComponent<Collider>().isTrigger, Is.False);
            Assert.That(new SerializedObject(pickup.GetComponent<WeaponPickup>())
                .FindProperty("m_weaponType").intValue, Is.EqualTo((int)PlayerWeaponType.GrappleGun));
            Assert.That(new SerializedObject(pickup.GetComponent<NetworkTransform>())
                .FindProperty("_clientAuthoritative").boolValue, Is.False);
            var spawnables = AssetDatabase.LoadAssetAtPath<SinglePrefabObjects>(
                "Assets/_Project/Settings/NetworkSpawnablePrefabs.asset");
            Assert.That(spawnables.Prefabs.Contains(pickup.GetComponent<NetworkObject>()), Is.True);
            GameObject model = Resources.Load<GrappleGunAssets>("Weapons/GrappleGunAssets").EquippedPrefab;
            Assert.That(model.GetComponentInChildren<MeshFilter>().sharedMesh, Is.Not.Null);
            Assert.That(model.transform.Find("Muzzle"), Is.Not.Null);
            Assert.That(Resources.Load<Material>("Weapons/GrappleRope"), Is.Not.Null);
            ShopItemDefinition item = Resources.Load<ShopCatalogue>("Shop/DeliveryManagerShop").Find("weapon_grapplegun");
            Assert.That(item, Is.Not.Null);
            Assert.That(item.PurchaseBehaviour, Is.TypeOf<WeaponPurchaseBehaviour>());
            Assert.That(item.Price, Is.GreaterThan(0));
        }

        [Test]
        public void GrappleMigrationPreservesExistingWeaponTuning()
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            try
            {
                var controller = player.GetComponent<PlayerWeaponController>();
                WeaponDefinition[] original = WeaponDefinition.CreateDefaults().Take(3).ToArray();
                typeof(WeaponDefinition).GetField("m_fireInterval", PrivateInstance).SetValue(original[0], 0.77f);
                typeof(PlayerWeaponController).GetField("m_weapons", PrivateInstance).SetValue(controller, original);
                typeof(PlayerWeaponController).GetMethod("EnsureWeaponDefinitions", PrivateInstance).Invoke(controller, null);
                var migrated = (WeaponDefinition[])typeof(PlayerWeaponController).GetField("m_weapons", PrivateInstance).GetValue(controller);
                Assert.That(migrated.Length, Is.EqualTo(4));
                for (int i = 0; i < original.Length; i++) Assert.That(migrated[i], Is.SameAs(original[i]));
                Assert.That(migrated[0].FireInterval, Is.EqualTo(0.77f));
                Assert.That(migrated[3].Type, Is.EqualTo(PlayerWeaponType.GrappleGun));
                Assert.That(migrated[3].Range, Is.GreaterThan(0f));
                Assert.That(migrated[3].PullForce, Is.GreaterThan(0f));
                Assert.That(migrated[3].PullSpeed, Is.GreaterThan(0f));
            }
            finally { Object.DestroyImmediate(player); }
        }

        [Test]
        public void PullAcceleratesSmoothlyCapsPullSpeedAndPreservesOtherMomentum()
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            try
            {
                var motor = player.GetComponent<ThirdPersonPlayerController>();
                FieldInfo velocity = typeof(ThirdPersonPlayerController).GetField("m_externalVelocity", PrivateInstance);
                MethodInfo pull = typeof(ThirdPersonPlayerController).GetMethod("ApplyGrapplePull", PrivateInstance);
                velocity.SetValue(motor, Vector3.forward * 5f);
                object[] args = { Vector3.right, 45f, 12f, 0.02f };
                pull.Invoke(motor, args);
                Vector3 first = (Vector3)velocity.GetValue(motor);
                Assert.That(first.x, Is.EqualTo(0.9f).Within(0.0001f));
                Assert.That(first.z, Is.EqualTo(5f));
                for (int i = 0; i < 100; i++) pull.Invoke(motor, args);
                Vector3 capped = (Vector3)velocity.GetValue(motor);
                Assert.That(capped.x, Is.EqualTo(12f).Within(0.0001f));
                Assert.That(capped.z, Is.EqualTo(5f));
                velocity.SetValue(motor, Vector3.right * 20f);
                pull.Invoke(motor, args);
                Assert.That((Vector3)velocity.GetValue(motor), Is.EqualTo(Vector3.right * 20f));
            }
            finally { Object.DestroyImmediate(player); }
        }
    }
}
