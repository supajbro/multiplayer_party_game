using UnityEngine;

namespace CouchGuys.Gameplay.Balloon
{
    // Small Resources entry; all configurable settings and prefabs stay in project folders.
    public sealed class BalloonBuddyEventAssets : ScriptableObject
    {
        public const string ResourcesPath = "BalloonBuddyEventAssets";
        public GameObject SpawnerPrefab;
    }
}
