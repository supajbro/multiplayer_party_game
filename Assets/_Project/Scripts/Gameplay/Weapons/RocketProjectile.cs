using CouchGuys.Gameplay.Depot;
using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Server-only swept projectile simulation; clients receive transforms and one VFX event.</summary>
    public sealed partial class RocketProjectile : NetworkBehaviour
    {
        private PhysicsQueryBuffer m_queries;
        [SerializeField] private ExplosionVfxSet m_explosionPrefab;
        [SerializeField] private AudioSource m_flightAudio;
        private PlayerHealth m_shooter;
        private ThiefHealth m_enemyShooter;
        private Transform m_ignoredShooterRoot;
        private PlayerWeaponController m_weaponOwner;
        private WeaponDefinition m_weapon;
        private LayerMask m_mask;
        private Vector3 m_velocity;
        private Vector3 m_launchOrigin;
        private float m_expiresAt;
        private bool m_firstStep = true;
        private bool m_exploded;
        private bool m_isEnemyProjectile;
        private readonly Dictionary<Component, (float distance, Vector3 point)> m_impacts = new();

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (m_flightAudio != null) m_flightAudio.Play();
        }

        public override void OnStopClient()
        {
            if (m_flightAudio != null) m_flightAudio.Stop();
            base.OnStopClient();
        }

        private void OnDisable()
        {
            if (m_flightAudio != null) m_flightAudio.Stop();
        }

        public void InitializeServer(PlayerWeaponController owner, PlayerHealth shooter,
            WeaponDefinition weapon, LayerMask mask)
        {
            m_isEnemyProjectile = false;
            m_weaponOwner = owner;
            m_shooter = shooter;
            m_ignoredShooterRoot = shooter != null ? shooter.transform : null;
            m_weapon = weapon;
            m_mask = mask;
            m_velocity = transform.forward * weapon.BulletSpeed;
            m_launchOrigin = shooter != null ? shooter.AimPoint : transform.position;
            m_expiresAt = Time.time + weapon.BulletLifetime;
        }

        public void InitializeEnemyServer(ThiefHealth shooter, WeaponDefinition weapon, LayerMask mask)
        {
            InitializeServer(null, null, weapon, mask);
            m_enemyShooter=shooter;
            m_isEnemyProjectile = true;
            m_ignoredShooterRoot = shooter.transform;
            m_launchOrigin = shooter.transform.position + Vector3.up * .9f;
        }

        private bool IsCollisionTarget(Collider collider) => collider != null &&
            collider.GetComponentInParent<RocketProjectile>() != this &&
            (m_ignoredShooterRoot == null || !collider.transform.IsChildOf(m_ignoredShooterRoot)) &&
            (m_shooter == null || collider.GetComponentInParent<PlayerHealth>() != m_shooter) &&
            PedestrianController.IsBulletHit(collider);

        private bool Sweep(Vector3 origin, Vector3 delta, out RaycastHit nearest)
        {
            nearest = default;
            float distance = delta.magnitude;
            if (distance < .00001f) return false;
            float closest = float.PositiveInfinity;
            // All hits avoids dropping a wall behind the owner's many colliders in a fixed buffer.
            foreach (RaycastHit hit in m_queries.SphereCast(origin, m_weapon.ProjectileCollisionRadius,
                         delta / distance, distance, m_mask, QueryTriggerInteraction.Collide))
            {
                if (!IsCollisionTarget(hit.collider) || hit.distance >= closest) continue;
                nearest = hit;
                closest = hit.distance;
            }
            return closest < float.PositiveInfinity;
        }

        private void FixedUpdate()
        {
            if (!IsServerInitialized || m_weapon == null || m_exploded) return;
            if (m_grill != null) { StepGrillnade(); return; }
            // The depot blocks hostile rockets, while players may fire their weapons normally.
            if (m_isEnemyProjectile && (DepotSafeZone.Contains(transform.position) || DepotSafeZone.Intersects(
                    transform.position, transform.position + m_velocity * Time.fixedDeltaTime) ||
                (m_firstStep && DepotSafeZone.Intersects(m_launchOrigin, transform.position))))
            {
                Despawn(NetworkObject);
                return;
            }
            if (m_firstStep)
            {
                m_firstStep = false;
                // Also sweep from the shooter to the launch point: never spawn through a nearby wall.
                if (Sweep(m_launchOrigin, transform.position - m_launchOrigin, out RaycastHit blocked))
                {
                    ExplodeServer(blocked.point, blocked.collider);
                    return;
                }
            }
            // Sphere casts do not report starting overlaps.
            foreach (Collider collider in m_queries.OverlapSphere(transform.position,
                         m_weapon.ProjectileCollisionRadius, m_mask, QueryTriggerInteraction.Collide))
            {
                if (!IsCollisionTarget(collider)) continue;
                ExplodeServer(transform.position, collider);
                return;
            }
            if (Time.time >= m_expiresAt)
            {
                ExplodeServer(transform.position, null);
                return;
            }
            Vector3 delta = m_velocity * Mathf.Min(Time.fixedDeltaTime, m_expiresAt - Time.time);
            if (Sweep(transform.position, delta, out RaycastHit hit))
            {
                ExplodeServer(hit.point, hit.collider);
                return;
            }
            transform.position += delta;
        }

        public static float DamageAtDistance(float maximum, float radius, float distance) =>
            radius > 0f ? Mathf.Max(0f, maximum) * Mathf.Clamp01(1f - Mathf.Max(0f, distance) / radius) : 0f;

        public static Component FindDamageTarget(Collider collider)
        {
            // Match the existing hitscan target priority, deduplicating compound hurtboxes by behaviour.
            if (collider == null) return null;
            Component target = collider.GetComponentInParent<DeliveryNPC>();
            if (target == null) target = collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.GardenGnome>();
            if (target == null) target = collider.GetComponentInParent<CouchGuys.Gameplay.Gnomes.AngryGnome>();
            if (target == null) target = collider.GetComponentInParent<PedestrianController>();
            if (target == null) target = collider.GetComponentInParent<PlayerHealth>();
            if (target == null) target = collider.GetComponentInParent<CouchGuys.Gameplay.Balloon.BalloonBuddy>();
            if (target == null) target = collider.GetComponentInParent<ThiefHealth>();
            if (target == null) target = collider.GetComponentInParent<JetpackFlyerController>();
            if (target == null) target = collider.GetComponentInParent<TruckController>();
            if (target == null) target = collider.GetComponentInParent<MagneticHoverboardController>();
            if (target == null) target = collider.GetComponentInParent<TrafficVehicleController>();
            if (target == null) target = collider.GetComponent<YardBBQ>();
            return target;
        }

        [Server]
        private void ExplodeServer(Vector3 position, Collider directCollider)
        {
            if (m_exploded) return;
            m_exploded = true; // Set before any damage callback can trigger death/drop/despawn behaviour.
            Component direct = FindDamageTarget(directCollider);
            m_impacts.Clear();
            foreach (Collider collider in m_queries.OverlapSphere(position, m_weapon.ExplosionRadius,
                         m_mask, QueryTriggerInteraction.Collide))
            {
                if (m_grill != null) LaunchCouch(collider, position);
                Component target = FindDamageTarget(collider);
                if (target == null) continue;
                Vector3 point = collider.ClosestPoint(position);
                float distance = Vector3.Distance(position, point);
                if (!m_impacts.TryGetValue(target, out var previous) || distance < previous.distance)
                    m_impacts[target] = (distance, point);
            }
            if (direct != null) m_impacts[direct] = (0f, directCollider.ClosestPoint(position));
            foreach (var entry in m_impacts)
            {
                if (entry.Key == null || (m_isEnemyProjectile && DepotSafeZone.Intersects(position, entry.Key.transform.position))) continue;
                float damage = DamageAtDistance(m_weapon.ExplosionDamage, m_weapon.ExplosionRadius, entry.Value.distance);
                if (entry.Key == direct) damage += m_weapon.DamagePerPellet;
                if (damage <= 0f) continue;
                Vector3 direction = Vector3.ProjectOnPlane(entry.Key.transform.position - position, Vector3.up);
                if (direction.sqrMagnitude < .001f) direction = Vector3.ProjectOnPlane(m_velocity, Vector3.up);
                if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
                direction.Normalize();
                float strength = Mathf.Lerp(.35f, 1f, Mathf.Clamp01(1f - entry.Value.distance / m_weapon.ExplosionRadius));
                float force = m_weapon.Knockback * strength;
                float lift = m_weapon.ExplosionUpwardForce * strength;
                var sample = new PlayerWeaponController.DamageSample(entry.Key, entry.Value.point);
                switch (entry.Key)
                {
                    case CouchGuys.Gameplay.Weapons.YardBBQ bbq: bbq.Strike(); break;
                    case CouchGuys.Gameplay.Gnomes.GardenGnome gnome: gnome.ApplyDamageServer(damage, direction, (Component)m_shooter??m_enemyShooter); break;
                    case CouchGuys.Gameplay.Gnomes.AngryGnome angryGnome: angryGnome.ApplyDamageServer(damage,direction); break;
                    case DeliveryNPC dispatcher: dispatcher.ReactToAttackServer(direction, force, strength); break;
                    case PlayerHealth player: player.ApplyExplosionDamageServer(damage, direction, force, lift); break;
                    case ThiefHealth thief:
                        thief.ApplyExplosionDamageServer(damage, direction, force, lift, m_shooter);
                        m_weaponOwner?.ConfirmRocketHitServer(!thief.IsAlive);
                        break;
                    case CouchGuys.Gameplay.Balloon.BalloonBuddy balloonBuddy: balloonBuddy.ApplyDamageServer(damage); break;
                    case JetpackFlyerController flyer: flyer.ApplyDamageServer(damage, direction * force + Vector3.up * lift); break;
                    case PedestrianController pedestrian: pedestrian.ApplyBulletDamageServer(damage, (Component)m_shooter ?? m_enemyShooter); break;
                    case TruckController truck: truck.ApplyBulletDamageServer(damage); break;
                    case MagneticHoverboardController board: board.ApplyBulletDamageServer(damage, m_shooter); break;
                    case TrafficVehicleController traffic: traffic.ApplyBulletDamageServer(damage, (Component)m_shooter ?? m_enemyShooter); break;
                }
                sample.Report(m_weaponOwner, m_weapon.Type);
            }
            PlayExplosionObserversRpc(position, m_weapon.ExplosionRadius,
                m_explosionPrefab != null ? m_explosionPrefab.ChooseIndex() : -1);
            Despawn(NetworkObject);
        }

        [ObserversRpc(RunLocally = true)]
        private void PlayExplosionObserversRpc(Vector3 position, float radius, int effectIndex)
        {
            CouchGuys.Integrations.CaptureAndPromoteEvents.Report(m_grill != null ? "Grillnade" : "Rocket explosion", "Explosion");
            if (NetworkManager.IsClientStarted)
            {
                CouchGuys.Feedback.PlayerGameFeel.Explosion(position, radius);
                WeaponAudioEmitter.PlayRocketExplosion(position);
                if (m_grill != null) m_grill.Scatter(position);
            }
            if (NetworkManager.IsClientStarted && m_explosionPrefab != null)
                m_explosionPrefab.Play(effectIndex, position, radius);
        }
    }
}
