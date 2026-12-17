using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Player;
using CouchGuys.Networking;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Editor
{
    /// <summary>Explicit one-time migration. Never runs on import, reload, or entering Play mode.</summary>
    public static class SharedPlayerAuthoring
    {
        public const string PlayerPath = "Assets/_Project/Prefabs/Players/Player.prefab";
        public const string CatalogPath = "Assets/_Project/Resources/PlayerCharacters.asset";
        public const string VisualFolder = "Assets/_Project/Prefabs/Players/Visuals";
        private static readonly string[] SourceNames = { "Player", "WheeliePlayer", "HoverDeliveryPlayer" };
        private static readonly string[] VisualNames = { "CouchGuyVisual", "WheelieVisual", "HoverDeliveryVisual" };

        [MenuItem("Couch Guys/Players/Migrate To Shared Player")]
        public static void Migrate()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PlayerCharacterCatalog>(CatalogPath);
            Require(catalog != null && catalog.Count > 0, "The character catalog is missing.");
            if (catalog[0].VisualPrefab != null)
            {
                Validate();
                RecordCompatibilityReferences();
                return;
            }
            Require(catalog.Count == 3, "The initial migration expects the existing three characters.");
            if (!AssetDatabase.IsValidFolder(VisualFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs/Players", "Visuals");

            // Extract every character before modifying the base inherited by Hover Delivery.
            for (int i = 0; i < SourceNames.Length; i++)
            {
                var root = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/" + SourceNames[i] + ".prefab");
                try
                {
                    // Save formerly lazy weapon visuals now, so character loading instantiates a complete asset.
                    typeof(PlayerWeaponController).GetMethod("ResolveModelReferences", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(root.GetComponent<PlayerWeaponController>(), null);
                    // Preserve the resolved hierarchy and all Inspector overrides as a standalone visual.
                    foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(tr.gameObject))
                            PrefabUtility.UnpackPrefabInstance(tr.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    var visual = new GameObject(VisualNames[i]);
                    visual.transform.SetParent(root.transform, false);
                    var original = root.transform.Find("Visual");
                    Require(original != null, "Missing Visual container.");
                    // The shared Visual transform keeps knockdown/emote pose ownership.
                    while (original.childCount > 0) original.GetChild(0).SetParent(visual.transform, true);
                    foreach (string name in new[] { "GroundGlow", "HoverVFX" })
                    {
                        var extra = root.transform.Find(name);
                        if (extra != null) extra.SetParent(visual.transform, true);
                    }
                    var bindings = visual.AddComponent<PlayerCharacterVisual>();
                    foreach (var field in typeof(PlayerCharacterVisual).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (field.Name == "IdentityRenderer")
                        {
                            field.SetValue(bindings, ReadField(root.GetComponent<NetworkPlayerOwnership>(), "m_playerRenderer"));
                            continue;
                        }
                        if (field.Name == "CameraBodyRoot")
                        {
                            field.SetValue(bindings, ReadField(root.GetComponentInChildren<CouchGuys.CameraSystem.ThirdPersonCameraController>(true), "m_playerVisualRoot"));
                            continue;
                        }
                        var ownerType = field.FieldType.DeclaringType;
                        Require(ownerType != null, "Unexpected visual settings type.");
                        Component owner = ownerType == typeof(RobotFaceDisplay)
                            ? root.GetComponent<RobotFaceExpressionController>() : root.GetComponent(ownerType);
                        object settings = Activator.CreateInstance(field.FieldType);
                        foreach (var setting in field.FieldType.GetFields())
                        {
                            if (setting.Name == "Enabled") setting.SetValue(settings, owner is Behaviour b && b.enabled);
                            else if (owner != null) setting.SetValue(settings, ReadField(owner, setting.Name));
                        }
                        field.SetValue(bindings, settings);
                    }
                    // Catch accidental references to gameplay components before saving a cosmetic asset.
                    AssertVisualReferences(bindings);
                    var saved = PrefabUtility.SaveAsPrefabAsset(visual, VisualFolder + "/" + VisualNames[i] + ".prefab");
                    catalog[i].VisualPrefab = saved.GetComponent<PlayerCharacterVisual>();
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                // Unpack nested visuals so their removal is saved without rebuilding the player root.
                foreach (var tr in player.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsAnyPrefabInstanceRoot(tr.gameObject))
                        PrefabUtility.UnpackPrefabInstance(tr.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var container = player.transform.Find("Visual");
                foreach (var tr in container.Cast<Transform>().ToArray()) Object.DestroyImmediate(tr.gameObject);
                foreach (string name in new[] { "GroundGlow", "HoverVFX" })
                {
                    var extra = player.transform.Find(name);
                    if (extra != null) Object.DestroyImmediate(extra.gameObject);
                }
                if (player.GetComponent<WheeliePlayerPresentation>() == null)
                    player.AddComponent<WheeliePlayerPresentation>().enabled = false;
                var appearance = player.AddComponent<PlayerCharacterAppearance>();
                var serialized = new SerializedObject(appearance);
                serialized.FindProperty("m_catalog").objectReferenceValue = catalog;
                serialized.FindProperty("m_visualRoot").objectReferenceValue = container;
                serialized.FindProperty("m_defaultVisual").objectReferenceValue = catalog[0].VisualPrefab;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            foreach (var character in Enumerable.Range(0, catalog.Count).Select(i => catalog[i]))
                character.PlayerPrefab = null;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            PreserveLegacyPaths();
            Validate();
        }

        // Keep old asset GUIDs as small variants of the shared player, rather than duplicate gameplay prefabs.
        private static void PreserveLegacyPaths()
        {
            var canonical = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var ids = new[] { "wheelie", "hover-delivery" };
            for (int i = 1; i < SourceNames.Length; i++)
            {
                string path = "Assets/_Project/Prefabs/Players/" + SourceNames[i] + ".prefab";
                var previous = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var appearance = previous != null ? previous.GetComponent<PlayerCharacterAppearance>() : null;
                bool migrated = appearance != null &&
                    new SerializedObject(appearance).FindProperty("m_initialCharacterId").stringValue == ids[i - 1];
                if (!migrated)
                {
                    var alias = (GameObject)PrefabUtility.InstantiatePrefab(canonical);
                    try
                    {
                        alias.name = SourceNames[i];
                        var data = new SerializedObject(alias.GetComponent<PlayerCharacterAppearance>());
                        data.FindProperty("m_initialCharacterId").stringValue = ids[i - 1];
                        data.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(alias, path);
                    }
                    finally { Object.DestroyImmediate(alias); }
                }
            }
            RecordCompatibilityReferences();
        }

        private static void RecordCompatibilityReferences()
        {
            var mappings = new System.Collections.Generic.List<string>();
            for (int i = 1; i < SourceNames.Length; i++)
            {
                string path = "Assets/_Project/Prefabs/Players/" + SourceNames[i] + ".prefab";
                var network = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<FishNet.Object.NetworkObject>();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(network, out string guid, out long fileId);
                mappings.Add(guid + ":" + fileId);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/SharedPlayerCompatibility.txt", mappings);
        }

        [MenuItem("Couch Guys/Players/Validate Shared Player")]
        public static void Validate()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PlayerCharacterCatalog>(CatalogPath);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            Require(player != null && player.GetComponent<PlayerCharacterAppearance>() != null, "Shared appearance component missing.");
            Require(player.transform.Find("Visual").childCount == 0, "Shared player still embeds a character hierarchy.");
            Require(catalog != null && catalog.Count > 0 && catalog[0].Id == "couch-guy", "Couch Guy must be the default.");
            Require(catalog.Resolve("missing-character") == catalog[0], "Unknown selection must fall back.");
            for (int i = 0; i < catalog.Count; i++)
            {
                var visual = catalog[i].VisualPrefab;
                Require(visual != null, "Missing saved character visual: " + catalog[i].Id);
                Require(visual.GetComponentInChildren<FishNet.Object.NetworkObject>(true) == null, "Visual must not contain a NetworkObject.");
                Require(visual.GetComponentInChildren<ThirdPersonPlayerController>(true) == null, "Visual must not duplicate player gameplay.");
                AssertVisualReferences(visual);
            }
            for (int i = 1; i < SourceNames.Length; i++)
            {
                var alias = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/" + SourceNames[i] + ".prefab");
                Require(alias != null && PrefabUtility.GetPrefabAssetType(alias) == PrefabAssetType.Variant,
                    "Legacy player paths must inherit shared gameplay.");
                Require(alias.transform.Find("Visual").childCount == 0, "Compatibility variant duplicates a visual hierarchy.");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/SharedPlayerAssets.txt", "PASS: shared gameplay prefab, three saved visual prefabs, internal presentation bindings, default fallback.\n");
        }

        private static object ReadField(object target, string name)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(target);
            }
            throw new InvalidOperationException("Missing serialized binding " + target.GetType().Name + "." + name);
        }

        private static void AssertVisualReferences(PlayerCharacterVisual visual)
        {
            var serialized = new SerializedObject(visual);
            var it = serialized.GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var reference = it.objectReferenceValue;
                var tr = reference is Component c ? c.transform : reference is GameObject go ? go.transform : null;
                Require(tr == null || tr == visual.transform || tr.IsChildOf(visual.transform),
                    "Visual binding points outside its saved hierarchy: " + it.propertyPath);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
