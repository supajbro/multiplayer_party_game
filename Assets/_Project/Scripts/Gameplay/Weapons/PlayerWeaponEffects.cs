using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Pooled, client-side presentation for server-resolved weapon shots.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerWeaponEffects : MonoBehaviour
    {
        private const int InitialProjectilePool = 16;
        private const int InitialEffectPool = 8;

        [Header("Surface Impact Prefabs")]
        [SerializeField] private GameObject m_terrainImpactPrefab;
        [SerializeField] private GameObject m_wallImpactPrefab;
        [SerializeField] private GameObject m_metalImpactPrefab;
        [SerializeField] private GameObject m_enemyImpactPrefab;
        [SerializeField, Min(0.05f)] private float m_effectLifetime = 1.5f;
        [SerializeField, Min(0f), Tooltip("Merge nearby shotgun environment impacts with similar normals. Damage and pellet flight are unchanged.")]
        private float m_shotgunImpactSpacing = .4f;
        [SerializeField, Range(.1f, 1f)] private float m_shotgunImpactScale = .65f;

        [Header("Camera Feedback")]
        [SerializeField] private Camera m_ownerCamera;
        [SerializeField, Min(1f)] private float m_shakeFrequency = 34f;
        [SerializeField, Min(1f)] private float m_shakeRecovery = 14f;

        private readonly Dictionary<GameObject, Queue<GameObject>> m_pools = new();
        private readonly Dictionary<GameObject, GameObject> m_instancePrefabs = new();
        private readonly HashSet<GameObject> m_invalidProjectilePrefabs = new();
        private readonly HashSet<GameObject> m_active = new();
        private Vector3 m_cameraBasePosition;
        private float m_shakeAmplitude;
        private float m_shakeSeed;

        private void Awake()
        {
            m_ownerCamera ??= GetComponentInChildren<Camera>(true);
            if (m_ownerCamera != null) m_cameraBasePosition = m_ownerCamera.transform.localPosition;
        }

        private void LateUpdate()
        {
            if (m_ownerCamera == null) return;
            m_shakeAmplitude = Mathf.MoveTowards(m_shakeAmplitude, 0f, m_shakeRecovery * Time.deltaTime);
            float time = (Time.time + m_shakeSeed) * m_shakeFrequency;
            Vector3 shake = new(
                (Mathf.PerlinNoise(time, 0.13f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0.37f, time) - 0.5f) * 2f,
                0f);
            m_ownerCamera.transform.localPosition = m_cameraBasePosition + shake * m_shakeAmplitude;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            foreach (GameObject instance in new List<GameObject>(m_active)) Return(instance);
            if (m_ownerCamera != null) m_ownerCamera.transform.localPosition = m_cameraBasePosition;
            m_shakeAmplitude = 0f;
        }

        private void OnDestroy()
        {
            // Active effects are detached so moving the shooter cannot drag the hit or tracer.
            foreach (GameObject instance in m_instancePrefabs.Keys)
                if (instance != null)
                {
                    if (Application.isPlaying) Destroy(instance);
                    else DestroyImmediate(instance);
                }
        }

        public void PlayShot(WeaponDefinition weapon, Vector3 muzzle, Vector3[] ends,
            Vector3[] normals, byte[] surfaces, bool applyCameraShake)
        {
            if (weapon == null || ends == null) return;
            if (weapon.Type == PlayerWeaponType.GnomeRailgun)
            {
                for (int i=0;i<ends.Length;i++) PlayImpact(weapon, ends, normals, surfaces, i);
                if (applyCameraShake) m_shakeAmplitude = Mathf.Max(m_shakeAmplitude,weapon.CameraShake);
                return;
            }
            SpawnTimedEffect(weapon.MuzzleFlashPrefab, muzzle,
                ends.Length > 0 ? ends[0] - muzzle : transform.forward, Vector3.one);
            SpawnTimedEffect(weapon.ShellEjectionPrefab, muzzle, transform.right, Vector3.one);

            if (applyCameraShake && weapon.CameraShake > 0f)
            {
                m_shakeAmplitude = Mathf.Max(m_shakeAmplitude, weapon.CameraShake);
                m_shakeSeed = Random.value * 100f;
            }

            bool[] visibleImpacts = SelectVisibleImpacts(weapon, ends, normals, surfaces);
            for (int index = 0; index < ends.Length; index++)
            {
                int capturedIndex = index;
                WeaponProjectileVisual projectile = GetProjectile(weapon.BulletPrefab);
                if (projectile == null)
                {
                    if (visibleImpacts[capturedIndex]) PlayImpact(weapon, ends, normals, surfaces, capturedIndex);
                    continue;
                }
                projectile.Launch(muzzle, ends[index], weapon, completed =>
                {
                    ReturnProjectile(completed);
                    if (visibleImpacts[capturedIndex]) PlayImpact(weapon, ends, normals, surfaces, capturedIndex);
                });
            }
        }

        private bool[] SelectVisibleImpacts(WeaponDefinition weapon, Vector3[] ends, Vector3[] normals, byte[] surfaces)
        {
            var visible = new bool[ends.Length];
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

        private WeaponProjectileVisual GetProjectile(GameObject prefab)
        {
            if (prefab == null) return null;
            if (prefab.GetComponent<WeaponProjectileVisual>() == null)
            {
                if (m_invalidProjectilePrefabs.Add(prefab))
                {
                    Debug.LogError(
                        $"{prefab.name} is assigned as a bullet but has no {nameof(WeaponProjectileVisual)}. " +
                        "Assign a projectile prefab instead of a weapon, character, building, or environment model.",
                        this);
                }
                return null;
            }
            GameObject instance = Get(prefab, InitialProjectilePool);
            WeaponProjectileVisual projectile = instance.GetComponent<WeaponProjectileVisual>();
            return projectile;
        }

        private void ReturnProjectile(WeaponProjectileVisual projectile) => Return(projectile.gameObject);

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
            GameObject instance = Get(prefab, InitialEffectPool);
            instance.transform.SetPositionAndRotation(position,
                forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity);
            instance.transform.localScale = Vector3.Scale(scale, prefab.transform.localScale);
            foreach (ParticleSystem particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.Play(false);
            }
            var timing = instance.GetComponent<WeaponEffectLifetime>();
            StartCoroutine(ReturnAfter(instance, timing != null ? timing.Lifetime : m_effectLifetime));
        }

        private System.Collections.IEnumerator ReturnAfter(GameObject instance, float delay)
        {
            yield return new WaitForSeconds(delay);
            Return(instance);
        }

        private GameObject Get(GameObject prefab, int warmCount)
        {
            if (!m_pools.TryGetValue(prefab, out Queue<GameObject> pool))
            {
                pool = new Queue<GameObject>(warmCount);
                m_pools.Add(prefab, pool);
                for (int i = 0; i < warmCount; i++) pool.Enqueue(Create(prefab));
            }
            GameObject instance = pool.Count > 0 ? pool.Dequeue() : Create(prefab);
            instance.transform.SetParent(null, true);
            m_active.Add(instance);
            instance.SetActive(true);
            return instance;
        }

        private GameObject Create(GameObject prefab)
        {
            GameObject instance = Instantiate(prefab, transform);
            instance.name = prefab.name + "_Pooled";
            instance.SetActive(false);
            m_instancePrefabs[instance] = prefab;
            return instance;
        }

        private void Return(GameObject instance)
        {
            if (instance == null || !m_active.Remove(instance) || !m_instancePrefabs.TryGetValue(instance, out GameObject prefab)) return;
            instance.SetActive(false);
            instance.transform.SetParent(transform, false);
            m_pools[prefab].Enqueue(instance);
        }
    }
}
