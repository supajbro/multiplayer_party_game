using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit non-interactive authoring. No automatic prefab regeneration.
public static class AuthorHealthHud
{
    const string StatusPath = "Assets/_Project/Prefabs/UI/PlayerStatusBar.prefab";
    const string HudPath = "Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab";
    const string Art = "Assets/_Project/Art/UI/Health/";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly Color Green = new(.25f, 1f, .035f, 1f);
    static readonly StringBuilder Report = new();
    static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);

    public static void Run()
    {
        Directory.CreateDirectory(Art); AssetDatabase.Refresh();
        var heart = HeartSprite();
        var housing = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Stamina/StaminaHousing_Cropped.asset");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "HealthCapsuleFill.mat");
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/UI/StaminaEnergy.mat"));
            material.name = "HealthCapsuleFill";
            AssetDatabase.CreateAsset(material, Art + "HealthCapsuleFill.mat");
        }
        var root = PrefabUtility.LoadPrefabContents(StatusPath);
        try
        {
            Configure(root.GetComponent<PlayerStatusBar>(), housing, heart, material);
            PrefabUtility.SaveAsPrefabAsset(root, StatusPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var view = root.GetComponent<PlayerWeaponHudView>();
            var panel = (RectTransform)root.transform.Find("HealthPanel");
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = new(54, 40); panel.sizeDelta = new(440, 440f * 491f / 1855f);
            panel.localScale = Vector3.one;
            Configure(view.m_healthBar, housing, heart, material);
            var rect = (RectTransform)view.m_healthBar.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var fill = (Image)Get(view.m_healthBar, "m_fill");
            view.m_healthText.transform.SetParent(fill.transform, false);
            var textRect = view.m_healthText.rectTransform;
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            textRect.localScale = Vector3.one;
            view.m_healthText.alignment = TextAnchor.MiddleCenter;
            view.m_healthText.fontSize = 22; view.m_healthText.color = Color.white;
            view.m_healthText.gameObject.SetActive(true);
            foreach (var component in rect.GetComponentsInChildren<Component>(true))
                if (component != null) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Validate();
    }

    static void Configure(PlayerStatusBar status, Sprite housing, Sprite heart, Material material)
    {
        var root = (RectTransform)status.transform;
        root.anchorMin = root.anchorMax = root.pivot = new(.5f, .5f);
        root.anchoredPosition = Vector2.zero; root.sizeDelta = new(440, 440f * housing.rect.height / housing.rect.width);
        root.localScale = Vector3.one;
        var holder = status.GetComponent<Image>();
        holder.sprite = housing; holder.type = Image.Type.Simple;
        holder.preserveAspect = true; holder.color = Color.white; holder.raycastTarget = false;
        var badge = root.Find("BadgeMask");
        if (badge != null) badge.gameObject.SetActive(false);
        var fill = (Image)Get(status, "m_fill");
        fill.sprite = null; fill.type = Image.Type.Simple; fill.material = material;
        fill.color = Green; fill.fillAmount = 1; fill.enabled = true;
        fill.raycastTarget = false;
        Place(fill.rectTransform, new(.19f, .22f), new(.915f, .535f));
        var icon = root.Find("HeartIcon")?.GetComponent<Image>();
        if (icon == null)
        {
            var child = new GameObject("HeartIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.layer = 5; child.transform.SetParent(root, false); icon = child.GetComponent<Image>();
        }
        icon.sprite = heart; icon.useSpriteMesh = true; icon.preserveAspect = true;
        icon.color = Green; icon.raycastTarget = false;
        Place(icon.rectTransform, new(.053f, .24f), new(.13f, .505f));
        var serialized = new SerializedObject(status);
        serialized.FindProperty("m_healthIcon").objectReferenceValue = icon;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
    }

    static Sprite HeartSprite()
    {
        string path = Art + "HeartIcon.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null && existing.texture.width == 256) return existing;
        // Replace only the newly authored icon in the isolated authoring project.
        if (existing != null) AssetDatabase.DeleteAsset(path);
        var outline = new List<Vector2>();
        void Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            for (int i = 0; i < 16; i++)
            {
                float t = i / 16f, u = 1 - t;
                outline.Add(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d);
            }
        }
        Curve(new(.5f, .73f), new(.18f, 1.1f), new(-.1f, .78f), new(.12f, .48f));
        Curve(new(.12f, .48f), new(.23f, .29f), new(.42f, .1f), new(.5f, .02f));
        Curve(new(.5f, .02f), new(.58f, .1f), new(.77f, .29f), new(.88f, .48f));
        Curve(new(.88f, .48f), new(1.1f, .78f), new(.82f, 1.1f), new(.5f, .73f));
        bool Inside(Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Vector2 a = outline[i], b = outline[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
        var texture = new Texture2D(256, 256, TextureFormat.RGBA32, false)
            { name = "HeartSilhouette", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[256 * 256];
        for (int y = 0; y < 256; y++)
        for (int x = 0; x < 256; x++)
        {
            int coverage = 0;
            for (int sy = 0; sy < 2; sy++)
            for (int sx = 0; sx < 2; sx++)
                if (Inside(new((x + .25f + sx * .5f) / 256, (y + .25f + sy * .5f) / 256))) coverage++;
            pixels[y * 256 + x] = new(255, 255, 255, (byte)(coverage * 255 / 4));
        }
        texture.SetPixels32(pixels); texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 256, 256), new(.5f, .5f), 256, 0, SpriteMeshType.FullRect);
        sprite.name = "HeartIcon";
        AssetDatabase.CreateAsset(sprite, path); AssetDatabase.AddObjectToAsset(texture, sprite);
        return sprite;
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Health HUD: " + message);
        Report.AppendLine("PASS " + message);
    }

    public static void Validate()
    {
        Report.Clear();
        foreach (var state in new[] { ("Full", 1f), ("Partial", .6f), ("Low", .15f), ("Empty", 0f) })
        {
            float value = state.Item2;
            CapturePlayerWeaponHud.Capture("Health_" + state.Item1, 1920, 1080, view =>
            {
                view.m_healthBar.SetValue(value); view.m_healthText.text = $"{value * 100:0} / 100";
                view.m_staminaBar.SetValue(.6f);
            }, (image, view, camera) => CheckPixels(image, view, camera, value));
        }
        CapturePlayerWeaponHud.Capture("Health_720p", 1280, 720);
        CapturePlayerWeaponHud.Capture("Health_4x3", 1440, 1080);
        CapturePlayerWeaponHud.Capture("Health_Ultrawide", 2560, 1080);
        CapturePlayerWeaponHud.Capture("Health_Checked", 1920, 1080, view =>
        {
            var status = view.m_healthBar;
            var fill = (Image)Get(status, "m_fill");
            var stamina = view.m_staminaBar.GetComponent<StaminaHudVisual>();
            Check(status.GetComponent<Image>().sprite == ((Image)Get(stamina, "m_holder")).sprite, "health and stamina use the identical saved housing sprite");
            Check(((Image)Get(status, "m_healthIcon")).sprite != null, "saved heart icon reference");
            var heartTexture = ((Image)Get(status, "m_healthIcon")).sprite.texture;
            Check(heartTexture.GetPixel(0, 0).a == 0 && heartTexture.GetPixel(128, 128).a > .95f &&
                heartTexture.GetPixel(128, 230).a == 0, "heart silhouette retains transparent corners and top notch");
            int objects = status.GetComponentsInChildren<Transform>(true).Length;
            status.SetValue(2); Check(fill.material.GetFloat("_Fill") == 1, "over-capacity health clamps to full");
            status.SetValue(-1); Check(!fill.enabled && fill.material.GetFloat("_Fill") == 0, "negative health clamps to empty");
            status.SetValue(.6f);
            var other = Object.Instantiate(status.gameObject);
            try
            {
                var second = other.GetComponent<PlayerStatusBar>(); second.SetValue(.15f);
                Check(fill.material != ((Image)Get(second, "m_fill")).material && fill.material.GetFloat("_Fill") == .6f,
                    "health material state is isolated between players");
            }
            finally { Object.DestroyImmediate(other); }
            view.PresentVehicleMode(true);
            Check(status.transform.parent.GetComponent<CanvasGroup>().alpha == 0, "existing vehicle visibility policy preserved");
            view.PresentVehicleMode(false);
            Check(status.transform.parent.GetComponent<CanvasGroup>().alpha == 1, "health restores after dismounting");
            Check(objects == status.GetComponentsInChildren<Transform>(true).Length, "runtime does not rebuild saved health hierarchy");
            status.SetValue(1); view.m_healthText.text = "100 / 100";
        });
        File.WriteAllText("Logs/HealthValidation.txt", Report.ToString());
        Debug.Log(Report.ToString()); EditorApplication.Exit(0);
    }

    static void CheckPixels(Texture2D image, PlayerWeaponHudView view, Camera camera, float value)
    {
        var fill = (Image)Get(view.m_healthBar, "m_fill");
        Color Pixel(float x)
        {
            var rect = fill.rectTransform;
            // Keep samples below the numeric readout.
            var screen = camera.WorldToScreenPoint(rect.TransformPoint(new Vector3(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, x), Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, .2f))));
            return image.GetPixel(Mathf.RoundToInt(screen.x), Mathf.RoundToInt(screen.y));
        }
        bool Dark(Color c) => c.r < .3f && c.g < .4f && c.b < .5f;
        Check(Mathf.Approximately(fill.material.GetFloat("_Fill"), value), "rendered health ratio " + value);
        if (value >= .6f)
        {
            Color c = Pixel(.1f); Check(c.g > .5f && c.r < .4f, "green health fill " + value);
        }
        if (value < 1f) Check(Dark(Pixel(.9f)), "dark unfilled health region " + value);
        if (value == 0) Check(!fill.enabled, "zero health has no residual fill");
        Check(view.m_healthText.gameObject.activeInHierarchy, "numeric health readout retained");
    }
}
