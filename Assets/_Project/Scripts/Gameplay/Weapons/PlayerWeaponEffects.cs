using System.Collections.Generic;
using UnityEngine;
using CouchGuys.Feedback;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Pooled, client-side presentation for server-resolved weapon shots.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerWeaponEffects : MonoBehaviour
    {
        [Header("Surface Impact Prefabs")]
        [SerializeField] private GameObject m_terrainImpactPrefab;
        [SerializeField] private GameObject m_wallImpactPrefab;
        [SerializeField] private GameObject m_metalImpactPrefab;
        [SerializeField] private GameObject m_enemyImpactPrefab;
        [SerializeField, Min(0.05f)] private float m_effectLifetime = 1.5f;
        [SerializeField, Min(0f), Tooltip("Merge nearby shotgun environment impacts with similar normals. Damage and pellet flight are unchanged.")]
        private float m_shotgunImpactSpacing = .4f;
        [SerializeField, Range(.1f, 1f)] private float m_shotgunImpactScale = .65f;

        private readonly HashSet<GameObject> m_invalidProjectilePrefabs = new();
        private readonly HashSet<WeaponProjectileVisual> m_active = new();
        private bool[] m_visibleImpacts = System.Array.Empty<bool>();
        private CouchGuys.Feedback.PlayerGameFeel m_gameFeel;

        private void Awake()
        {
            m_gameFeel = GetComponent<CouchGuys.Feedback.PlayerGameFeel>();
        }

        private void OnDisable()
        {
            foreach (var projectile in m_active)
                if (projectile != null) projectile.Cancel();
            m_active.Clear();
        }

        internal void Finish(WeaponProjectileVisual projectile, WeaponDefinition weapon,
            Vector3[] ends, Vector3[] normals, byte[] surfaces, int index)
        {
            m_active.Remove(projectile);
            if (index >= 0) PlayImpact(weapon, ends, normals, surfaces, index);
        }

        public void PlayShot(WeaponDefinition weapon, Vector3 muzzle, Vector3[] ends,
            Vector3[] normals, byte[] surfaces, bool applyCameraShake)
        {
            if (weapon == null || ends == null) return;
            if (applyCameraShake) m_gameFeel?.WeaponShot(weapon);
            if (weapon.Type == PlayerWeaponType.GnomeRailgun)
            {
                for (int i=0;i<ends.Length;i++) PlayImpact(weapon, ends, normals, surfaces, i);
                return;
            }
            SpawnTimedEffect(weapon.MuzzleFlashPrefab, muzzle,
                ends.Length > 0 ? ends[0] - muzzle : transform.forward, Vector3.one);
            SpawnTimedEffect(weapon.ShellEjectionPrefab, muzzle, transform.right, Vector3.one);


            bool[] visibleImpacts = SelectVisibleImpacts(weapon, ends, normals, surfaces);
            var pool = ValidProjectile(weapon.BulletPrefab) ? LocalEffectPool.Current : null;
            for (int index = 0; index < ends.Length; index++)
            {
                WeaponProjectileVisual projectile = pool?.TakeProjectile(weapon.BulletPrefab);
                if (projectile == null)
                {
                    if (visibleImpacts[index]) PlayImpact(weapon, ends, normals, surfaces, index);
                    continue;
                }
                m_active.Add(projectile);
                projectile.Launch(this, muzzle, ends, normals, surfaces, weapon, index, visibleImpacts[index]);
            }
        }

        private bool[] SelectVisibleImpacts(WeaponDefinition weapon, Vector3[] ends, Vector3[] normals, byte[] surfaces)
        {
            // Launch copies the flag, so no in-flight pellet retains this scratch buffer.
            if (m_visibleImpacts.Length < ends.Length) m_visibleImpacts = new bool[ends.Length];
            var visible = m_visibleImpacts;
            for (int i = 0; i < ends.Length; i++)
            {
                visible[i] = true;
                if (weapon.Type != PlayerWeaponType.Shotgun || surfaces == null || i >= surfaces.Length ||
                    normals == null || i >= normals.Length || surfaces[i] == (byte)WeaponImpactSurface.Enemy ||
                    surfaces[i] == (byte)WeaponImpactSurface.None) continue;
                for (int j = 0; j < i; j++)
                {
                    if (visible[j] && surfaces[j] == surfaces[i] &&
                        Vector3.Dot(normals[j].normalized, normals[i].normalized) > .9f &&
                        (ends[j] - ends[i]).sqrMagnitude < m_shotgunImpactSpacing * m_shotgunImpactSpacing)
                    { visible[i] = false; break; }
                }
            }
            return visible;
        }

        private bool ValidProjectile(GameObject prefab)
        {
            if (prefab == null) return false;
            if (!prefab.TryGetComponent<WeaponProjectileVisual>(out _))
            {
                if (m_invalidProjectilePrefabs.Add(prefab))
                {
                    Debug.LogError(
                        $"{prefab.name} is assigned as a bullet but has no {nameof(WeaponProjectileVisual)}. " +
                        "Assign a projectile prefab instead of a weapon, character, building, or environment model.",
                        this);
                }
                return false;
            }
            return true;
        }

        private void PlayImpact(WeaponDefinition weapon, Vector3[] ends, Vector3[] normals,
            byte[] surfaces, int index)
        {
            if (surfaces == null || index >= surfaces.Length ||
                (WeaponImpactSurface)surfaces[index] == WeaponImpactSurface.None) return;
            GameObject prefab = GetImpactPrefab((WeaponImpactSurface)surfaces[index]);
            Vector3 normal = normals != null && index < normals.Length && normals[index].sqrMagnitude > 0.01f
                ? normals[index].normalized : Vector3.up;
            SpawnTimedEffect(prefab, ends[index] + normal * 0.015f, normal,
                Vector3.one * weapon.ImpactScale * (weapon.Type == PlayerWeaponType.Shotgun ? m_shotgunImpactScale : 1f));
        }

        public void PlayMeleeImpact(Vector3 point, Vector3 normal) =>
            SpawnTimedEffect(m_wallImpactPrefab, point, normal, Vector3.one * .7f);

        private GameObject GetImpactPrefab(WeaponImpactSurface surface) => surface switch
        {
            WeaponImpactSurface.Terrain => m_terrainImpactPrefab,
            WeaponImpactSurface.Metal => m_metalImpactPrefab,
            WeaponImpactSurface.Enemy => m_enemyImpactPrefab,
            _ => m_wallImpactPrefab
        };

        private void SpawnTimedEffect(GameObject prefab, Vector3 position, Vector3 forward, Vector3 scale)
        {
            if (prefab == null) return;
            LocalEffectPool.Current?.Play(prefab, position,
                forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity,
                scale, m_effectLifetime);
        }
    }
}
