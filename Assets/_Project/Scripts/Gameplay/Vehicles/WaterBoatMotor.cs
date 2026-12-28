using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    // TruckController owns seat arbitration and input. Only its server tick drives this body.
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBoatMotor : MonoBehaviour
    {
        [SerializeField] private Transform m_oceanSurface;
        [SerializeField, Tooltip("Height of the waterline above the model origin, in metres.")]
        private float m_draft = .21f;
        [SerializeField, Min(0f)] private float m_lateralDrag = 4f;

        internal void Drive(Rigidbody body, TruckSettings settings, Vector2 input, float dt)
        {
            if (!m_oceanSurface) return;
            // Lagoon.shader animates colour only. Follow the actual plane, not the island origin.
            Vector3 position = body.position;
            float height = m_oceanSurface.position.y - m_draft;
            if (!Mathf.Approximately(position.y, height))
            {
                position.y = height;
                body.position = position;
            }

            Vector3 forward = body.rotation * Vector3.forward;
            Vector3 right = body.rotation * Vector3.right;
            float speed = Vector3.Dot(body.linearVelocity, forward);
            float drift = Vector3.Dot(body.linearVelocity, right);
            float target = input.y * (input.y < 0 ? settings.MaxReverseSpeed : settings.MaxForwardSpeed) / 3.6f;
            float acceleration = target == 0 ? settings.NaturalDeceleration :
                speed * target < 0 ? settings.BrakingForce :
                target < 0 ? settings.ReverseAcceleration : settings.Acceleration;
            speed = Mathf.MoveTowards(speed, target, acceleration * dt);
            body.linearVelocity = forward * speed + right * (drift * Mathf.Exp(-m_lateralDrag * dt));

            // Twin jets can pivot at rest, including when the bow is against a beach.
            float yaw = input.x * settings.SteeringSensitivity * Mathf.Deg2Rad;
            float blend = 1f - Mathf.Exp(-settings.SteeringResponseSpeed * dt);
            body.angularVelocity = Vector3.up * Mathf.Lerp(body.angularVelocity.y, yaw, blend);
        }
    }
}
