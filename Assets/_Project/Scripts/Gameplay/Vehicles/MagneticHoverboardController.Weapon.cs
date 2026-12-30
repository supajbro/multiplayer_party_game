using CouchGuys.Feedback;
using System.Collections;
using System.Collections.Generic;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Depot;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class MagneticHoverboardController
    {
        [Header("Forward weapon")]
        [SerializeField] private Transform m_weaponMuzzle;
        [SerializeField, Tooltip("Hand aura connection on the weapon while a player is mounted.")]
        private Transform m_weaponAuraTarget;
        [SerializeField] private Transform m_weaponYawPivot;
        [SerializeField] private Transform m_weaponPitchPivot;
        [SerializeField, Tooltip("Barrel forward axis in the imported muzzle's local space.")]
        private Vector3 m_weaponLocalForward = Vector3.up;
        [SerializeField, Tooltip("Minimum/maximum barrel elevation relative to the board, in degrees.")]
        private Vector2 m_weaponElevationLimits = new(-65f, 45f);
        private readonly SyncVar<Vector3> m_weaponLook = new(new SyncTypeSettings(.05f));
        private Quaternion m_weaponYawRest, m_weaponPitchRest;
        private bool m_weaponRestCaptured;
        private float m_nextBlastTime;
        private int m_blastSequence;
        private readonly Dictionary<int, LocalEffectPool.Item> m_blastVisuals = new();
        public MagneticHoverboardSettings WeaponSettings => DriverSettings;
        internal void ResetCaptureWeaponCooldown() => m_nextBlastTime = 0f;
        public bool CanShoot => !IsDestroyed && WeaponSettings != null && WeaponSettings.WeaponEnabled && m_weaponMuzzle != null;
        public Transform WeaponAuraTarget => CanShoot ? m_weaponAuraTarget : null;
        public Vector3 WeaponOrigin => m_weaponMuzzle != null ? m_weaponMuzzle.position : transform.position;
        public Vector3 WeaponDirection => m_weaponMuzzle != null && m_weaponYawPivot != null
            ? m_weaponMuzzle.TransformDirection(m_weaponLocalForward).normalized : transform.forward;

        private void ResetWeaponLook()
        {
            StopMinigun();
            m_lookSteering = false;
            m_weaponLook.Value = Vector3.zero;
            ApplyWeaponLook();
        }

        private void ApplyWeaponLook()
        {
            if (m_weaponYawPivot == null || m_weaponPitchPivot == null || m_weaponMuzzle == null) return;
            if (!m_weaponRestCaptured)
            {
                m_weaponYawRest = m_weaponYawPivot.localRotation;
                m_weaponPitchRest = m_weaponPitchPivot.localRotation;
                m_weaponRestCaptured = true;
            }
            m_weaponYawPivot.localRotation = m_weaponYawRest;
            m_weaponPitchPivot.localRotation = m_weaponPitchRest;
            Vector3 look = m_weaponLook.Value;
            if (look.sqrMagnitude < .001f) return;
            Vector3 up = transform.up;
            Vector3 horizontal = Vector3.ProjectOnPlane(look, up).normalized;
            if (horizontal.sqrMagnitude < .001f) return;
            Vector3 neutral = m_weaponMuzzle.TransformDirection(m_weaponLocalForward).normalized;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(neutral, up), horizontal, up);
            m_weaponYawPivot.rotation = Quaternion.AngleAxis(yaw, up) * m_weaponYawPivot.rotation;
            float elevation = Mathf.Atan2(Vector3.Dot(look, up), Vector3.ProjectOnPlane(look, up).magnitude) * Mathf.Rad2Deg;
            elevation = Mathf.Clamp(elevation, m_weaponElevationLimits.x, m_weaponElevationLimits.y);
            Vector3 target = Quaternion.AngleAxis(-elevation, Vector3.Cross(up, horizontal).normalized) * horizontal;
            Vector3 right = Vector3.Cross(up, horizontal).normalized;
            float pitch = Vector3.SignedAngle(m_weaponMuzzle.TransformDirection(m_weaponLocalForward), target, right);
            m_weaponPitchPivot.rotation = Quaternion.AngleAxis(pitch, right) * m_weaponPitchPivot.rotation;
        }

        private bool IgnoreWeaponCollider(Collider collider, NetworkObject shooter) =>
            collider == null || collider.transform.IsChildOf(transform) ||
            (TryGetComponent(out HoverboardRaider raider) && !raider.IsCaptured && raider.Owns(collider)) ||
            (shooter != null && collider.transform.IsChildOf(shooter.transform)) ||
            !PedestrianController.IsBulletHit(collider);

        private bool SweepBlast(Vector3 origin, Vector3 direction, float distance, NetworkObject shooter, out RaycastHit nearest)
        {
            nearest = default;
            float closest = float.PositiveInfinity;
            foreach (var hit in m_queries.SphereCast(origin, Mathf.Max(.01f, WeaponSettings.BlastProjectileRadius),
                direction, distance, WeaponSettings.BlastHitMask, QueryTriggerInteraction.Collide))
            {
                if (IgnoreWeaponCollider(hit.collider, shooter) || hit.distance >= closest) continue;
                closest = hit.distance;
                nearest = hit;
            }
            return closest < float.PositiveInfinity;
        }

        public Vector3 WeaponAimPoint
        {
            get
            {
                if (HasPlayerDriver && WeaponSettings.Minigun != null)
                {
                    float range = WeaponSettings.Minigun.Range;
                    return TraceBullet(WeaponDirection, range, out var bulletHit)
                        ? bulletHit.point : WeaponOrigin + WeaponDirection * range;
                }
                return SweepBlast(WeaponOrigin, WeaponDirection, WeaponSettings.BlastRange, Driver, out var hit)
                    ? hit.point : WeaponOrigin + WeaponDirection * WeaponSettings.BlastRange;
            }
        }

        // The explosive weapon belongs exclusively to uncaptured raider crews.
        [Server]
        public bool TryShootServer(NetworkObject source)
        {
            if (!IsServerInitialized || !IsSpawned || !m_ready || !CanShoot || source == null || source != Driver ||
                Time.time < m_nextBlastTime || CouchGuys.Networking.GameplaySessionController.IsServerGameOver) return false;
            bool enemyDriver = TryGetComponent(out HoverboardRaider squad) && squad.Target != null &&
                squad.Target.IsEnemyTargetable && !DepotSafeZone.Contains(squad.Target.transform.position) &&
                !DepotSafeZone.Intersects(WeaponOrigin, squad.Target.AimPoint) &&
                source.TryGetComponent(out ThiefNavigator navigator) && navigator.CombatSquad == squad &&
                navigator.IsRidingHoverboard && source.TryGetComponent(out ThiefHealth thief) && thief.IsAlive;
            if (!enemyDriver || squad.IsCaptured) return false;
            m_nextBlastTime = Time.time + Mathf.Max(.05f, WeaponSettings.BlastCooldown);
            ApplyWeaponLook();
            int id = ++m_blastSequence;
            Vector3 direction = WeaponDirection;
            int clipCount = WeaponSettings.ShotClips != null ? WeaponSettings.ShotClips.Length : 0;
            if (clipCount > 0) ShotSoundObserversRpc(WeaponOrigin, Random.Range(0, clipCount));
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

        [Server]
        internal void SetCombatWeaponAimServer(NetworkObject source, Vector3 direction)
        {
            if (source == null || source != Driver || !TryGetComponent<HoverboardRaider>(out _) ||
                !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z) || direction.sqrMagnitude < .001f) return;
            m_weaponLook.Value = direction.normalized;
            ApplyWeaponLook();
        }

        private IEnumerator FlyBlastServer(int id, Vector3 position, Vector3 direction, NetworkObject shooter)
        {
            float remaining = Mathf.Max(1f, WeaponSettings.BlastRange);
            var wait = new WaitForFixedUpdate();
            while (IsServerInitialized && remaining > 0f)
            {
                foreach (Collider collider in m_queries.OverlapSphere(position, Mathf.Max(.01f, WeaponSettings.BlastProjectileRadius),
                    WeaponSettings.BlastHitMask, QueryTriggerInteraction.Collide))
                    if (!IgnoreWeaponCollider(collider, shooter))
                    { DetonateBlastServer(id, position, shooter); yield break; }
                float step = Mathf.Min(remaining, Mathf.Max(1f, WeaponSettings.BlastSpeed) * Time.fixedDeltaTime);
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
            BlastImpactObserversRpc(id, position);
            StartCoroutine(ExpandBlastServer(position, shooter));
        }

        private float BlastLifetime => Mathf.Max(.05f, WeaponSettings.BlastVisualDuration);

        private float BlastRadiusAtTime(float elapsed)
        {
            float growth = Mathf.Clamp(WeaponSettings.BlastGrowthDuration, .05f, BlastLifetime);
            return Mathf.Lerp(Mathf.Min(Mathf.Max(.01f, WeaponSettings.BlastProjectileRadius), Mathf.Max(.1f, WeaponSettings.BlastRadius)),
                Mathf.Max(.1f, WeaponSettings.BlastRadius), Mathf.SmoothStep(0f, 1f, elapsed / growth));
        }

        private IEnumerator ExpandBlastServer(Vector3 position, NetworkObject shooter)
        {
            // Deduplicate across colliders AND across the entire lifetime of this explosion.
            var damaged = new HashSet<Component>();
            var targets = new Dictionary<Component, Vector3>();
            float started = Time.time;
            var wait = new WaitForFixedUpdate();
            while (IsServerInitialized)
            {
                float elapsed = Time.time - started;
                DamageBlastTargets(position, BlastRadiusAtTime(Mathf.Min(elapsed, BlastLifetime)), shooter, damaged, targets);
                if (elapsed >= BlastLifetime) yield break;
                yield return wait;
            }
        }

        private void DamageBlastTargets(Vector3 position, float radius, NetworkObject shooter, HashSet<Component> damaged,
            Dictionary<Component, Vector3> targets)
        {
            targets.Clear();
            foreach (Collider collider in m_queries.OverlapSphere(position, radius,
                WeaponSettings.BlastHitMask, QueryTriggerInteraction.Collide))
            {
                if (IgnoreWeaponCollider(collider, shooter)) continue;
                Component target = RocketProjectile.FindDamageTarget(collider);
                if (target == null || target == this || damaged.Contains(target)) continue;
                Vector3 point = collider.ClosestPoint(position);
                bool blocked = false;
                Vector3 delta = point - position;
                foreach (var obstruction in m_queries.Raycast(position, delta.normalized, delta.magnitude,
                    WeaponSettings.BlastHitMask, QueryTriggerInteraction.Ignore))
                {
                    if (IgnoreWeaponCollider(obstruction.collider, shooter) ||
                        RocketProjectile.FindDamageTarget(obstruction.collider) == target) continue;
                    blocked = true; break;
                }
                if (!blocked) targets[target] = point;
            }
            var weapons = shooter != null ? shooter.GetComponent<PlayerWeaponController>() : null;
            PlayerHealth attacker = shooter != null ? shooter.GetComponent<PlayerHealth>() : null;
            foreach (var entry in targets)
            {
                if (entry.Key == null) continue;
                damaged.Add(entry.Key);
                float damage = Mathf.Max(0f, WeaponSettings.BlastDamage);
                Vector3 direction = (entry.Key.transform.position - position).normalized;
                float force = Mathf.Max(0f, WeaponSettings.BlastKnockback), lift = Mathf.Max(0f, WeaponSettings.BlastUpwardForce);
                var sample = new PlayerWeaponController.DamageSample(entry.Key, entry.Value);
                switch (entry.Key)
                {
                    case CouchGuys.Gameplay.Weapons.YardBBQ bbq: bbq.Strike(); break;
                    case CouchGuys.Gameplay.Gnomes.GardenGnome gnome: gnome.ApplyDamageServer(damage, direction, attacker); break;
                    case CouchGuys.Gameplay.Gnomes.AngryGnome angryGnome: angryGnome.ApplyDamageServer(damage,direction); break;
                    case PlayerHealth player: player.ApplyExplosionDamageServer(damage, direction, force, lift); break;
                    case ThiefHealth thief: thief.ApplyExplosionDamageServer(damage, direction, force, lift, attacker); break;
                    case TrafficVehicleController car: car.ApplyBulletDamageServer(damage, shooter); break;
                    case TruckController truck: truck.ApplyBulletDamageServer(damage); break;
                    case MagneticHoverboardController board: board.ApplyBulletDamageServer(damage, attacker); break;
                    case PedestrianController pedestrian: pedestrian.ApplyBulletDamageServer(damage, shooter); break;
                    case JetpackFlyerController flyer: flyer.ApplyDamageServer(damage, direction * force + Vector3.up * lift); break;
                    case CouchGuys.Gameplay.Balloon.BalloonBuddy buddy: buddy.ApplyDamageServer(damage); break;
                    case DeliveryNPC npc: npc.ReactToAttackServer(direction, force, 1f); break;
                }
                sample.Report(weapons, PlayerWeaponType.RocketLauncher);
            }
        }

        [ObserversRpc]
        private void ShotSoundObserversRpc(Vector3 origin, int clipIndex)
        {
            if (WeaponSettings.ShotVoicePrefab == null || WeaponSettings.ShotClips == null ||
                clipIndex < 0 || clipIndex >= WeaponSettings.ShotClips.Length) return;
            AudioClip clip = WeaponSettings.ShotClips[clipIndex];
            if (clip == null) return;
            AudioSource voice = LocalEffectPool.RentAudio(WeaponSettings.ShotVoicePrefab, origin,
                clip.length / Mathf.Max(.01f, Mathf.Abs(WeaponSettings.ShotVoicePrefab.pitch)) + .1f);
            voice.PlayOneShot(clip, WeaponSettings.ShotVolume);
        }

        [ObserversRpc]
        private void LaunchBlastObserversRpc(int id, Vector3 origin, Vector3 direction)
        {
            if (WeaponSettings.BlastSpherePrefab == null) return;
            var visual = RentSphere(origin, Mathf.Max(.01f, WeaponSettings.BlastProjectileRadius));
            ReleaseProjectile(id);
            m_blastVisuals[id] = visual;
            StartCoroutine(MoveBlastVisual(id, visual, direction));
        }

        private LocalEffectPool.Item RentSphere(Vector3 position, float radius)
        {
            var item = LocalEffectPool.RentWorld(WeaponSettings.BlastSpherePrefab, position,
                Quaternion.identity, Vector3.one * (radius * 2f));
            item.BlastRenderers ??= item.Object.GetComponentsInChildren<Renderer>();
            item.BlastProperties ??= new MaterialPropertyBlock();
            foreach (var renderer in item.BlastRenderers) renderer.SetPropertyBlock(null);
            return item;
        }

        private void ReleaseProjectile(int id)
        {
            if (m_blastVisuals.Remove(id, out var item)) item.Release();
        }

        private IEnumerator MoveBlastVisual(int id, LocalEffectPool.Item visual, Vector3 direction)
        {
            float expires = Time.time + Mathf.Max(1f, WeaponSettings.BlastRange) / Mathf.Max(1f, WeaponSettings.BlastSpeed) + 2f;
            // Impact may immediately reuse this sphere. Never move a returned projectile.
            while (m_blastVisuals.TryGetValue(id, out var current) && current == visual)
            {
                if (Time.time >= expires || visual.Object == null)
                {
                    ReleaseProjectile(id);
                    yield break;
                }
                visual.Object.transform.position += direction * (Mathf.Max(1f, WeaponSettings.BlastSpeed) * Time.deltaTime);
                yield return null;
            }
        }

        [ObserversRpc]
        private void BlastImpactObserversRpc(int id, Vector3 position)
        {
            ReleaseProjectile(id);
            var smoke = WeaponSettings.BlastSmokePrefab;
            if (smoke != null)
            {
                LocalEffectPool.RentWorld(smoke, position, Quaternion.identity, smoke.transform.localScale)
                    .ReturnAfter(Mathf.Max(.1f, WeaponSettings.BlastSmokeLifetime));
            }
            if (WeaponSettings.BlastSpherePrefab == null) return;
            var item = RentSphere(position, BlastRadiusAtTime(0f));
            // The scene pool owns the fade so despawning the board cannot strand the effect.
            var fade = ExpandBlastVisual(item, BlastLifetime, BlastRadiusAtTime(0f),
                Mathf.Max(.1f, WeaponSettings.BlastRadius), Mathf.Clamp(WeaponSettings.BlastGrowthDuration, .05f, BlastLifetime));
            if (item.Owner != null) item.Owner.StartCoroutine(fade);
            else
            {
                item.ReturnAfter(BlastLifetime + .1f);
                StartCoroutine(fade);
            }
        }

        private static IEnumerator ExpandBlastVisual(LocalEffectPool.Item item, float duration,
            float startRadius, float radius, float growth)
        {
            float started = Time.time;
            var blast = item.Object;
            var properties = item.BlastProperties;
            while (blast != null)
            {
                float elapsed = Time.time - started;
                blast.transform.localScale = Vector3.one * (Mathf.Lerp(startRadius, radius, Mathf.SmoothStep(0f, 1f, elapsed / growth)) * 2f);
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(duration * .75f, duration, elapsed));
                foreach (Renderer renderer in item.BlastRenderers)
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetFloat("_Opacity", opacity);
                    renderer.SetPropertyBlock(properties);
                }
                if (elapsed >= duration) break;
                yield return null;
            }
            item.Release();
        }

        private void ClearBlastVisuals()
        {
            foreach (var visual in m_blastVisuals.Values) visual.Release();
            m_blastVisuals.Clear();
        }
    }
}
