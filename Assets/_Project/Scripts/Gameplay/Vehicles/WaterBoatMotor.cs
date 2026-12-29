using UnityEngine;
using CouchGuys.Water;

namespace CouchGuys.Gameplay.Vehicles
{
    // TruckController owns seat arbitration and input. Only its server tick drives this body.
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBoatMotor : MonoBehaviour
    {
        [SerializeField] private OceanWaves m_oceanSurface;
        [SerializeField, Range(0, 20)] private float m_maxTilt = 11f;
        [SerializeField, Tooltip("Height of the waterline above the model origin, in metres.")]
        private float m_draft = .21f;
        [SerializeField, Min(0f)] private float m_lateralDrag = 4f;

        internal void Drive(Rigidbody body, TruckSettings settings, Vector2 input, float dt)
        {
            if (!m_oceanSurface) return;
            Vector3 position = body.position;
            float time = m_oceanSurface.WaveTime;
            float height = m_oceanSurface.Height(position, time) - m_draft;
            // Measure the slope across the hull. Keep propulsion horizontal
            // and preserve the heading driven by the jets.
            Quaternion heading = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
            Vector3 forward = heading * Vector3.forward;
            Vector3 right = heading * Vector3.right;
            float Tilt(Vector3 span)
            {
                float rise = m_oceanSurface.Height(position + span, time)
                           - m_oceanSurface.Height(position - span, time);
                float angle = Mathf.Atan2(rise, 2 * span.magnitude) * Mathf.Rad2Deg;
                return Mathf.Clamp(angle, -m_maxTilt, m_maxTilt);
            }
            body.rotation = heading * Quaternion.Euler(-Tilt(forward * 2.5f), 0, Tilt(right * 1.5f));
            if (!Mathf.Approximately(position.y, height))
            {
                position.y = height;
                body.position = position;
            }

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
