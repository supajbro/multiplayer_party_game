using System.Collections;
using System.Collections.Generic;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class MagneticHoverboardController
    {
        [Header("Forward weapon")]
        [SerializeField] private Transform m_weaponMuzzle;
        [SerializeField, Tooltip("Hand aura connection on the weapon while a player is mounted.")]
        private Transform m_weaponAuraTarget;
        private float m_nextBlastTime;
        private int m_blastSequence;
        private readonly Dictionary<int, GameObject> m_blastVisuals = new();
        public bool CanShoot => !IsDestroyed && m_settings != null && m_settings.WeaponEnabled && m_weaponMuzzle != null;
        public Transform WeaponAuraTarget => CanShoot ? m_weaponAuraTarget : null;
        public Vector3 WeaponOrigin => m_weaponMuzzle != null ? m_weaponMuzzle.position : transform.position;

        private bool IgnoreWeaponCollider(Collider collider, NetworkObject shooter) =>
            collider == null || collider.transform.IsChildOf(transform) ||
            (shooter != null && collider.transform.IsChildOf(shooter.transform)) ||
            !PedestrianController.IsBulletHit(collider);

        private bool SweepBlast(Vector3 origin, Vector3 direction, float distance, NetworkObject shooter, out RaycastHit nearest)
        {
            nearest = default;
            float closest = float.PositiveInfinity;
            foreach (var hit in Physics.SphereCastAll(origin, Mathf.Max(.01f, m_settings.BlastProjectileRadius),
                direction, distance, m_settings.BlastHitMask, QueryTriggerInteraction.Collide))
            {
                if (IgnoreWeaponCollider(hit.collider, shooter) || hit.distance >= closest) continue;
                closest = hit.distance;
                nearest = hit;
            }
            return closest < float.PositiveInfinity;
        }

        // The reticle follows the gun's actual forward path, independent of camera orbit.
        public Vector3 WeaponAimPoint => SweepBlast(WeaponOrigin, transform.forward,
            Mathf.Max(1f, m_settings.BlastRange), Driver, out var hit)
                ? hit.point : WeaponOrigin + transform.forward * Mathf.Max(1f, m_settings.BlastRange);

        [Server]
        public bool TryShootServer(NetworkObject source)
        {
            if (!IsServerInitialized || !IsSpawned || !m_ready || !CanShoot || source == null || source != Driver ||
                Time.time < m_nextBlastTime || CouchGuys.Networking.GameplaySessionController.IsServerGameOver ||
                !source.TryGetComponent(out PlayerHealth health) || !health.IsAlive || health.IsKnockedDown) return false;
            m_nextBlastTime = Time.time + Mathf.Max(.05f, m_settings.BlastCooldown);
            int id = ++m_blastSequence;
            Vector3 direction = transform.forward.normalized;
            // Start behind the muzzle and sweep out so a muzzle poking through a wall cannot fire through it.
            Vector3 origin = transform.position + transform.up * Vector3.Dot(WeaponOrigin - transform.position, transform.up);
            Vector3 toMuzzle = WeaponOrigin - origin;
            if (toMuzzle.sqrMagnitude > .001f && SweepBlast(origin, toMuzzle.normalized, toMuzzle.magnitude, source, out var blocked))
            {
                DetonateBlastServer(id, blocked.point + blocked.normal * .02f, source);
                return true;
            }
            LaunchBlastObserversRpc(id, WeaponOrigin, direction);
            StartCoroutine(FlyBlastServer(id, WeaponOrigin, direction, source));
            return true;
        }

        private IEnumerator FlyBlastServer(int id, Vector3 position, Vector3 direction, NetworkObject shooter)
        {
            float remaining = Mathf.Max(1f, m_settings.BlastRange);
            var wait = new WaitForFixedUpdate();
            while (IsServerInitialized && remaining > 0f)
            {
                foreach (Collider collider in Physics.OverlapSphere(position, Mathf.Max(.01f, m_settings.BlastProjectileRadius),
                    m_settings.BlastHitMask, QueryTriggerInteraction.Collide))
                    if (!IgnoreWeaponCollider(collider, shooter))
                    { DetonateBlastServer(id, position, shooter); yield break; }
                float step = Mathf.Min(remaining, Mathf.Max(1f, m_settings.BlastSpeed) * Time.fixedDeltaTime);
                if (SweepBlast(position, direction, step, shooter, out var hit))
                { DetonateBlastServer(id, hit.point + hit.normal * .02f, shooter); yield break; }
                position += direction * step;
                remaining -= step;
                if (remaining > 0f) yield return wait;
            }
            if (IsServerInitialized) DetonateBlastServer(id, position, shooter);
        }

        [Server]
        private void DetonateBlastServer(int id, Vector3 position, NetworkObject shooter)
        {
            var targets = new Dictionary<Component, Vector3>();
            foreach (Collider collider in Physics.OverlapSphere(position, Mathf.Max(.1f, m_settings.BlastRadius),
                m_settings.BlastHitMask, QueryTriggerInteraction.Collide))
            {
                if (IgnoreWeaponCollider(collider, shooter)) continue;
                Component target = RocketProjectile.FindDamageTarget(collider);
                if (target == null || target == this) continue;
                Vector3 point = collider.ClosestPoint(position);
                bool blocked = false;
                Vector3 delta = point - position;
                foreach (var obstruction in Physics.RaycastAll(position, delta.normalized, delta.magnitude,
                    m_settings.BlastHitMask, QueryTriggerInteraction.Ignore))
                {
                    if (IgnoreWeaponCollider(obstruction.collider, shooter) ||
                        RocketProjectile.FindDamageTarget(obstruction.collider) == target) continue;
                    blocked = true; break;
                }
                if (!blocked) targets[target] = point;
            }
            PlayerHealth attacker = shooter != null ? shooter.GetComponent<PlayerHealth>() : null;
            foreach (var entry in targets)
            {
                if (entry.Key == null) continue;
                float damage = Mathf.Max(0f, m_settings.BlastDamage);
                Vector3 direction = (entry.Key.transform.position - position).normalized;
                float force = Mathf.Max(0f, m_settings.BlastKnockback), lift = Mathf.Max(0f, m_settings.BlastUpwardForce);
                switch (entry.Key)
                {
                    case CouchGuys.Gameplay.Gnomes.GardenGnome gnome: gnome.ApplyDamageServer(damage, direction, attacker); break;
                    case CouchGuys.Gameplay.Gnomes.AngryGnome angryGnome: angryGnome.ApplyDamageServer(damage,direction); break;
                    case PlayerHealth player: player.ApplyExplosionDamageServer(damage, direction, force, lift); break;
                    case ThiefHealth thief: thief.ApplyExplosionDamageServer(damage, direction, force, lift, attacker); break;
                    case TrafficVehicleController car: car.ApplyBulletDamageServer(damage); break;
                    case TruckController truck: truck.ApplyBulletDamageServer(damage); break;
                    case MagneticHoverboardController board: board.ApplyBulletDamageServer(damage); break;
                    case PedestrianController pedestrian: pedestrian.ApplyBulletDamageServer(damage); break;
                    case JetpackFlyerController flyer: flyer.ApplyDamageServer(damage, direction * force + Vector3.up * lift); break;
                    case CouchGuys.Gameplay.Balloon.BalloonBuddy buddy: buddy.ApplyDamageServer(damage); break;
                    case DeliveryNPC npc: npc.ReactToAttackServer(direction, force, 1f); break;
                }
            }
            BlastImpactObserversRpc(id, position);
        }

        [ObserversRpc]
        private void LaunchBlastObserversRpc(int id, Vector3 origin, Vector3 direction)
        {
            if (m_settings.BlastSpherePrefab == null) return;
            GameObject visual = Instantiate(m_settings.BlastSpherePrefab, origin, Quaternion.identity);
            visual.transform.localScale = Vector3.one * (Mathf.Max(.01f, m_settings.BlastProjectileRadius) * 2f);
            m_blastVisuals[id] = visual;
            StartCoroutine(MoveBlastVisual(id, visual, direction));
        }

        private IEnumerator MoveBlastVisual(int id, GameObject visual, Vector3 direction)
        {
            float expires = Time.time + Mathf.Max(1f, m_settings.BlastRange) / Mathf.Max(1f, m_settings.BlastSpeed) + 2f;
            while (visual != null && Time.time < expires)
            {
                visual.transform.position += direction * (Mathf.Max(1f, m_settings.BlastSpeed) * Time.deltaTime);
                yield return null;
            }
            if (visual != null) Destroy(visual);
            m_blastVisuals.Remove(id);
        }

        [ObserversRpc]
        private void BlastImpactObserversRpc(int id, Vector3 position)
        {
            if (m_blastVisuals.TryGetValue(id, out GameObject projectile) && projectile != null) Destroy(projectile);
            m_blastVisuals.Remove(id);
            if (m_settings.BlastSpherePrefab == null) return;
            GameObject blast = Instantiate(m_settings.BlastSpherePrefab, position, Quaternion.identity);
            blast.transform.localScale = Vector3.one * (Mathf.Max(.1f, m_settings.BlastRadius) * 2f);
            Destroy(blast, Mathf.Max(.05f, m_settings.BlastVisualDuration));
        }

        private void ClearBlastVisuals()
        {
            foreach (GameObject visual in m_blastVisuals.Values) if (visual != null) Destroy(visual);
            m_blastVisuals.Clear();
        }
    }
}
