using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run explicitly in batch mode. No import, reload, or play-mode rebuild hooks.
public static class AuthorStaminaHud
{
    const string Art = "Assets/_Project/Art/UI/Stamina/";
    const string StaminaPath = "Assets/_Project/Prefabs/UI/StaminaHUD.prefab";
    const string HudPath = "Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab";

    public static void Run()
    {
        var housing = ImportSprite("StaminaHousing", 32);
        var lightning = ImportSprite("StaminaLightning", 192);
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/UI/StaminaEnergy.mat");
        material.SetFloat("_Fill", 1f);
        material.SetFloat("_Segment", 0f);
        material.SetFloat("_Glow", .3f);
        material.SetFloat("_CrestWidth", 1.2f);
        material.SetFloat("_FillFeather", 1f);
        material.SetVector("_Wave", new(.2f, 2f, .12f, 0));
        EditorUtility.SetDirty(material);

        var root = PrefabUtility.LoadPrefabContents(StaminaPath);
        try
        {
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new(.5f, .5f);
            rect.sizeDelta = new(400, 110);
            rect.anchoredPosition = Vector2.zero;
            var segments = root.transform.Find("HolderImage/TopSegments");
            if (segments != null) Object.DestroyImmediate(segments.gameObject);
            Configure(root.GetComponent<StaminaHudVisual>(), housing, lightning, material);
            PrefabUtility.SaveAsPrefabAsset(root, StaminaPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var panel = (RectTransform)root.transform.Find("StaminaPanel");
            panel.anchorMin = panel.anchorMax = Vector2.zero;
            panel.pivot = new(0, .5f);
            panel.anchoredPosition = new(54, 242);
            panel.sizeDelta = new(400, 110);
            panel.localScale = Vector3.one;
            var status = root.GetComponent<PlayerWeaponHudView>().m_staminaBar;
            var stamina = (RectTransform)status.transform;
            stamina.anchorMin = Vector2.zero; stamina.anchorMax = Vector2.one;
            stamina.offsetMin = stamina.offsetMax = Vector2.zero;
            stamina.localScale = Vector3.one;
            Configure(status.GetComponent<StaminaHudVisual>(), housing, lightning, material);
            foreach (var component in stamina.GetComponentsInChildren<Component>(true))
                if (component != null) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("Saved single-fill stamina HUD, separate housing/lightning artwork, and owner HUD layout.");
        CapturePlayerWeaponHud.Run();
    }

    static void Configure(StaminaHudVisual visual, Sprite housing, Sprite lightning, Material material)
    {
        var holder = visual.transform.Find("HolderImage").GetComponent<Image>();
        holder.sprite = housing;
        holder.preserveAspect = true;
        holder.color = Color.white;
        holder.raycastTarget = false;
        var energy = holder.transform.Find("EnergyWave") ?? holder.transform.Find("EnergyFill");
        energy.name = "EnergyFill";
        var fill = energy.GetComponent<Image>();
        fill.material = material;
        fill.color = new(0, .88f, 1f, 1);
        fill.type = Image.Type.Simple;
        fill.raycastTarget = false;
        var bolt = holder.transform.Find("LightningIcon");
        if (bolt == null)
        {
            var child = new GameObject("LightningIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            child.layer = 5;
            child.transform.SetParent(holder.transform, false);
            bolt = child.transform;
        }
        var icon = bolt.GetComponent<Image>();
        icon.sprite = lightning;
        icon.preserveAspect = true;
        icon.color = fill.color;
        icon.raycastTarget = false;
        var glow = bolt.GetComponent<Outline>();
        glow.effectDistance = new(.7f, -.7f);
        glow.effectColor = new(0, .88f, 1, .3f);
        var settings = new SerializedObject(visual);
        settings.FindProperty("m_holder").objectReferenceValue = holder;
        settings.FindProperty("m_holderRect").objectReferenceValue = holder.rectTransform;
        settings.FindProperty("m_energy").objectReferenceValue = fill;
        settings.FindProperty("m_lightningIcon").objectReferenceValue = icon;
        settings.FindProperty("m_lightningGlow").objectReferenceValue = glow;
        settings.FindProperty("m_artworkScale").floatValue = 1f;
        settings.FindProperty("m_energyWindow").vector4Value = new(.19f, .22f, .915f, .535f);
        settings.FindProperty("m_lightningWindow").vector4Value = new(.055f, .205f, .127f, .535f);
        settings.FindProperty("m_energyMaterial").objectReferenceValue = material;
        settings.FindProperty("m_waveSpeed").floatValue = .2f;
        settings.FindProperty("m_waveFrequency").floatValue = 2f;
        settings.FindProperty("m_waveAmplitude").floatValue = .12f;
        settings.FindProperty("m_glowIntensity").floatValue = .3f;
        settings.FindProperty("m_fillFeatherPixels").floatValue = 1f;
        settings.FindProperty("m_lowThreshold").floatValue = .25f;
        settings.FindProperty("m_colourBlendWidth").floatValue = .04f;
        settings.FindProperty("m_cyan").colorValue = new(0, .88f, 1, 1);
        settings.FindProperty("m_orange").colorValue = new(1, .65f, .025f, 1);
        settings.ApplyModifiedPropertiesWithoutUndo();
        typeof(StaminaHudVisual).GetMethod("ApplyLayout", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(visual, null);
    }

    static Sprite ImportSprite(string name, byte minimumAlpha)
    {
        string path = Art + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();
        string spritePath = Art + name + "_Cropped.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (existing != null) return existing;
        var readable = new Texture2D(2, 2);
        try
        {
            readable.LoadImage(File.ReadAllBytes(path));
            var pixels = readable.GetPixels32();
            if (pixels[0].a > 0 || pixels[readable.width - 1].a > 0)
                throw new Exception(name + " needs transparent corners.");
            int minX = readable.width, minY = readable.height, maxX = -1, maxY = -1;
            for (int y = 0; y < readable.height; y++)
            for (int x = 0; x < readable.width; x++)
            {
                if (pixels[y * readable.width + x].a < minimumAlpha) continue;
                minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
            }
            if (maxX < minX) throw new Exception(name + " has no visible pixels.");
            var rect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var sprite = Sprite.Create(texture, rect, new(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            AssetDatabase.CreateAsset(sprite, spritePath);
            Debug.Log(name + " source " + readable.width + "x" + readable.height + ", alpha crop " + rect);
            return sprite;
        }
        finally { Object.DestroyImmediate(readable); }
    }
}
