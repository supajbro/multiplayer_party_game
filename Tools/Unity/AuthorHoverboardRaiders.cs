using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using FishNet.Managing.Object;
using FishNet.Object;
using GameKit.Dependencies.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit, non-interactive authoring only. Never runs on import/reload/Play.
public static class AuthorHoverboardRaiders
{
    public const string Folder = "Assets/_Project/Prefabs/Enemies/HoverboardRaiders";
    public const string Settings = "Assets/_Project/Settings/Delivery";
    public const string BoardPath = Folder + "/HoverboardRaider.prefab";
    public static void Run()
    {
        try
        {
            if (!Application.dataPath.Replace('\\', '/').Contains("/Temp/RailgunGameplay/Assets"))
                throw new Exception("Run in the isolated batch project, then copy the explicitly authored assets.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BoardPath) != null)
                throw new Exception("Raider assets already exist. Preserve Inspector edits; do not rebuild them.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var pistol = Crew("Pistol");
            var rifle = Crew("AssaultRifle");
            var driving = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MagneticHoverboardSettings>("Assets/Settings/Vehicles/ArmedMagneticHoverboardSettings.asset"));
            driving.name = "HoverboardRaiderVehicle";
            driving.AllowCouchMounting = false; driving.AllowDeckRiders = false;
            driving.DriverPositionOffset = new Vector3(0, .95f, .65f);
            driving.MaximumHealth = 450; driving.DamageTakenMultiplier = 1;
            driving.MaximumForwardSpeed = 8; driving.ReverseSpeed = 4;
            driving.BlastDamage = 18; driving.BlastRadius = 1.4f; driving.BlastCooldown = 2.8f;
            driving.BlastRange = 30; driving.BlastSpeed = 25; driving.BlastKnockback = 3; driving.BlastUpwardForce = 0;
            AssetDatabase.CreateAsset(driving, Settings + "/HoverboardRaiderVehicle.asset");
            var root = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab");
            try
            {
                root.name = "HoverboardRaider";
                var board = root.GetComponent<MagneticHoverboardController>();
                Set(board, "m_settings", driving);
                var anchor = (Transform)new SerializedObject(board).FindProperty("m_driverAnchor").objectReferenceValue;
                anchor.localPosition = driving.DriverPositionOffset;
                var raider = root.AddComponent<HoverboardRaider>();
                Set(raider, "m_driverPrefab", pistol); Set(raider, "m_pistolPrefab", pistol); Set(raider, "m_riflePrefab", rifle);
                var so = new SerializedObject(raider); var anchors = so.FindProperty("m_passengerAnchors"); anchors.arraySize = 3;
                var positions = new[] { new Vector3(-.36f,.95f,-.5f), new Vector3(.36f,.95f,-.5f), new Vector3(0,.95f,-1.55f) };
                for (int i = 0; i < 3; i++)
                {
                    var seat = new GameObject("ShooterAnchor_" + (i + 1)).transform;
                    seat.SetParent(root.transform, false); seat.localPosition = positions[i];
                    anchors.GetArrayElementAtIndex(i).objectReferenceValue = seat;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                SaveNetwork(root, BoardPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(BoardPath);
            foreach (string tier in new[] { "Easy", "Medium", "Hard" })
            {
                var spawn = ScriptableObject.CreateInstance<HoverboardRaiderSpawnSettings>();
                spawn.Prefab = prefab;
                spawn.MaxSpawnsPerDelivery = tier == "Easy" ? 0 : tier == "Medium" ? 1 : 2;
                spawn.MaxActiveBoards = tier == "Easy" ? 0 : 1;
                spawn.SpawnChance = tier == "Easy" ? 0 : tier == "Medium" ? .2f : .35f;
                spawn.InitialSpawnDelay = tier == "Hard" ? 25 : 35;
                spawn.SpawnCheckInterval = 30;
                string path = Settings + "/HoverboardRaiders_" + tier + ".asset";
                AssetDatabase.CreateAsset(spawn, path);
                Set(AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>(Settings + "/" + tier + "Delivery.asset"), "m_hoverboardRaiders", spawn);
            }
            foreach (string collectionPath in new[] { "Assets/DefaultPrefabObjects.asset", "Assets/_Project/Settings/NetworkSpawnablePrefabs.asset" })
            {
                var collection = AssetDatabase.LoadAssetAtPath<SinglePrefabObjects>(collectionPath);
                foreach (var saved in new[] { pistol, rifle, prefab })
                    if (!collection.Prefabs.Contains(saved)) collection.AddObject(saved, false, false);
                EditorUtility.SetDirty(collection);
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/HoverboardRaiderAuthoring.txt", "PASS saved combat-only crew, armed enemy vehicle, network registration and tier settings.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }

    static NetworkObject Crew(string weapon)
    {
        var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ThiefSettings>("Assets/_Project/Settings/Thieves/" + weapon + "ThiefSettings.asset"));
        settings.name = "HoverboardRaider_" + weapon;
        settings.Health.MaxHealth = 60;
        settings.Combat.PreferredRange = 12;
        settings.Combat.DamagePerPellet = weapon == "Pistol" ? 10 : 6;
        settings.Combat.MissChance = weapon == "Pistol" ? 65 : 75;
        AssetDatabase.CreateAsset(settings, Settings + "/HoverboardRaider_" + weapon + ".asset");
        var root = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Enemies/Thief_" + weapon + ".prefab");
        string path = Folder + "/Raider_" + weapon + ".prefab";
        try
        {
            root.name = "Raider_" + weapon;
            foreach (var component in root.GetComponents<Component>())
            {
                if (component is not MonoBehaviour) continue;
                var data = new SerializedObject(component);
                var property = data.FindProperty("m_settings");
                if (property != null && property.objectReferenceValue is ThiefSettings)
                { property.objectReferenceValue = settings; data.ApplyModifiedPropertiesWithoutUndo(); }
            }
            var navigator = new SerializedObject(root.GetComponent<ThiefNavigator>());
            navigator.FindProperty("m_combatOnly").boolValue = true; navigator.ApplyModifiedPropertiesWithoutUndo();
            SaveNetwork(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
    }

    static void Set(Object target, string field, Object value)
    {
        var data = new SerializedObject(target); data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(target);
    }

    static void SaveNetwork(GameObject root, string path)
    {
        var network = root.GetComponent<NetworkObject>();
        network.SetAssetPathHash(new string((path + root.name).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).GetStableHashU64());
        network.NetworkBehaviours = new List<NetworkBehaviour>();
        foreach (var behaviour in root.GetComponents<NetworkBehaviour>())
        {
            byte index = (byte)network.NetworkBehaviours.Count; network.NetworkBehaviours.Add(behaviour);
            typeof(NetworkBehaviour).GetMethod("SerializeComponents", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(behaviour, new object[] { network, index });
        }
        typeof(NetworkObject).GetMethod("ReserializeEditorSetValues", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(network, new object[] { true, false });
        PrefabUtility.SaveAsPrefabAsset(root, path);
    }
}
