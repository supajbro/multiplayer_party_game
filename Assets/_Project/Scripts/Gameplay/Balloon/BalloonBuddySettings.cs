using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Balloon
{
    [CreateAssetMenu(menuName = "Couch Guys/Events/Balloon Buddy Settings")]
    public sealed class BalloonBuddySettings : ScriptableObject
    {
        [Header("Spawning (server only)")]
        public bool SpawningEnabled = true;
        [Tooltip("Random delay in seconds, including the first spawn after suburbs generation.")]
        public Vector2 SpawnIntervalSeconds = new Vector2(90f, 180f);
        [Min(1)] public int MaximumActive = 1;
        [Min(1f)] public float RetrySeconds = 5f;
        public NetworkObject CharacterPrefab;
        [Header("Outer boundary")]
        [Min(2f)] public float EdgeInset = 5f;
        [Min(.1f)] public float EdgeBandWidth = 12f;
        [Min(1)] public int PositionAttempts = 32;
        [Min(0f)] public float MinimumPlayerDistance = 15f;
        [Header("Character")]
        [Min(1f)] public float MaximumHealth = 50f;
        [Min(.1f)] public float DanceDuration = 4f;

        public float RollInterval() => Random.Range(
            Mathf.Max(1f, Mathf.Min(SpawnIntervalSeconds.x, SpawnIntervalSeconds.y)),
            Mathf.Max(1f, Mathf.Max(SpawnIntervalSeconds.x, SpawnIntervalSeconds.y)));
    }
}
