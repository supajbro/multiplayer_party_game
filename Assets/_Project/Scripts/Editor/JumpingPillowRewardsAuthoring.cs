using System;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Editor
{
    /// <summary>Explicit installation only; never rebuilds customized reward or UI assets.</summary>
    public static class JumpingPillowRewardsAuthoring
    {
        public const string OrbPath = "Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab";
        [MenuItem("Couch Guys/Powerups/Configure Pillow Speed Orb")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var orb = AssetDatabase.LoadAssetAtPath<SpeedBoostOrb>(OrbPath);
            if (orb == null) throw new InvalidOperationException("Saved speed orb prefab is missing.");
            var pillow = PrefabUtility.LoadPrefabContents(JumpingPillowAuthoring.PrefabPath);
            try
            {
                var rewards = pillow.GetComponent<JumpingPillowRewards>();
                if (rewards == null) rewards = pillow.AddComponent<JumpingPillowRewards>();
                var data = new SerializedObject(rewards);
                data.FindProperty("m_orbPrefab").objectReferenceValue = orb;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(pillow, JumpingPillowAuthoring.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pillow); }
            foreach (string path in new[] { "Assets/_Project/Settings/NetworkSpawnablePrefabs.asset", "Assets/DefaultPrefabObjects.asset" })
            {
                var registry = AssetDatabase.LoadAssetAtPath<SinglePrefabObjects>(path);
                if (registry == null) continue;
                var network = orb.GetComponent<NetworkObject>();
                bool found = false;
                for (int i = 0; i < registry.GetObjectCount(); i++) found |= registry.GetObject(true, i) == network;
                if (!found) { registry.AddObject(network); EditorUtility.SetDirty(registry); }
            }
            AssetDatabase.SaveAssets();
            Validate();
        }
        public static void Validate()
        {
            var orb = AssetDatabase.LoadAssetAtPath<SpeedBoostOrb>(OrbPath);
            var pillow = AssetDatabase.LoadAssetAtPath<JumpingPillowRewards>(JumpingPillowAuthoring.PrefabPath);
            if (orb == null || pillow == null || pillow.OrbPrefab != orb ||
                !orb.GetComponent<SphereCollider>().isTrigger || !orb.GetComponent<Rigidbody>().isKinematic)
                throw new InvalidOperationException("Speed orb trigger or pillow serialized reference is invalid.");
        }
    }
}
