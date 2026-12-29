using System.Collections.Generic;
using UnityEngine;
using CouchGuys.Player;
using CouchGuys.Gameplay.Couch;
using FishNet.Object;

namespace CouchGuys.Gameplay.Weapons
{
    // Uses the existing swept projectile, observer FX, and compound-target damage path.
    public sealed partial class RocketProjectile
    {
        [SerializeField] private GrillnadeSettings m_grill;
        [SerializeField] private Transform m_grillLid, m_grillKey;
        private bool m_landed;
        private float m_flashStart = -1;
        private HashSet<CouchCarryController> m_launched;

        public void ThrowGrillnade(PlayerWeaponController owner, PlayerHealth shooter, Vector3 velocity)
        {
            InitializeServer(owner, shooter, WeaponDefinition.CreateGrillnade(m_grill), ~0);
            m_velocity = velocity;
            m_expiresAt = Time.time + 2 * velocity.y / m_grill.Gravity + 4;
            m_launched = new HashSet<CouchCarryController>();
        }

        private void StepGrillnade()
        {
            if (!m_landed)
            {
                float dt = Time.fixedDeltaTime;
                Vector3 gravity = Vector3.down * m_grill.Gravity;
                Vector3 step = (m_velocity + gravity * (.5f * dt)) * dt;
                if (Sweep(transform.position, step, out var hit))
                {
                    transform.position += step.normalized * Mathf.Max(0, hit.distance - .002f);
                    m_landed = true;
                    m_expiresAt = Time.time + m_grill.SecondsAfterLanding;
                    WarnGrillObserversRpc();
                }
                else
                {
                    transform.position += step;
                    m_velocity += gravity * dt;
                }
            }
            if (Time.time >= m_expiresAt) ExplodeServer(transform.position, null);
        }

        [ObserversRpc(BufferLast = true)]
        private void WarnGrillObserversRpc() => m_flashStart = Time.time;

        private void LateUpdate()
        {
            if (!m_grill || !IsClientInitialized) return;
            if (m_grillKey) m_grillKey.Rotate(Vector3.right, 520 * Time.deltaTime);
            if (m_grillLid && m_flashStart >= 0)
            {
                float t = Mathf.Clamp01((Time.time - m_flashStart) / Mathf.Max(.01f, m_grill.SecondsAfterLanding));
                m_grillLid.localPosition = Vector3.up * (.01f + .04f * t * Mathf.Abs(Mathf.Sin(t * t * 19)));
            }
        }

        private void LaunchCouch(Collider collider, Vector3 center)
        {
            var couch = collider.GetComponentInParent<CouchCarryController>();
            if (!couch || !m_launched.Add(couch)) return;
            Vector3 away = Vector3.ProjectOnPlane(couch.transform.position - center, Vector3.up);
            away = away.sqrMagnitude < .001f ? transform.forward : away.normalized;
            couch.TryBatLaunchServer(away * m_grill.CouchPush + Vector3.up * m_grill.CouchLift,
                Vector3.Cross(Vector3.up, away) * m_grill.CouchSpin);
        }
    }
}
