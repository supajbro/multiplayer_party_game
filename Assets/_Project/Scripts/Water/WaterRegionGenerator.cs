using System;
using System.Collections.Generic;
using UnityEngine;
using CouchGuys.Gameplay.Delivery;

namespace CouchGuys.Water
{
    public sealed class WaterRegionGenerator : MonoBehaviour
    {
        [SerializeField] private OceanWaves m_ocean;
        public GameObject Landing, Summit;
        public GameObject[] Cottages, Villas, Skerries;
        private readonly List<GameObject> spawned = new();
        public bool Randomise = true;
        public int FixedSeed = 42;
        [Range(4,6)] public int EasyCount = 5;
        [Range(2,4)] public int MediumCount = 4;
        [Range(10,20)] public int SkerryCount = 16;
        public int? CurrentSeed { get; private set; }
        private readonly List<DeliveryDestination> destinations = new();
        public IReadOnlyList<DeliveryDestination> DeliveryDestinations => destinations;

        public int ChooseSeed() => Randomise ? Guid.NewGuid().GetHashCode() : FixedSeed;

        private void Start()
        {
            if (!FishNet.InstanceFinder.IsServerStarted && !FishNet.InstanceFinder.IsClientStarted)
                Generate(ChooseSeed());
        }

        public readonly struct Site
        {
            public readonly GameObject Asset;
            public readonly Vector3 Position;
            public readonly float Radius, Heading;
            public Site(GameObject asset, float angle, float distance, float radius)
            {
                Asset = asset;
                Heading = angle;
                Radius = radius;
                Position = Quaternion.Euler(0, angle, 0) * Vector3.forward * distance;
            }
        }

        public List<Site> Layout(int seed)
        {
            var rng = new System.Random(seed);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            var sites = new List<Site> { new Site(Landing, 0, 0, 16) };
            // Leave the view to the falls open from the landing and the flight path clear behind it.
            float bearing = Range(-20,20);
            void Ring(GameObject[] pool, int count, float near, float far, float radius, float offset)
            {
                int first = rng.Next(pool.Length);
                for (int i=0; i<count; i++)
                {
                    float angle = bearing + (i + offset + Range(-.09f,.09f)) * 360f/count;
                    sites.Add(new Site(pool[(first+i)%pool.Length], angle, Range(near,far) * OceanWaves.RegionScale, radius));
                }
            }
            Ring(Cottages, EasyCount, 204, 227, 19, .5f);
            Ring(Villas, MediumCount, 400, 505, 27, .5f);
            sites.Add(new Site(Summit, bearing, Range(720,815) * OceanWaves.RegionScale, 55));
            for (int i=0; i<SkerryCount; i++)
            {
                for (int attempt=0; attempt<80; attempt++)
                {
                    float angle = bearing + Range(12,348);
                    var s = new Site(Skerries[rng.Next(Skerries.Length)],angle,Range(252,657) * OceanWaves.RegionScale,9);
                    if (sites.Exists(other => Vector3.Distance(other.Position,s.Position) < other.Radius+s.Radius+26)) continue;
                    sites.Add(s);
                    break;
                }
            }
            return sites;
        }

        public void Generate(int seed)
        {
            if (CurrentSeed == seed) return;
            if (CurrentSeed.HasValue)
            {
                foreach (var child in spawned)
                {
                    if (!child) continue;
                    child.SetActive(false);
                    Destroy(child);
                }
            }
            spawned.Clear();
            destinations.Clear();
            var sites = Layout(seed);
            if (m_ocean) m_ocean.SetShelters(sites, transform.position);
            foreach (var site in sites)
            {
                var island = Instantiate(site.Asset, transform.position + site.Position,
                    Quaternion.Euler(0,site.Heading,0), transform);
                spawned.Add(island);
                if (island.TryGetComponent(out IslandDelivery delivery))
                    destinations.Add(delivery.Measure(transform.position));
            }
            CurrentSeed = seed;
        }
    }
}
