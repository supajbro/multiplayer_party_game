using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [CreateAssetMenu(menuName = "Couch Guys/World/Sidewalk Settings")]
    public sealed class SuburbsSidewalkSettings : ScriptableObject
    {
        [Tooltip("Saved chunk hierarchy. Generation replaces only its mesh.")]
        public GameObject ChunkPrefab;
        [Tooltip("Modules use X=0..1 along the path and Z=0..1 from road to lawn. Y is metres above the sampled surface.")]
        public GameObject StraightPrefab;
        public GameObject WornPrefab;
        public GameObject UtilityPrefab;
        public GameObject CornerPrefab;
        public GameObject RampPrefab;
        [Min(0.5f)] public float SlabLength = 2f;
        [Min(10f)] public float ChunkSize = 60f;
        [Range(0f, 0.08f)] public float ToneVariation = 0.025f;
    }
}
