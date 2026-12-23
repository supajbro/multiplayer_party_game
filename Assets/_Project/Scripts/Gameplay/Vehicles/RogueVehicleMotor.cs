using CouchGuys.Gameplay.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.Gameplay.Vehicles
{
    // Shared by rogue cars and getaway trucks. This is the only chassis motion writer.
    internal sealed class RogueVehicleMotor
    {
        private readonly Rigidbody m_body;
        private Vector3 m_progressPosition;
        private float m_stuckTime;
        private float m_reverseRemaining;
        private float m_reverseSteering = 1f;
        private bool m_targetReverse;
        private bool m_turnaround;
        private bool m_turnReverse;
        private Vector3 m_turnHeading;
        private float m_turnSign;
        private float m_turnPhaseTime;
        private float m_turnTime;
        private bool m_followRoad;
        private float m_groundAlignment;
        private float m_groundDamping;
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];

        internal void ConfigureRoadContact(float alignment, float damping)
        {
            m_followRoad = true;
            m_groundAlignment = alignment;
            m_groundDamping = damping;
        }

        private bool TryRoadNormal(out Vector3 normal)
        {
            normal = Vector3.up;
            if (!m_followRoad) return false;
            // Use the body's physics scene so isolated physics tests sample the same road.
            int count = m_body.gameObject.scene.GetPhysicsScene().Raycast(m_body.position + Vector3.up * 2.5f,
                Vector3.down, m_groundHits, 3.6f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = m_groundHits[i];
                if (hit.collider.attachedRigidbody == m_body || hit.normal.y < .5f ||
                    !TruckController.IsGroundSurface(hit.collider) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                normal = hit.normal;
                found = true;
            }
            return found;
        }

        private Vector3 GroundAlignment(Vector3 normal) =>
            Vector3.Cross(m_body.rotation * Vector3.up, normal) * m_groundAlignment -
            Vector3.ProjectOnPlane(m_body.angularVelocity, normal) * m_groundDamping;

        internal RogueVehicleMotor(Rigidbody body)
        {
            m_body = body;
            m_progressPosition = body.position;
        }

        internal float Drive(RogueCarSettings settings, Vector3 target, float maximumSpeed,
            float stoppingDistance, float dt, bool forwardOnly = false, bool committed = false,
            float maximumYawSpeed = float.PositiveInfinity)
        {
            if (m_body.isKinematic) m_body.isKinematic = false;
            m_reverseRemaining = Mathf.Max(0f, m_reverseRemaining - dt);
            bool grounded = TryRoadNormal(out Vector3 normal);
            Vector3 forward = Vector3.ProjectOnPlane(m_body.rotation * Vector3.forward, normal).normalized;
            Vector3 toTarget = Vector3.ProjectOnPlane(target - m_body.position, normal);
            float speed = Vector3.Dot(m_body.linearVelocity, forward);
            if (toTarget.magnitude <= stoppingDistance)
            {
                Stop(settings);
                return 0f;
            }
            if ((m_body.position - m_progressPosition).sqrMagnitude > .64f)
            {
                m_progressPosition = m_body.position;
                m_stuckTime = 0f;
            }
            else if (!committed && m_reverseRemaining <= 0f && !m_turnaround)
            {
                m_stuckTime += dt;
                if (m_stuckTime >= Mathf.Max(.1f, settings.StuckDetectionTime))
                {
                    m_reverseRemaining = 1.6f;
                    m_stuckTime = 0f;
                    m_reverseSteering = -m_reverseSteering;
                }
            }
            float angle = Vector3.SignedAngle(forward, toTarget, normal);
            if (!committed && forwardOnly && !m_turnaround && Mathf.Abs(angle) > 110f &&
                toTarget.magnitude < settings.MinTurningRadius * 3f)
            {
                m_turnaround = true;
                m_turnReverse = false;
                m_turnHeading = toTarget.normalized;
                m_turnSign = Mathf.Sign(angle);
                m_turnPhaseTime = 0f;
                m_turnTime = 0f;
                m_reverseRemaining = 0f;
                m_stuckTime = 0f;
            }
            if (m_turnaround)
            {
                m_turnPhaseTime += dt;
                m_turnTime += dt;
                float remainingAngle = Mathf.Abs(Vector3.SignedAngle(forward, m_turnHeading, normal));
                if (remainingAngle < 35f || m_turnTime >= settings.TurnaroundTimeout || !forwardOnly)
                    m_turnaround = false;
                else if (m_turnPhaseTime >= (m_turnReverse ? settings.TurnaroundReverseDuration : settings.TurnaroundForwardDuration))
                {
                    m_turnReverse = !m_turnReverse;
                    m_turnPhaseTime = 0f;
                }
            }
            if (forwardOnly) m_targetReverse = false;
            else if (settings.ReverseTowardsNearbyTargets)
            {
                if (Mathf.Abs(angle) > 110f && toTarget.magnitude < settings.MinTurningRadius * 2f) m_targetReverse = true;
                else if (Mathf.Abs(angle) < 75f || toTarget.magnitude > settings.MinTurningRadius * 3f) m_targetReverse = false;
            }
            bool stuckReverse = m_reverseRemaining > 0f;
            bool reversing = m_turnaround ? m_turnReverse : stuckReverse || m_targetReverse;
            float steering = m_turnaround ? m_turnSign * Mathf.Sign(speed) : stuckReverse ? m_reverseSteering : m_targetReverse
                ? Mathf.Clamp(-Vector3.SignedAngle(forward, -toTarget, normal) / 35f, -1f, 1f)
                : Mathf.Clamp(angle / 35f, -1f, 1f);
            float desiredSpeed = reversing ? -Mathf.Max(.1f, settings.ReverseSpeed) :
                maximumSpeed * Mathf.Lerp(1f, .35f, Mathf.Abs(angle) / 180f);
            if (m_turnaround && !reversing) desiredSpeed = Mathf.Min(desiredSpeed, settings.ReverseSpeed);
            if (!reversing && stoppingDistance > 0f)
                desiredSpeed = Mathf.Min(desiredSpeed, Mathf.Sqrt(2f * settings.Acceleration *
                    Mathf.Max(0f, toTarget.magnitude - stoppingDistance)));
            return ApplyDrive(settings, steering, desiredSpeed, dt, maximumYawSpeed, grounded, normal, forward, speed);
        }

        internal void BrakeManual(RogueCarSettings settings)
        {
            if (m_body.constraints == RigidbodyConstraints.FreezeAll || m_body.isKinematic || m_body.IsSleeping()) return;
            Vector3 velocity = m_body.linearVelocity;
            m_body.linearVelocity = Vector3.MoveTowards(velocity, Vector3.up * velocity.y,
                settings.Acceleration * Time.fixedDeltaTime);
        }

        internal float DriveManual(RogueCarSettings settings, float throttle, float cameraYaw)
        {
            float dt = Time.fixedDeltaTime;
            // Lock height only on level pavement. Leave gravity and wheel contacts free on
            // inclines, curbs and drops. Never use the driver or another vehicle as ground.
            Vector3 origin = m_body.position + Vector3.up * .5f;
            int count = m_body.gameObject.scene.GetPhysicsScene().Raycast(origin, Vector3.down,
                m_groundHits, .56f, ~0, QueryTriggerInteraction.Ignore);
            bool level = false;
            for (int i = 0; i < count; ++i)
            {
                var hit = m_groundHits[i];
                if (hit.collider.attachedRigidbody != null || hit.collider is CharacterController ||
                    !TruckController.IsGroundSurface(hit.collider) || hit.normal.y < .9999f ||
                    Mathf.Abs(hit.distance - .5f) > .04f) continue;
                level = true;
                break;
            }
            var constraints = level ? RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY
                : RigidbodyConstraints.FreezeRotation;
            if (m_body.constraints != constraints) m_body.constraints = constraints;
            // Match the hoverboard's camera steering, including at rest and in reverse.
            float yaw = m_body.rotation.eulerAngles.y;
            float error = Mathf.DeltaAngle(yaw, cameraYaw);
            float nextYaw = Mathf.MoveTowardsAngle(yaw, cameraYaw, settings.TurnSpeed * dt);
            Quaternion rotation = Quaternion.Euler(0f, nextYaw, 0f);
            m_body.MoveRotation(rotation);
            Vector3 forward = rotation * Vector3.forward;
            Vector3 velocity = m_body.linearVelocity;
            float speed = Vector3.Dot(velocity, forward);
            float desired = throttle * (throttle < 0f ? settings.ReverseSpeed : settings.MaxSpeed);
            Vector3 lateral = Vector3.ProjectOnPlane(velocity, Vector3.up) - forward * speed;
            float verticalSpeed = level ? 0f : Mathf.Min(velocity.y, 0f);
            m_body.linearVelocity = Vector3.up * verticalSpeed + lateral * Mathf.Clamp01(1f - 7f * dt) +
                forward * Mathf.MoveTowards(speed, desired, settings.Acceleration * dt);

            return Mathf.Clamp(error / 45f, -1f, 1f);
        }

        private float ApplyDrive(RogueCarSettings settings, float steering, float desiredSpeed, float dt,
            float maximumYawSpeed, bool grounded, Vector3 normal, Vector3 forward, float speed)
        {
            float acceleration = Mathf.Max(0f, settings.Acceleration);
            m_body.AddForce(forward * Mathf.Clamp((desiredSpeed - speed) / dt,
                -acceleration, acceleration), ForceMode.Acceleration);
            Vector3 lateral = Vector3.Cross(normal, forward);
            m_body.AddForce(-lateral * Vector3.Dot(m_body.linearVelocity, lateral) * 7f, ForceMode.Acceleration);
            float yawLimit = Mathf.Min(Mathf.Max(0f, settings.TurnSpeed),
                Mathf.Abs(speed) / Mathf.Max(.1f, settings.MinTurningRadius) * Mathf.Rad2Deg);
            yawLimit = Mathf.Min(yawLimit, maximumYawSpeed);
            float yaw = steering * Mathf.Sign(speed) * yawLimit * Mathf.Deg2Rad;
            Vector3 angular = normal * Mathf.Clamp((yaw - Vector3.Dot(m_body.angularVelocity, normal)) / dt,
                -settings.AngularAcceleration, settings.AngularAcceleration);
            if (grounded)
            {
                angular += GroundAlignment(normal);
                // Same modest speed-dependent road pressure as traffic cars.
                m_body.AddForce(-normal * Mathf.Clamp(Mathf.Abs(speed) * .35f, 0f, 5f), ForceMode.Acceleration);
            }
            ApplyAngularAcceleration(angular, settings);
            return steering;
        }

        private void ApplyAngularAcceleration(Vector3 acceleration, RogueCarSettings settings)
        {
            if (!settings.CompensateSteeringInertia)
            {
                m_body.AddTorque(acceleration, ForceMode.Acceleration);
                return;
            }
            Quaternion frame = m_body.rotation * m_body.inertiaTensorRotation;
            Vector3 torque = frame * Vector3.Scale(m_body.inertiaTensor, Quaternion.Inverse(frame) * acceleration);
            m_body.AddTorque(torque, ForceMode.Force);
        }

        internal void Stop(RogueCarSettings settings, bool holdPosition = false)
        {
            m_stuckTime = 0f;
            m_reverseRemaining = 0f;
            m_targetReverse = false;
            m_turnaround = false;
            m_progressPosition = m_body.position;
            if (m_body.isKinematic) return;
            float response = holdPosition ? 1f / Mathf.Max(.001f, Time.fixedDeltaTime) : Mathf.Max(0f, settings.Acceleration);
            bool grounded = TryRoadNormal(out Vector3 normal);
            m_body.AddForce(-Vector3.ProjectOnPlane(m_body.linearVelocity, normal) * response, ForceMode.Acceleration);
            ApplyAngularAcceleration(grounded ? GroundAlignment(normal) - normal * Vector3.Dot(m_body.angularVelocity, normal) * response
                : -m_body.angularVelocity * response, settings);
        }
    }
}
