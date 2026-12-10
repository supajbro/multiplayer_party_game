using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [CreateAssetMenu(menuName = "Couch Guys/Enemies/Hoverboard Raider Spawning")]
    public sealed class HoverboardRaiderSpawnSettings : ScriptableObject
    {
        public NetworkObject Prefab;
        [Min(0)] public int MaxSpawnsPerDelivery = 1;
        [Min(0)] public int MaxActiveBoards = 1;
        [Range(0, 1), Tooltip("Probability at each check, not the probability over the whole delivery.")]
        public float SpawnChance = .2f;
        [Min(0)] public float InitialSpawnDelay = 35f;
        [Min(.1f)] public float SpawnCheckInterval = 30f;
        [Min(10)] public float MinimumPlayerDistance = 30f;
        [Min(10)] public float MaximumPlayerDistance = 65f;
        public bool CanSpawn(int total, int active, float roll) => Prefab != null &&
            total < Mathf.Max(0, MaxSpawnsPerDelivery) && active < Mathf.Max(0, MaxActiveBoards) &&
            roll < Mathf.Clamp01(SpawnChance);
    }
}
