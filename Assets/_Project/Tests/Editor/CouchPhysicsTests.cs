using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Player;
using NUnit.Framework;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    public sealed class CouchPhysicsTests
    {
        private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        [TestCase(0f, -2f)]
        [TestCase(100f, -2f)]
        [TestCase(300f, -5f)]
        public void AirborneSledDoesNotReceiveUpwardSupportFromGrips(float support, float fallingSpeed)
        {
            var method = typeof(CouchCarryController).GetMethod("CalculateGripLift", StaticPrivate);
            Assert.That((float)method.Invoke(null, new object[] { true, support, -.5f, fallingSpeed }), Is.Zero);
        }

        [Test]
        public void OrdinaryCouchLiftAndSledLiftBelowTheHandsRemainUnchanged()
        {
            var method = typeof(CouchCarryController).GetMethod("CalculateGripLift", StaticPrivate);
            Assert.That((float)method.Invoke(null, new object[] { false, 100f, -.5f, -2f }), Is.EqualTo(210f));
            Assert.That((float)method.Invoke(null, new object[] { true, 100f, .2f, -2f }), Is.EqualTo(300f).Within(.001f));
        }

        [TestCase(0, 0, 1f)]
        [TestCase(0, 2, 1f)]
        [TestCase(1, 1, 1.25f)]
        [TestCase(1, 2, 1.125f)]
        [TestCase(1, 4, 1.0625f)]
        [TestCase(4, 4, 1.25f)]
        [TestCase(5, 4, 1.25f)]
        public void CarrySprintBonus_IsSharedAndCapped(int sprinters, int carriers, float expected)
        {
            CouchCarrySettings settings = ScriptableObject.CreateInstance<CouchCarrySettings>();
            try
            {
                Assert.That(settings.GetSprintSpeedMultiplier(sprinters, carriers),
                    Is.EqualTo(expected).Within(0.0001f));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void CarrySprintBonus_UsesConfiguredMultiplier()
        {
            CouchCarrySettings settings = ScriptableObject.CreateInstance<CouchCarrySettings>();
            try
            {
                typeof(CouchCarrySettings).GetField("m_sprintSpeedMultiplier", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(settings, 1.4f);
                Assert.That(settings.GetSprintSpeedMultiplier(1, 2), Is.EqualTo(1.2f).Within(0.0001f));
                Assert.That(settings.GetSprintSpeedMultiplier(2, 2), Is.EqualTo(1.4f).Within(0.0001f));
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void CooperationEfficiency_IsPredictableForAgreementAndConflict()
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "CalculateCooperationEfficiency", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            float agreement = (float)method.Invoke(null,
                new object[] { 2, Vector3.forward * 2f, 2f });
            float conflict = (float)method.Invoke(null,
                new object[] { 2, Vector3.zero, 2f });

            Assert.That(agreement, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(conflict, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void CarryAcceleration_PreservesMomentumButReversesDecisively()
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "SelectAccelerationLimit", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            float braking = (float)method.Invoke(null,
                new object[] { Vector3.forward * 4f, Vector3.zero });
            float accelerating = (float)method.Invoke(null,
                new object[] { Vector3.forward, Vector3.forward * 4f });
            float reversing = (float)method.Invoke(null,
                new object[] { Vector3.forward * 4f, Vector3.back * 4f });

            Assert.That(braking, Is.LessThan(accelerating));
            Assert.That(reversing, Is.GreaterThan(accelerating));
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(270f)]
        public void DesiredCarryVelocity_IsIndependentOfCouchOrientation(float couchYaw)
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "CalculateDesiredCarryVelocity", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 localIntent = Quaternion.Euler(0f, -couchYaw, 0f) * Vector3.forward;
            Vector3 worldIntent = Quaternion.Euler(0f, couchYaw, 0f) * localIntent;
            Vector3 velocity = (Vector3)method.Invoke(null,
                new object[] { worldIntent, 1, 2f });

            Assert.That(velocity.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(velocity.y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(velocity.z, Is.EqualTo(2f).Within(0.0001f));
        }

        [TestCase(-1f, -1f)]
        [TestCase(1f, -1f)]
        [TestCase(-1f, 1f)]
        [TestCase(1f, 1f)]
        public void CarryFacingDirection_AlwaysPointsFromCarrierToAnchor(
            float anchorX,
            float anchorZ)
        {
            MethodInfo method = typeof(PlayerCouchCarrier).GetMethod(
                "CalculateCarryFacingDirection",
                StaticPrivate | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);

            Vector3 carrier = new Vector3(anchorX * 2f, 3f, anchorZ * 2f);
            Vector3 anchor = new Vector3(anchorX, 0.5f, anchorZ);
            Vector3 actual = (Vector3)method.Invoke(null, new object[] { carrier, anchor });
            Vector3 expected = Vector3.ProjectOnPlane(anchor - carrier, Vector3.up);

            Assert.That(actual.y, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(Vector3.Angle(actual, expected), Is.LessThan(0.01f));
        }

        [Test]
        public void DebugCarryBehaviours_OnlyChangeTheSharedMovementIntentSource()
        {
            MethodInfo method = typeof(DebugCouchBotController).GetMethod(
                "ResolveCarryMovementIntent", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 leaderIntent = new Vector3(0.25f, 0f, 0.5f);
            Vector3 cooperative = (Vector3)method.Invoke(null, new object[]
            {
                DebugCouchBotController.DebugCarryBehaviour.Cooperative,
                leaderIntent,
                Vector3.right
            });
            Vector3 opposing = (Vector3)method.Invoke(null, new object[]
            {
                DebugCouchBotController.DebugCarryBehaviour.Opposing,
                leaderIntent,
                Vector3.right
            });
            Vector3 fixedDirection = (Vector3)method.Invoke(null, new object[]
            {
                DebugCouchBotController.DebugCarryBehaviour.FixedDirection,
                leaderIntent,
                Vector3.right * 3f + Vector3.up
            });

            Assert.That(cooperative, Is.EqualTo(leaderIntent));
            Assert.That(opposing, Is.EqualTo(-leaderIntent));
            Assert.That(fixedDirection, Is.EqualTo(Vector3.right));
        }

        [Test]
        public void AttachmentCorrection_PreventsCarrierEscapingItsGrabPoint()
        {
            MethodInfo method = typeof(ThirdPersonPlayerController).GetMethod(
                "CalculateAttachmentCorrection", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 attemptedPosition = new Vector3(1.5f, 3f, 0f);
            Vector3 correction = (Vector3)method.Invoke(null, new object[]
            {
                attemptedPosition,
                Vector3.zero,
                Vector3.right,
                0.45f,
                1f
            });
            Vector3 correctedPosition = attemptedPosition + correction;

            Assert.That(correctedPosition.y, Is.EqualTo(attemptedPosition.y));
            Assert.That(Vector3.ProjectOnPlane(correctedPosition, Vector3.up).magnitude,
                Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void DirectionalResistance_ConstrainsPlayerButPreservesCouchIntent()
        {
            MethodInfo method = typeof(ThirdPersonPlayerController).GetMethod(
                "ApplyDirectionalResistance", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 pushingMovement = Vector3.back;
            object[] pushingArguments =
            {
                pushingMovement, new Vector3(0f, 0f, 0.45f), Vector3.zero,
                Vector3.forward, 0.45f, 0.7f, 1f, 0.3f, null
            };
            Vector3 resistedPush = (Vector3)method.Invoke(null, pushingArguments);
            Vector3 pushingIntent = (Vector3)pushingArguments[8];

            Vector3 pullingMovement = Vector3.forward;
            object[] pullingArguments =
            {
                pullingMovement, new Vector3(0f, 0f, 1f), Vector3.zero,
                Vector3.forward, 0.45f, 0.7f, 1f, 0.3f, null
            };
            Vector3 resistedPull = (Vector3)method.Invoke(null, pullingArguments);
            Vector3 pullingIntent = (Vector3)pullingArguments[8];

            Assert.That(resistedPush.sqrMagnitude, Is.LessThan(pushingMovement.sqrMagnitude));
            Assert.That(resistedPull.sqrMagnitude, Is.LessThan(pullingMovement.sqrMagnitude));
            Assert.That(pushingIntent, Is.EqualTo(pushingMovement));
            Assert.That(pullingIntent, Is.EqualTo(pullingMovement));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void TautPull_GroundedCarrierConvergesWithoutCrossingGripAxis(int fps)
        {
            var motor = typeof(ThirdPersonPlayerController);
            var resist = motor.GetMethod("ApplyDirectionalResistance", StaticPrivate);
            var ground = motor.GetMethod("CalculateGroundVelocity", StaticPrivate);
            var correct = motor.GetMethod("CalculateAttachmentCorrection", StaticPrivate);
            Vector3 position = new Vector3(.01f, 0f, 1f).normalized;
            for (int frame = 0; frame < fps; frame++)
            {
                float previousX = position.x;
                Vector3 movement = (Vector3)resist.Invoke(null, new object[]
                {
                    Vector3.forward, position, Vector3.zero, Vector3.forward, .45f, .7f, 1f, .3f, null
                });
                Vector3 velocity = (Vector3)ground.Invoke(null, new object[] { movement, Vector3.up, 4f });
                position += velocity / fps;
                position += (Vector3)correct.Invoke(null, new object[]
                {
                    position, Vector3.zero, Vector3.forward, .45f, 1f
                });
                Assert.That(position.x, Is.InRange(0f, previousX), $"Frame {frame}");
            }
            Assert.That(position.x, Is.LessThan(.001f));
        }

        [TestCase(0f)]
        [TestCase(30f)]
        [TestCase(60f)]
        public void IdleMotor_StaysStillOnSupportedSurface(float angle)
        {
            var floor = new GameObject("Ramp");
            var player = new GameObject("Idle player");
            try
            {
                var box = floor.AddComponent<BoxCollider>();
                box.size = new Vector3(10, 1, 10);
                floor.transform.rotation = Quaternion.Euler(0, 0, angle);
                Vector3 normal = floor.transform.up;
                Vector3 point = new Vector3(100, 100, 100);
                floor.transform.position = point - normal * .5f;
                var capsule = player.AddComponent<CharacterController>();
                capsule.height = 1.33f;
                capsule.radius = .6f;
                capsule.slopeLimit = 90f;
                capsule.skinWidth = .08f;
                player.transform.position = point + normal * .6f + Vector3.up * .065f;
                Physics.SyncTransforms();
                var type = typeof(ThirdPersonPlayerController);
                var support = type.GetMethod("HasSupportingFace", StaticPrivate);
                Assert.That(support.Invoke(null, new object[] { box, point, normal }), Is.True);
                var motor = player.AddComponent<ThirdPersonPlayerController>();
                const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
                type.GetField("m_characterController", instance).SetValue(motor, capsule);
                type.GetField("m_groundNormal", instance).SetValue(motor, normal);
                type.GetField("m_currentSpeed", instance).SetValue(motor, 4.5f);
                var velocity = (Vector3)type.GetMethod("CalculateMotorVelocity", instance)
                    .Invoke(motor, new object[] { Vector3.zero });
                Assert.That(velocity, Is.EqualTo(Vector3.down * 2f));
                for (int i = 0; i < 10; i++) capsule.Move(velocity / 60);
                Vector3 start = player.transform.position;
                for (int i = 0; i < 120; i++) capsule.Move(velocity / 60);
                Assert.That(Vector3.Distance(start, player.transform.position), Is.LessThan(.005f));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(floor);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator WalkingOffBox_KeepsOutwardSpeedAndLosesSupport()
        {
            // ControllerColliderHit callbacks require play mode.
            yield return new UnityEngine.TestTools.EnterPlayMode();
            var floor = new GameObject("Box");
            var player = new GameObject("Walking player");
            try
            {
                var box = floor.AddComponent<BoxCollider>();
                box.size = new Vector3(4, 2, 4);
                floor.transform.position = new Vector3(98, 99, 100);
                player.transform.position = new Vector3(99.5f, 101, 100);
                var capsule = player.AddComponent<CharacterController>();
                capsule.radius = .6f;
                capsule.slopeLimit = 90f;
                var motor = player.AddComponent<ThirdPersonPlayerController>();
                Physics.SyncTransforms();
                const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
                var type = motor.GetType();
                type.GetField("m_characterController", instance).SetValue(motor, capsule);
                type.GetField("m_currentSpeed", instance).SetValue(motor, 1f);
                type.GetField("m_verticalVelocity", instance).SetValue(motor, -2f);
                var move = type.GetMethod("MoveWithExitRestriction", instance);
                var velocity = type.GetMethod("CalculateMotorVelocity", instance);
                move.Invoke(motor, new object[] { Vector3.down * .2f });
                Assert.That(motor.IsGrounded, Is.True);
                for (int i = 0; i < 90; i++)
                {
                    Vector3 speed = (Vector3)velocity.Invoke(motor, new object[] { Vector3.right });
                    Assert.That(speed.x, Is.EqualTo(1f).Within(.001f));
                    move.Invoke(motor, new object[] { speed / 60 });
                }
                Assert.That(motor.IsGrounded, Is.False);
                Assert.That(player.transform.position.x, Is.GreaterThan(100.9f));
                Assert.That(player.transform.position.y, Is.LessThan(100.5f));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(floor);
            }
            yield return new UnityEngine.TestTools.ExitPlayMode();
        }

        [TestCase(15f)]
        [TestCase(45f)]
        [TestCase(80f)]
        public void BoxEdge_DoesNotCountAsARamp(float angle)
        {
            var floor = new GameObject("Ledge");
            try
            {
                var box = floor.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                var support = typeof(ThirdPersonPlayerController).GetMethod("HasSupportingFace", StaticPrivate);
                var normal = Quaternion.Euler(0, 0, -angle) * Vector3.up;
                Assert.That(support.Invoke(null, new object[] { box, new Vector3(.5f, .5f, 0), normal }), Is.False);
            }
            finally { Object.DestroyImmediate(floor); }
        }

        [Test]
        public void GroundVelocity_PreservesUnconstrainedSpeedOnSlopes()
        {
            var ground = typeof(ThirdPersonPlayerController).GetMethod("CalculateGroundVelocity", StaticPrivate);
            Vector3 normal = (Vector3.up - Vector3.forward).normalized;
            Vector3 velocity = (Vector3)ground.Invoke(null, new object[] { Vector3.forward, normal, 4f });
            Assert.That(velocity.magnitude, Is.EqualTo(4f).Within(.0001f));
            Assert.That(Vector3.Dot(velocity, normal), Is.EqualTo(0f).Within(.0001f));
        }

        [Test]
        public void HorizontalCarryForce_DoesNotDragPointMovingWithCarrierIntent()
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "CalculateHorizontalCarryForce", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 force = (Vector3)method.Invoke(null, new object[]
            {
                Vector3.zero,
                Vector3.forward * 2f,
                Vector3.forward,
                2f,
                1f,
                1f
            });

            Assert.That(force.sqrMagnitude, Is.LessThan(0.0001f));
        }

        [Test]
        public void OffCentreHorizontalForce_ProducesMirroredYawTorque()
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "CalculateHorizontalCarryTorque", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 leftTorque = (Vector3)method.Invoke(null,
                new object[] { Vector3.zero, Vector3.left, Vector3.forward * 100f });
            Vector3 rightTorque = (Vector3)method.Invoke(null,
                new object[] { Vector3.zero, Vector3.right, Vector3.forward * 100f });
            Vector3 centreTorque = (Vector3)method.Invoke(null,
                new object[] { Vector3.zero, Vector3.zero, Vector3.forward * 100f });

            Assert.That(leftTorque.y, Is.EqualTo(-rightTorque.y).Within(0.0001f));
            Assert.That(Mathf.Abs(leftTorque.y), Is.GreaterThan(0f));
            Assert.That(centreTorque.sqrMagnitude, Is.LessThan(0.0001f));
        }

        [Test]
        public void OpposingInputs_ProduceZeroDesiredTranslation()
        {
            MethodInfo method = typeof(CouchCarryController).GetMethod(
                "CalculateDesiredCarryVelocity", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 velocity = (Vector3)method.Invoke(null,
                new object[] { Vector3.forward + Vector3.back, 2, 2.5f });

            Assert.That(velocity.sqrMagnitude, Is.LessThan(0.0001f));
        }

        [TestCase(0f, true)]
        [TestCase(45f, true)]
        [TestCase(90f, false)]
        [TestCase(180f, false)]
        public void GrabFacing_RequiresPlayerToLookTowardCouch(float yaw, bool expected)
        {
            MethodInfo method = typeof(PlayerCouchCarrier).GetMethod(
                "IsFacingTarget", StaticPrivate);
            Assert.That(method, Is.Not.Null);

            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            bool result = (bool)method.Invoke(null, new object[]
            {
                Vector3.zero,
                forward,
                Vector3.forward * 2f,
                0.35f
            });

            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
