using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Shop;
using FishNet.Object;
using FishNet.Managing.Object;
using GameKit.Dependencies.Utilities;
using UnityEditor;
using UnityEngine;

public static class AuthorArmedHoverboardGameplay
{
    public const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab";
    public const string SettingsPath = "Assets/Settings/Vehicles/ArmedMagneticHoverboardSettings.asset";
    public const string ItemPath = "Assets/_Project/Settings/Shop/armed_hoverboard.asset";
    public const string CataloguePath = "Assets/_Project/Resources/Shop/DeliveryManagerShop.asset";
    public const string CollectionPath = "Assets/_Project/Settings/NetworkSpawnablePrefabs.asset";
    static void Ref(UnityEngine.Object target, string name, UnityEngine.Object value)
    { var so = new SerializedObject(target); so.FindProperty(name).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    static Transform Marker(Transform parent, string name, Vector3 position)
    { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = position; return t; }
    public static void Build()
    {
        try
        {
            if (File.Exists(PrefabPath)) throw new Exception("Explicit authoring will not overwrite an existing customized gameplay prefab");
            var settings = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<MagneticHoverboardSettings>("Assets/Settings/Vehicles/MagneticHoverboardSettings.asset"));
            settings.name = "ArmedMagneticHoverboardSettings";
            settings.AllowCouchMounting = false;
            settings.AllowDeckRiders = true;
            settings.StandingDriver = true;
            settings.DriverPositionOffset = new Vector3(0, .26f, .10f);
            settings.UseBoardingArea = true;
            settings.BoardingArea = new Bounds(Vector3.zero, new Vector3(3.6f, 3f, 6.8f));
            settings.DriverRotationOffset = Vector3.zero;
            settings.BankingAngle = 0;
            settings.BobbingAmplitude = 0;
            AssetDatabase.CreateAsset(settings, SettingsPath);
            var root = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab");
            try
            {
                root.name = "ArmedMagneticHoverboard";
                var board = root.GetComponent<MagneticHoverboardController>();
                var original = new SerializedObject(board);
                var visual = (Transform)original.FindProperty("m_visual").objectReferenceValue;
                foreach (Transform child in visual.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/ArmedHoverboard.prefab"), visual);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                visual.localScale = Vector3.one;
                Ref(board, "m_settings", settings);
                Ref(board, "m_driverAnchor", Marker(visual, "DriverAnchor", settings.DriverPositionOffset));
                Ref(board, "m_couchAnchor", null);
                Ref(board, "m_leftArm", null); Ref(board, "m_rightArm", null);
                Ref(board, "m_leftGrip", null); Ref(board, "m_rightGrip", null);
                var chassis = (BoxCollider)original.FindProperty("m_chassisCollider").objectReferenceValue;
                foreach (var collider in root.GetComponents<BoxCollider>()) if (collider != chassis) UnityEngine.Object.DestroyImmediate(collider);
                Ref(board, "m_cargoCollider", null);
                var deck = root.AddComponent<BoxCollider>();
                deck.center = new Vector3(0, .86f, -.47f); deck.size = new Vector3(1.18f, .16f, 3.2f);
                Ref(board, "m_deckCollider", deck);
                var gun = root.AddComponent<BoxCollider>();
                gun.center = new Vector3(0, 1.36f, 1.47f); gun.size = new Vector3(.85f, 1.02f, 1.45f);
                var so = new SerializedObject(board);
                so.FindProperty("m_loadingPoints").arraySize = 0;
                so.FindProperty("m_placeNearDepot").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                var network = root.GetComponent<NetworkObject>();
                network.SetAssetPathHash(new string((PrefabPath + root.name).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).GetStableHashU64());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
            var collection = AssetDatabase.LoadAssetAtPath<SinglePrefabObjects>(CollectionPath);
            if (!collection.Prefabs.Contains(prefab)) collection.AddObject(prefab, false, false);
            EditorUtility.SetDirty(collection);
            var oldItem = AssetDatabase.LoadAssetAtPath<ShopItemDefinition>("Assets/_Project/Settings/Shop/magnetic_hoverboard.asset");
            var purchase = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<VehiclePurchaseBehaviour>("Assets/_Project/Settings/Shop/magnetic_hoverboard_purchase.asset"));
            purchase.name = "armed_hoverboard_purchase";
            Ref(purchase, "m_vehiclePrefab", prefab);
            AssetDatabase.CreateAsset(purchase, "Assets/_Project/Settings/Shop/armed_hoverboard_purchase.asset");
            var item = UnityEngine.Object.Instantiate(oldItem);
            item.name = "armed_hoverboard";
            var itemSO = new SerializedObject(item);
            itemSO.FindProperty("m_itemId").stringValue = "armed_hoverboard";
            itemSO.FindProperty("m_displayName").stringValue = "Magnetic Hoverboard";
            itemSO.FindProperty("m_description").stringValue = "Hovering transport with space for a driver and standing passengers.";
            itemSO.FindProperty("m_purchaseBehaviour").objectReferenceValue = purchase;
            itemSO.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(item, ItemPath);
            var catalogue = AssetDatabase.LoadAssetAtPath<ShopCatalogue>(CataloguePath);
            var catalogueSO = new SerializedObject(catalogue); var items = catalogueSO.FindProperty("m_items");
            bool replaced = false;
            for (int i = 0; i < items.arraySize; i++)
                if (items.GetArrayElementAtIndex(i).objectReferenceValue == oldItem)
                { items.GetArrayElementAtIndex(i).objectReferenceValue = item; replaced = true; }
            if (!replaced) throw new Exception("Original shop entry missing");
            catalogueSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
            ValidateArmedHoverboardGameplay.Run();
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
