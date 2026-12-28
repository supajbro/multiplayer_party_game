using System.Reflection;
using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class ShoppingTrolleyTests
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase(-.6f, 0f, -2f)]
        [TestCase(.4f, 1.2f, -1.8f)]
        public void GrabCentresPlayerAtHandleAndFollowsTrolley(float x, float y, float z)
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Player.prefab"));
            var cart = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Environment/ShoppingTrolley/ShoppingTrolley.prefab"));
            try
            {
                var interactor = player.GetComponent<PlayerShoppingTrolleyInteractor>();
                var trolley = cart.GetComponent<ShoppingTrolleyController>();
                cart.transform.SetPositionAndRotation(new Vector3(10f, 2f, -6f), Quaternion.Euler(0f, 70f, 0f));
                var localPosition = new Vector3(x, y, z);
                var localRotation = Quaternion.Euler(0f, 23f, 0f);
                player.transform.SetPositionAndRotation(cart.transform.TransformPoint(localPosition),
                    cart.transform.rotation * localRotation);
                Vector3 start = player.transform.position;
                typeof(PlayerShoppingTrolleyInteractor).GetMethod("CapturePushPose", Hidden)
                    .Invoke(interactor, new object[] { trolley });
                var follow = typeof(PlayerShoppingTrolleyInteractor).GetMethod("ApplyPushPose", Hidden);
                float half = trolley.Settings.AuraAttachTime * .5f;
                follow.Invoke(interactor, new object[] { trolley, half });
                Assert.That(Vector3.Distance(player.transform.position,
                    Vector3.Lerp(start, trolley.PushPoint.position, .5f)), Is.LessThan(.0001f));
                follow.Invoke(interactor, new object[] { trolley, half });
                Assert.That(Vector3.Distance(player.transform.position, trolley.PushPoint.position), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(player.transform.rotation, trolley.PushPoint.rotation), Is.LessThan(.01f));

                cart.transform.SetPositionAndRotation(new Vector3(12f, 3f, -3f), Quaternion.Euler(8f, 130f, 4f));
                follow.Invoke(interactor, new object[] { trolley, .016f });
                Assert.That(Vector3.Distance(player.transform.position, trolley.PushPoint.position), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(player.transform.rotation, trolley.PushPoint.rotation), Is.LessThan(.01f));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(cart);
            }
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(210f)]
        public void OnlyForwardAndReverseDriveAlongMouseControlledHeading(float yaw)
        {
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Player.prefab"));
            var camera = new GameObject("Trolley test camera");
            try
            {
                var controller = player.GetComponent<ThirdPersonPlayerController>();
                camera.transform.rotation = Quaternion.Euler(35f, yaw, 0f);
                typeof(ThirdPersonPlayerController).GetField("m_cameraTransform", Hidden)
                    .SetValue(controller, camera.transform);
                Vector3 expected = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                foreach (float lateral in new[] { -1f, 0f, 1f })
                {
                    Assert.That(controller.TrolleyMovementIntent(new Vector2(lateral, 0f)), Is.EqualTo(Vector3.zero));
                    foreach (float throttle in new[] { -1f, 1f })
                    {
                        Vector2 input = new Vector2(lateral, throttle).normalized;
                        Assert.That(Vector3.Distance(controller.TrolleyMovementIntent(input), expected * throttle),
                            Is.LessThan(.0001f), "A/D must not steer or reduce W/S speed.");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(camera);
            }
        }
    }
}
