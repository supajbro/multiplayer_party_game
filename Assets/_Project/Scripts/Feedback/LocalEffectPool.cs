using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using UnityEngine;

namespace CouchGuys.Feedback
{
    // Scene-owned, presentation only. Never put a NetworkObject in this pool.
    public sealed class LocalEffectPool : MonoBehaviour
    {
        [SerializeField] private Transform m_inactive;
        [SerializeField] private EnemyBulletVisual m_tracer;
        [SerializeField, Min(1)] private int m_tracerLimit = 64;
        [SerializeField, Min(1)] private int m_weaponLimit = 32;
        [SerializeField, Min(1)] private int m_explosionLimit = 4;
        [SerializeField, Min(1)] private int m_debrisLimit = 12;
        [SerializeField, Min(1)] private int m_worldEffectLimit = 16;
        [SerializeField, Min(1)] private int m_oneShotLimit = 24;
        [SerializeField, Min(0)] private int m_voiceWarmCount = 12;
        [SerializeField, Min(0)] private int m_projectileWarmCount = 4;
        [SerializeField, Min(0)] private int m_effectWarmCount = 2;

        private static LocalEffectPool s_current;
        private static bool s_missing;
        private readonly Dictionary<GameObject, Stack<Item>> m_free = new();
        private readonly List<Item> m_timed = new();
        private bool m_warmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_current = null;
            s_missing = false;
        }

        private void OnDestroy()
        {
            if (s_current == this) s_current = null;
        }

        internal static LocalEffectPool Current
        {
            get
            {
                if (s_missing) return null;
                if (s_current == null)
                {
                    var settings = Resources.Load<LocalEffectSettings>("Feedback/LocalEffects");
                    if (settings == null || settings.PoolPrefab == null || settings.PoolPrefab.m_inactive == null)
                    {
                        s_missing = true;
                        Debug.LogError("Check Feedback/LocalEffects and the pool's inactive transform. Local effects disabled.");
                        return null;
                    }
                    s_current = Instantiate(settings.PoolPrefab);
                }
                return s_current;
            }
        }

        internal sealed class Item
        {
            internal readonly GameObject Object;
            internal readonly Stack<Item> Free;
            internal readonly ParticleSystem[] Particles;
            internal readonly Animator[] Animators;
            internal readonly WeaponEffectLifetime Timing;
            internal readonly WeaponProjectileVisual Projectile;
            internal readonly EnemyBulletVisual Tracer;
            internal readonly InteractionAudioVoice Voice;
            internal readonly int Limit;
            internal float Expires;
            internal LocalEffectPool Owner;
            internal Renderer[] BlastRenderers;
            internal MaterialPropertyBlock BlastProperties;

            internal void ReturnAfter(float lifetime)
            {
                if (Owner == null) Destroy(Object, lifetime);
                else Owner.Schedule(this, lifetime);
            }

            internal Item(GameObject instance, Stack<Item> free, int limit)
            {
                Object = instance;
                Free = free;
                Limit = limit;
                Particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                Animators = instance.GetComponentsInChildren<Animator>(true);
                Timing = instance.GetComponent<WeaponEffectLifetime>();
                Projectile = instance.GetComponent<WeaponProjectileVisual>();
                Tracer = instance.GetComponent<EnemyBulletVisual>();
                Voice = instance.GetComponent<InteractionAudioVoice>();
            }

            internal void Release()
            {
                if (Object == null || !Object.activeSelf) return;
                foreach (var ps in Particles)
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                Object.SetActive(false);
                if (Free != null && Free.Count < Limit) Free.Push(this);
                else Destroy(Object);
            }
        }

        private Stack<Item> Bucket(GameObject prefab)
        {
            if (!m_free.TryGetValue(prefab, out var free))
                m_free.Add(prefab, free = new Stack<Item>());
            return free;
        }

        private Item Create(GameObject prefab, Stack<Item> free, int limit)
        {
            // Suppress play-on-awake and OnEnable until the new transform is ready.
            var instance = Instantiate(prefab, m_inactive, false);
            instance.SetActive(false);
            instance.transform.SetParent(transform, false);
            return new Item(instance, free, limit) { Owner = this };
        }

        private Item Take(GameObject prefab, int limit)
        {
            var free = Bucket(prefab);
            while (free.Count > 0)
            {
                var item = free.Pop();
                if (item.Object != null) return item;
            }
            return Create(prefab, free, limit);
        }

        // Only retain idle copies. Concurrent effects can exceed the limit without
        // cutting off a visible effect or a playing sound.
        internal static Item RentWorld(GameObject prefab, Vector3 position, Quaternion rotation,
            Vector3 scale, UnityEngine.SceneManagement.Scene debrisScene = default)
        {
            var pool = Current;
            bool debris = debrisScene.IsValid();
            if (pool == null || (debris && pool.gameObject.scene != debrisScene))
            {
                var copy = Instantiate(prefab, position, rotation);
                if (debris) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy, debrisScene);
                copy.transform.localScale = scale;
                return new Item(copy, null, 0);
            }
            var item = pool.Take(prefab, debris ? pool.m_debrisLimit : pool.m_worldEffectLimit);
            item.Object.transform.SetPositionAndRotation(position, rotation);
            item.Object.transform.localScale = scale;
            item.Object.SetActive(true);
            return item;
        }

        internal static AudioSource RentAudio(AudioSource prefab, Vector3 position, float lifetime)
        {
            var pool = Current;
            if (pool == null)
            {
                var copy = Instantiate(prefab, position, Quaternion.identity);
                Destroy(copy.gameObject, lifetime);
                return copy;
            }
            var item = pool.Take(prefab.gameObject, pool.m_oneShotLimit);
            var source = item.Object.GetComponent<AudioSource>();
            source.transform.SetPositionAndRotation(position, Quaternion.identity);
            source.playOnAwake = prefab.playOnAwake;
            source.loop = prefab.loop;
            source.pitch = prefab.pitch;
            source.volume = prefab.volume;
            source.dopplerLevel = prefab.dopplerLevel;
            source.spatialBlend = prefab.spatialBlend;
            source.maxDistance = prefab.maxDistance;
            source.minDistance = prefab.minDistance;
            source.rolloffMode = prefab.rolloffMode;
            pool.Activate(item, lifetime);
            return source;
        }

        private void Warm(GameObject prefab, int count, int limit)
        {
            if (prefab == null) return;
            var free = Bucket(prefab);
            while (free.Count < Mathf.Min(count, limit)) free.Push(Create(prefab, free, limit));
        }

        internal void WarmOnce(WeaponDefinition[] weapons)
        {
            if (m_warmed) return;
            m_warmed = true;
            if (m_tracer != null) Warm(m_tracer.gameObject, m_tracerLimit, m_tracerLimit);
            var audio = InteractionAudioVoice.Settings;
            if (audio != null && audio.VoicePrefab != null)
                Warm(audio.VoicePrefab.gameObject, m_voiceWarmCount, audio.MaximumVoices);
            if (weapons == null) return;
            foreach (var weapon in weapons)
            {
                if (weapon == null) continue;
                if (weapon.BulletPrefab != null && weapon.BulletPrefab.TryGetComponent<WeaponProjectileVisual>(out _))
                    Warm(weapon.BulletPrefab, m_projectileWarmCount, m_weaponLimit);
                Warm(weapon.MuzzleFlashPrefab, m_effectWarmCount, m_weaponLimit);
                Warm(weapon.ShellEjectionPrefab, m_effectWarmCount, m_weaponLimit);
            }
        }

        internal Item TakeVoice(InteractionAudioSettings audio) => Take(audio.VoicePrefab.gameObject, audio.MaximumVoices);
        internal WeaponProjectileVisual TakeProjectile(GameObject prefab)
        {
            var item = Take(prefab, m_weaponLimit);
            item.Projectile.PoolItem = item;
            return item.Projectile;
        }

        internal void Trace(Vector3 origin, Vector3 end, float duration, float width, Color colour, float length = 0f)
        {
            if (m_tracer == null) return;
            var item = Take(m_tracer.gameObject, m_tracerLimit);
            item.Tracer.Initialise(origin, end, duration, width, colour, length);
            Activate(item, duration);
        }

        internal void Play(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale,
            float lifetime, bool explosion = false)
        {
            var item = Take(prefab, explosion ? m_explosionLimit : m_weaponLimit);
            item.Object.transform.SetPositionAndRotation(position, rotation);
            item.Object.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
            Activate(item, !explosion && item.Timing != null ? item.Timing.Lifetime : lifetime);
            foreach (var animator in item.Animators)
                if (animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                {
                    animator.Rebind();
                    animator.Update(0f);
                }
            foreach (var ps in item.Particles)
                if (ps.gameObject.activeInHierarchy && (!explosion || ps.main.playOnAwake))
                    ps.Play(false);
        }

        private void Activate(Item item, float lifetime)
        {
            item.Object.SetActive(true);
            Schedule(item, lifetime);
        }

        private void Schedule(Item item, float lifetime)
        {
            item.Expires = Time.time + Mathf.Max(.01f, lifetime);
            m_timed.Add(item);
        }

        private void LateUpdate()
        {
            for (int i = m_timed.Count - 1; i >= 0; i--)
            {
                var item = m_timed[i];
                if (Time.time < item.Expires) continue;
                m_timed[i] = m_timed[m_timed.Count - 1];
                m_timed.RemoveAt(m_timed.Count - 1);
                item.Release();
            }
        }
    }
}
