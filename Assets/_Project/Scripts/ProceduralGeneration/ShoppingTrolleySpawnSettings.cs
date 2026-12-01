using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [CreateAssetMenu(menuName = "Couch Guys/Environment/Shopping Trolley Spawn Settings")]
    public sealed class ShoppingTrolleySpawnSettings : ScriptableObject
    {
        [SerializeField] private GameObject m_prefab;
        [Tooltip("Maximum number placed once when the session's suburbs finishes generating. Zero disables spawning.")]
        [SerializeField, Range(0, 250)] private int m_spawnCount = 12;
        [SerializeField, Min(0f)] private float m_houseClearance = 3f;
        [SerializeField, Min(0f)] private float m_fountainClearance = 5f;
        [SerializeField, Min(0f)] private float m_jumpingPillowClearance = 4f;
        [Tooltip("Extra clearance beyond the road and its sidewalk; includes the entire trolley footprint.")]
        [SerializeField, Min(0f)] private float m_roadClearance = 1f;
        [SerializeField, Min(0f)] private float m_trolleySpacing = 3f;
        [SerializeField, Range(16, 4096)] private int m_attemptsPerTrolley = 400;
        [Tooltip("Reject steep sites rather than leaving the trolley hovering above the terrain.")]
        [SerializeField, Range(0.01f, 0.25f)] private float m_maximumGroundVariation = .08f;

        public GameObject Prefab => m_prefab;
        public int SpawnCount => Mathf.Clamp(m_spawnCount, 0, 250);
        public float HouseClearance => Mathf.Max(0f, m_houseClearance);
        public float FountainClearance => Mathf.Max(0f, m_fountainClearance);
        public float JumpingPillowClearance => Mathf.Max(0f, m_jumpingPillowClearance);
        public float RoadClearance => Mathf.Max(0f, m_roadClearance);
        public float TrolleySpacing => Mathf.Max(0f, m_trolleySpacing);
        public int AttemptsPerTrolley => Mathf.Clamp(m_attemptsPerTrolley, 16, 4096);
        public float MaximumGroundVariation => Mathf.Clamp(m_maximumGroundVariation, .01f, .25f);
    }
}
