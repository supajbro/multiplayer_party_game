using CouchGuys.Feedback;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class YardBBQ : MonoBehaviour
    {
        [SerializeField] private Transform m_parts;
        [SerializeField] private Transform[] m_sausages;
        [SerializeField] private Transform m_lid;
        private NeighbourhoodSeedSynchroniser m_sync;
        private int m_index;
        private bool m_dented;
        private float m_rattle;

        internal void Bind(NeighbourhoodSeedSynchroniser sync, int index)
        {
            m_sync = sync;
            m_index = index;
            enabled = false;
        }

        private void OnCollisionEnter(Collision collision)
        {
            var body = collision.rigidbody;
            if (!body || collision.contactCount == 0 ||
                !(body.GetComponentInParent<TruckController>() || body.GetComponentInParent<TrafficVehicleController>() ||
                  body.GetComponentInParent<MagneticHoverboardController>() || body.GetComponentInParent<FlameCouchController>())) return;
            Vector3 impact = Vector3.ProjectOnPlane(collision.relativeVelocity, Vector3.up);
            if (impact.sqrMagnitude < 1f) return;
            Strike();
            if (gameObject.activeSelf || body.isKinematic) return;
            // Restore forward motion lost when the solver treated the grill as a wall.
            Vector3 travel = -Vector3.ProjectOnPlane(collision.GetContact(0).normal, Vector3.up).normalized;
            float retained = Vector3.Dot(body.linearVelocity, travel);
            body.linearVelocity += travel * Mathf.Max(0, Mathf.Abs(Vector3.Dot(impact, travel)) * .8f - retained);
        }

        internal void Strike(bool punch = false)
        {
            if (!gameObject.activeSelf || !FishNet.InstanceFinder.IsServerStarted ||
                (m_sync && !m_sync.IsServerInitialized)) return;
            if (punch && !m_dented)
            {
                m_dented = true;
                Rattle();
                if (m_sync) m_sync.RattleGrillObserversRpc(m_index);
                return;
            }

            // Mark the prop spent before any pickup spawn can invoke game callbacks.
            if (m_sync) m_sync.RecordGrillBreak(m_index);
            Scatter(FishNet.InstanceFinder.IsClientStarted);
            int count = Random.Range(1, 3);
            for (int i = 0; i < count; i++)
            {
                Vector3 side = transform.right * (i - (count - 1) * .5f);
                WeaponPickup.SpawnServer(PlayerWeaponType.Grillnade,
                    transform.position + Vector3.up * .8f + side * .44f, transform.rotation,
                    Vector3.up * 4.2f + side * 1.3f, scene: gameObject.scene);
            }
        }

        internal void Rattle()
        {
            m_rattle = .32f;
            enabled = true;
        }

        private void Update()
        {
            m_rattle = Mathf.Max(0, m_rattle - Time.deltaTime);
            m_parts.localRotation = Quaternion.Euler(0, 0, m_rattle * 24 * Mathf.Sin(48 * m_rattle));
            if (m_rattle == 0) enabled = false;
        }

        internal void Scatter(bool animate)
        {
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            if (!animate) return;
            InteractionAudioVoice.Play(InteractionCue.GrillBreak, transform.position + Vector3.up * .8f);
            // Separate mesh pivots let the wheels, lid and food tumble independently.
            for (int i = m_parts.childCount - 1; i >= 0; i--)
            {
                Transform part = m_parts.GetChild(i);
                bool food = System.Array.IndexOf(m_sausages, part) >= 0;
                Vector3 outward = Vector3.ProjectOnPlane(part.position - transform.position, Vector3.up);
                if (outward.sqrMagnitude < .002f) outward = Quaternion.Euler(0, i * 137, 0) * Vector3.forward;
                float up = food ? Random.Range(7f, 10f) : part == m_lid ? 7f : Random.Range(2.3f, 4.6f);
                part.SetParent(transform.parent, true);
                part.gameObject.AddComponent<GrillnadeSausage>().Launch(
                    outward.normalized * Random.Range(1.2f, 2.8f) + Vector3.up * up, food ? 3f : 2.4f,
                    isLid: part == m_lid);
            }
        }
    }
}

