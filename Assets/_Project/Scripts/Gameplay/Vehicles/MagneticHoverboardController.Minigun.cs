using CouchGuys.Gameplay.Weapons;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class MagneticHoverboardController
    {
        private bool m_spinning;
        private float m_nextRound;
        private AudioSource m_spinVoice;
        private readonly RaycastHit[] m_roundHits = new RaycastHit[24];

        [Server]
        internal void SetMinigunTriggerServer(NetworkObject source, bool held)
        {
            if (source == null || source != Driver) return;
            if (!held || !CanRunMinigun()) { StopMinigun(); return; }
            if (m_spinning) return;
            m_spinning = true;
            m_nextRound = Time.time + Mathf.Max(.05f, WeaponSettings.SpinUpSeconds);
            SpinSoundObserversRpc(true);
        }

        private bool CanRunMinigun() =>
            IsSpawned && m_ready && CanShoot && WeaponSettings.Minigun?.BulletPrefab != null &&
            !GameplaySessionController.IsServerGameOver && Time.time - m_lastInput <= m_settings.InputTimeout &&
            Driver != null && Driver.IsSpawned && Driver.TryGetComponent(out PlayerHealth health) &&
            health.IsAlive && !health.IsKnockedDown && !health.HasReviveInteraction;

        private void StopMinigun()
        {
            if (!m_spinning) return;
            m_spinning = false;
            if (IsServerInitialized && IsSpawned) SpinSoundObserversRpc(false);
        }

        private void TickMinigunServer()
        {
            if (!CanRunMinigun()) { StopMinigun(); return; }
            if (Time.time < m_nextRound) return;
            if (!Driver.TryGetComponent(out PlayerWeaponController weapons)) { StopMinigun(); return; }
            WeaponDefinition gun = WeaponSettings.Minigun;
            // Preserve fractional tick time without sending a burst after a server hitch.
            float interval = Mathf.Max(Time.fixedDeltaTime, gun.FireInterval);
            m_nextRound = Mathf.Max(m_nextRound + interval, Time.time + Mathf.Min(interval, Time.fixedDeltaTime));
            ApplyWeaponLook();
            Vector2 offset = Random.insideUnitCircle * Mathf.Tan(Mathf.Clamp(gun.SpreadDegrees, 0f, 45f) * Mathf.Deg2Rad);
            Vector3 direction = Quaternion.LookRotation(WeaponDirection) * new Vector3(offset.x, offset.y, 1f).normalized;
            bool hit = TraceBullet(direction, gun.Range, out var contact);
            weapons.FireMinigunServer(this, WeaponOrigin, direction, hit ? contact : null);
        }

        private bool TraceBullet(Vector3 direction, float range, out RaycastHit hit)
        {
            Vector3 muzzle = WeaponOrigin;
            Vector3 start = transform.position + transform.up * Vector3.Dot(muzzle - transform.position, transform.up);
            Vector3 barrel = muzzle - start;
            // Also trace inside the barrel so poking the muzzle through cover never bypasses it.
            if (barrel.sqrMagnitude > .001f && TraceSegment(start, barrel.normalized, barrel.magnitude, out hit))
                return true;
            return TraceSegment(muzzle, direction, range, out hit);
        }

        private bool TraceSegment(Vector3 start, Vector3 direction, float range, out RaycastHit nearest)
        {
            var hits = m_roundHits;
            int count = Physics.RaycastNonAlloc(start, direction, hits, range, WeaponSettings.BlastHitMask,
                QueryTriggerInteraction.Collide);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(start, direction, range, WeaponSettings.BlastHitMask, QueryTriggerInteraction.Collide);
                count = hits.Length;
            }
            nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= distance || IgnoreWeaponCollider(hits[i].collider, Driver)) continue;
                nearest = hits[i];
                distance = nearest.distance;
            }
            return distance < float.PositiveInfinity;
        }

        [ObserversRpc]
        private void SpinSoundObserversRpc(bool start)
        {
            StopSpinSound();
            if (!start || WeaponSettings.SpinUpClip == null || WeaponSettings.ShotVoicePrefab == null) return;
            m_spinVoice = Instantiate(WeaponSettings.ShotVoicePrefab, WeaponOrigin, Quaternion.identity, m_weaponMuzzle);
            m_spinVoice.pitch = Mathf.Clamp(WeaponSettings.SpinUpClip.length / Mathf.Max(.05f, WeaponSettings.SpinUpSeconds), .2f, 3f);
            m_spinVoice.PlayOneShot(WeaponSettings.SpinUpClip, WeaponSettings.ShotVolume);
            Destroy(m_spinVoice.gameObject, WeaponSettings.SpinUpClip.length / m_spinVoice.pitch + .1f);
        }

        private void StopSpinSound()
        {
            if (m_spinVoice != null) Destroy(m_spinVoice.gameObject);
            m_spinVoice = null;
        }
    }
}
