using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Water
{
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class OceanWaves : MonoBehaviour
    {
        public const float RegionScale = 2f;
        [SerializeField, Min(0)] private float m_easySwell = .08f;
        [SerializeField, Min(0)] private float m_mediumSwell = 1.05f;
        [SerializeField, Min(0)] private float m_hardSwell = .9f;

        // XZ wave vector, angular speed and amplitude. Shorter crossing waves
        // enter with each colour band without changing phase at the boundaries.
        private static readonly Vector4[] Waves = {
            new(.09f, .13f, 1.1f, 1f),
            new(-.19f, .08f, 1.43f, .68f),
            new(.11f, .26f, 1.71f, .32f),
            new(.27f, -.12f, 1.78f, .52f),
            new(-.16f, -.34f, 2.08f, .26f)
        };
        private readonly Vector4[] shelters = new Vector4[32];
        private int shelterCount;
        private MaterialPropertyBlock properties;
        private MeshRenderer surface;

        public float WaveTime
        {
            get
            {
                var clock = FishNet.InstanceFinder.TimeManager;
                return clock && (FishNet.InstanceFinder.IsServerStarted || FishNet.InstanceFinder.IsClientStarted)
                    ? (float)((clock.Tick + clock.GetTickPercentAsDouble()) * clock.TickDelta)
                    : Time.time;
            }
        }

        public void SetShelters(List<WaterRegionGenerator.Site> sites, Vector3 origin)
        {
            shelterCount = Mathf.Min(sites.Count, shelters.Length);
            for (int i = 0; i < shelterCount; i++)
            {
                var centre = origin + sites[i].Position;
                shelters[i] = new Vector4(centre.x, centre.z, sites[i].Radius + 5f, 0);
            }
        }

        private void LateUpdate()
        {
            if (!surface) surface = GetComponent<MeshRenderer>();
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat("_WaveTime", WaveTime);
            properties.SetVector("_Swell", new Vector4(m_easySwell, m_mediumSwell, m_hardSwell, RegionScale));
            properties.SetVectorArray("_Waves", Waves);
            properties.SetVectorArray("_Shelters", shelters);
            properties.SetFloat("_ShelterCount", shelterCount);
            surface.SetPropertyBlock(properties);
        }

        // Match Lagoon.shader's vertex displacement in world space.
        public float Height(Vector3 point, float time)
        {
            var p = new Vector2(point.x, point.z);
            float range = p.magnitude / RegionScale;
            float medium = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(234, 305, range));
            float hard = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(535, 680, range));
            float shelter = 1;
            for (int i = 0; i < shelterCount; i++)
            {
                Vector4 s = shelters[i];
                float edge = Vector2.Distance(p, new Vector2(s.x, s.y)) - s.z;
                shelter = Mathf.Min(shelter, Mathf.SmoothStep(0, 1, edge / 32f));
            }
            float Wave(Vector4 w) => w.w * Mathf.Sin(p.x * w.x + p.y * w.y - time * w.z);
            float swell = Mathf.Lerp(m_mediumSwell, m_hardSwell, hard);
            // Introduce cross chop on the villa routes, reaching full strength offshore.
            float cross = medium * Mathf.Lerp(.32f, 1f, hard);
            float height = m_easySwell * Wave(Waves[0])
                + medium * swell * (Wave(Waves[1]) + Wave(Waves[2]))
                + cross * swell * (Wave(Waves[3]) + Wave(Waves[4]));
            return transform.position.y + height * shelter;
        }
    }
}
