using CouchGuys.Feedback;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Vehicles;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PicketFencePanel : MonoBehaviour
    {
        [SerializeField] private Transform m_visual;
        [SerializeField] private Transform m_fragments;
        [SerializeField, Min(0.1f)] private float m_playerBreakSpeed = 6.2f;
        [SerializeField, Min(0.1f)] private float m_couchBreakSpeed = 4f;
        [SerializeField, Min(0.1f)] private float m_sledBreakSpeed = .1f;
        [SerializeField, Min(0.1f)] private float m_truckBreakSpeed = 2.5f;
        [SerializeField, Range(0, 1)] private float m_truckSpeedRetention = .8f;
        [SerializeField, Min(0)] private float m_rebound = 3f;
        private NeighbourhoodSeedSynchroniser m_sync;
        private int m_index;
        private float m_wobbleStart = -1f;
        private float m_nextRequest;
        private Quaternion m_rest;
        public float Width => GetComponent<BoxCollider>().size.x;

        internal void Bind(NeighbourhoodSeedSynchroniser sync, int index)
        {
            m_sync = sync;
            m_index = index;
            m_rest = m_visual.localRotation;
            enabled = false;
        }

        internal float HitPlayer(float speed, Vector3 direction)
        {
            if (!gameObject.activeSelf) return 0f;
            if (speed >= m_playerBreakSpeed)
            {
                if (Time.time >= m_nextRequest)
                {
                    m_nextRequest = Time.time + .18f;
                    Break(direction, true);
                }
                return 0f;
            }
            if (speed < 1f || Time.time - m_wobbleStart < .45f) return 0f;
            Wobble();
            if (Application.isPlaying)
                InteractionAudioVoice.Play(InteractionCue.FenceBump, transform.position + Vector3.up * .65f);
            return m_rebound;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.contactCount == 0 || collision.rigidbody == null) return;
            bool vehicle = collision.rigidbody.TryGetComponent<TruckController>(out _) ||
                collision.rigidbody.TryGetComponent<MagneticHoverboardController>(out _) ||
                collision.rigidbody.TryGetComponent<Gameplay.Traffic.PoliceCar>(out var patrol) &&
                patrol.Vehicle.IsServerInitialized;
            float threshold = m_truckBreakSpeed;
            if (!vehicle)
            {
                if (!collision.rigidbody.TryGetComponent<CouchCarryController>(out var carry)) return;
                vehicle = carry.IsSled;
                threshold = carry.IsSled ? m_sledBreakSpeed : m_couchBreakSpeed;
            }
            Vector3 direction = Vector3.ProjectOnPlane(collision.GetContact(0).normal, Vector3.up);
            if (direction.sqrMagnitude < .25f) return;
            direction.Normalize();
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, direction));
            if (!TryBreakOnImpact(speed, direction, threshold)) return;
            // The solver treats the intact section as a wall. Restore only the lost
            // normal speed, even when a wide bumper hits two sections in one step.
            if (vehicle && !collision.rigidbody.isKinematic)
            {
                float remaining = Vector3.Dot(collision.rigidbody.linearVelocity, direction);
                collision.rigidbody.linearVelocity += direction * Mathf.Max(0, speed * m_truckSpeedRetention - remaining);
            }
        }

        internal bool HitTrolley(Vector3 velocity, Vector3 normal)
        {
            Vector3 direction = Vector3.ProjectOnPlane(-normal, Vector3.up);
            if (direction.sqrMagnitude < .25f) return false;
            direction.Normalize();
            return TryBreakOnImpact(Vector3.Dot(velocity, direction), direction, m_truckBreakSpeed);
        }

        private bool TryBreakOnImpact(float speed, Vector3 direction, float threshold)
        {
            if (speed < threshold)
            {
                if (speed > .5f) Wobble();
                return false;
            }
            Break(direction);
            return !gameObject.activeSelf;
        }

        private void Wobble()
        {
            m_wobbleStart = Time.time;
            enabled = true;
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - m_wobbleStart) / .38f);
            m_visual.localRotation = m_rest * Quaternion.Euler(9f * Mathf.Sin(t * 12f) * (1f - t), 0, 0);
            if (t >= 1f) enabled = false;
        }

        internal void Break(Vector3 direction, bool player = false)
        {
            if (!gameObject.activeSelf) return;
            int sign = Vector3.Dot(transform.forward, direction) >= 0 ? 1 : -1;
            if (m_sync != null && m_sync.IsClientInitialized && !m_sync.IsServerInitialized)
            {
                if (player) m_sync.RequestFenceBreak(m_index);
                return;
            }
            if (m_sync != null && m_sync.IsServerInitialized) m_sync.RecordFenceBreak(m_index, sign);
            Scatter(sign, true);
        }

        internal void Scatter(int sign, bool animate)
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            if (!animate) return;
            if (Application.isPlaying && (m_sync == null || !m_sync.IsServerInitialized || m_sync.IsClientInitialized))
                InteractionAudioVoice.Play(InteractionCue.FenceBreak, transform.position + Vector3.up * .65f);
            if (m_fragments == null) return;
            Transform debris = Instantiate(m_fragments, transform.position, transform.rotation, transform.parent);
            debris.localScale = transform.localScale;
            int i = 0;
            foreach (Rigidbody piece in debris.GetComponentsInChildren<Rigidbody>())
            {
                piece.linearVelocity = transform.forward * (sign * (2f + i % 3)) +
                    transform.right * (piece.transform.localPosition.x * 1.5f) + Vector3.up * (3f + i % 4);
                piece.angularVelocity = transform.right * (sign * (5f + i % 3)) +
                    transform.forward * (i % 2 == 0 ? 4f : -4f);
                i++;
            }
            if (Application.isPlaying) Destroy(debris.gameObject, 1.6f);
        }
    }
}
