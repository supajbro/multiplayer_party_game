using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Local presentation only. Networked victims replicate the impact event.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class BloodBurst : MonoBehaviour
    {
        [System.Serializable]
        private struct Intensity
        {
            [Min(1), Tooltip("Number of droplets emitted per impact.")] public int Count;
            [Tooltip("Minimum (X) and maximum (Y) droplet lifetime in seconds.")] public Vector2 Lifetime;
            [Tooltip("Minimum (X) and maximum (Y) spray speed in metres per second.")] public Vector2 Speed;
            [Tooltip("Minimum (X) and maximum (Y) droplet size in metres.")] public Vector2 Size;
        }

        [SerializeField] private Intensity m_bullet = new()
        { Count = 24, Lifetime = new(0.24f, 0.55f), Speed = new(1.8f, 4.3f), Size = new(0.022f, 0.072f) };
        [SerializeField] private Intensity m_vehicle = new()
        { Count = 68, Lifetime = new(0.42f, 0.93f), Speed = new(2.4f, 6.6f), Size = new(0.035f, 0.12f) };

        [System.Serializable]
        private struct Layer
        {
            public ParticleSystem Particles;
            public Intensity Bullet;
            public Intensity Vehicle;
        }

        [SerializeField] private Layer[] m_layers;
        private static readonly Queue<BloodBurst> Pool = new();
        private static BloodVfxSettings s_settings;
        private ParticleSystem m_particles;
        private bool m_playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPool()
        {
            Pool.Clear();
            s_settings = null;
        }

        public static void Play(Vector3 position, Vector3 direction, bool vehicle)
        {
            s_settings ??= Resources.Load<BloodVfxSettings>("BloodVfxSettings");
            if (s_settings == null || s_settings.Prefab == null) return;
            BloodBurst effect = null;
            while (Pool.Count > 0 && effect == null) effect = Pool.Dequeue();
            if (effect == null) effect = Instantiate(s_settings.Prefab);
            effect.m_particles ??= effect.GetComponent<ParticleSystem>();
            effect.transform.SetPositionAndRotation(position,
                Quaternion.FromToRotation(Vector3.forward,
                    direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.up));
            effect.gameObject.SetActive(true);
            Configure(effect.m_particles, vehicle ? effect.m_vehicle : effect.m_bullet);
            foreach (var layer in effect.m_layers)
                if (layer.Particles != null)
                    Configure(layer.Particles, vehicle ? layer.Vehicle : layer.Bullet);

            effect.m_playing = true;
            effect.m_particles.Play(true);
        }

        private static void Configure(ParticleSystem particles, Intensity intensity)
        {
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(intensity.Lifetime.x, intensity.Lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(intensity.Speed.x, intensity.Speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(intensity.Size.x, intensity.Size.y);
            main.maxParticles = Mathf.Max(main.maxParticles, intensity.Count);
            var emission = particles.emission;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Clamp(intensity.Count, 1, short.MaxValue)));
        }

        private void OnParticleSystemStopped()
        {
            if (!m_playing) return;
            m_playing = false;
            gameObject.SetActive(false);
            if (Pool.Count < 32) Pool.Enqueue(this);
            else Destroy(gameObject);
        }
    }
}
