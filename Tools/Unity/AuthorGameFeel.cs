using System;
using System.IO;
using System.Linq;
using CouchGuys.Feedback;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit, isolated batch authoring only. Never runs on import, reload, or Play.
public static class AuthorGameFeel
{
    const string Art = "Assets/_Project/Art/Feedback/";
    const string Audio = "Assets/_Project/Audio/GameFeel/";
    const string Prefabs = "Assets/_Project/Prefabs/Feedback/";
    const string Settings = "Assets/_Project/Resources/Feedback/GameFeel.asset";

    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(Art);
            Directory.CreateDirectory(Prefabs);
            Directory.CreateDirectory(Path.GetDirectoryName(Settings));
            AssetDatabase.Refresh();
            var settings = ScriptableObject.CreateInstance<GameFeelSettings>();
            settings.DamageClip = Clip("DamageImpact");
            settings.LandingClip = Clip("Landing");
            settings.WindLoop = Clip("DrivingWind");
            settings.CashTick = Clip("CashTick");
            settings.CashComplete = Clip("CashComplete");
            settings.OverlayPrefab = Overlay();
            settings.CrashPrefab = World(false);
            settings.DeliveryPrefab = World(true);
            AssetDatabase.CreateAsset(settings, Settings);
            AssetDatabase.SaveAssets();
            Validate();
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".wav");
    static void Set(Object target, string name, Object value)
    {
        var data = new SerializedObject(target);
        data.FindProperty(name).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Array(Object target, string name, Object[] values)
    {
        var data = new SerializedObject(target);
        var p = data.FindProperty(name); p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    static GameObject UI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return go;
    }
    static void Rect(GameObject go, Vector2 min, Vector2 max, Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)go.transform;
        rect.anchorMin = min; rect.anchorMax = max; rect.sizeDelta = size; rect.anchoredPosition = position;
    }
    static Image Image(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = UI(name, parent);
        var image = go.AddComponent<Image>(); image.sprite = sprite; image.color = color; image.raycastTarget = false;
        return image;
    }
    static Text Label(string name, Transform parent, string value, int size, Color color)
    {
        var go = UI(name, parent);
        var text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value; text.fontSize = size; text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter; text.color = color; text.raycastTarget = false;
        return text;
    }
    static AudioSource Voice(string name, Transform parent, AudioClip clip = null, bool spatial = false)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.clip = clip;
        source.spatialBlend = spatial ? 1f : 0f; source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic; source.minDistance = 3f; source.maxDistance = 38f;
        return source;
    }
    static Sprite Texture(string name, Func<float, float, float> alpha)
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x / 63f, y / 63f))));
        texture.Apply();
        string path = Art + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static GameFeelView Overlay()
    {
        var go = UI("Game Feel Overlay", null);
        var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
        var scaler = go.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        // No GraphicRaycaster: this overlay cannot intercept gameplay or menus.
        var view = go.AddComponent<GameFeelView>();
        var edges = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            int side = i;
            Sprite sprite = Texture("DamageEdge" + i, (x, y) => Mathf.Pow(
                side == 0 ? y : side == 1 ? x : side == 2 ? 1f - y : 1f - x, 2.5f));
            edges[i] = Image(new[] { "Damage Front", "Damage Right", "Damage Rear", "Damage Left" }[i], go.transform,
                sprite, new Color(1f, .12f, .055f, 0f));
            Vector2 min = i == 0 ? new Vector2(0, .88f) : i == 1 ? new Vector2(.92f, 0) : Vector2.zero;
            Vector2 max = i == 2 ? new Vector2(1, .12f) : i == 3 ? new Vector2(.08f, 1) : Vector2.one;
            Rect(edges[i].gameObject, min, max, Vector2.zero, Vector2.zero);
        }
        Array(view, "m_damageEdges", edges);
        Sprite streakSprite = Texture("SpeedStreak", (x, y) => Mathf.Pow(Mathf.Sin(x * Mathf.PI), .7f) *
            Mathf.Pow(Mathf.Sin(y * Mathf.PI), 3f));
        var streaks = new Image[8];
        for (int i = 0; i < streaks.Length; i++)
        {
            bool right = i >= 4; int row = i % 4;
            streaks[i] = Image("Speed Streak " + i, go.transform, streakSprite, new Color(.7f, .95f, 1f, 0f));
            float y = new[] { -.3f, -.13f, .16f, .32f }[row];
            Vector2 anchor = new(right ? .96f : .04f, .5f + y);
            Rect(streaks[i].gameObject, anchor, anchor, new Vector2(170 + row * 17, 3 + row), Vector2.zero);
            streaks[i].transform.localRotation = Quaternion.Euler(0, 0, (right ? 1f : -1f) * y * 55f);
        }
        Array(view, "m_speedStreaks", streaks);
        var stamp = UI("Delivered Stamp", go.transform);
        Rect(stamp, new Vector2(.5f, .78f), new Vector2(.5f, .78f), new Vector2(480, 115), Vector2.zero);
        var group = stamp.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = group.interactable = false;
        var plate = Image("Stamp Backplate", stamp.transform, null, new Color(.025f, .065f, .08f, .9f));
        Rect(plate.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var stripe = Image("Gold Accent", stamp.transform, null, new Color(1f, .7f, .1f, 1f));
        Rect(stripe.gameObject, Vector2.zero, new Vector2(.012f, 1), Vector2.zero, Vector2.zero);
        var title = Label("Delivered", stamp.transform, "DELIVERED", 32, new Color(.5f, 1f, .78f));
        Rect(title.gameObject, new Vector2(0, .48f), Vector2.one, Vector2.zero, Vector2.zero);
        var reward = Label("Reward Count", stamp.transform, "+$ 0", 29, new Color(1f, .8f, .2f));
        Rect(reward.gameObject, Vector2.zero, new Vector2(1, .5f), Vector2.zero, Vector2.zero);
        Set(view, "m_stamp", group); Set(view, "m_stampTitle", title); Set(view, "m_rewardText", reward);
        Set(view, "m_impactAudio", Voice("Local Impacts", go.transform));
        var wind = Voice("Driving Wind", go.transform); wind.loop = true; wind.volume = 0f;
        Set(view, "m_windAudio", wind); Set(view, "m_cashAudio", Voice("Reward Count Audio", go.transform));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "GameFeelOverlay.prefab").GetComponent<GameFeelView>();
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameFeelWorldEffect World(bool delivery)
    {
        string name = delivery ? "DeliveryBurst" : "CrashImpact";
        var go = new GameObject(name);
        var effect = go.AddComponent<GameFeelWorldEffect>();
        var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetFloat("_Surface", 1f); material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f); material.renderQueue = 3000;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        AssetDatabase.CreateAsset(material, Art + name + ".mat");
        var systems = new ParticleSystem[2];
        for (int i = 0; i < 2; i++)
        {
            var child = new GameObject(delivery ? i == 0 ? "Gold Confetti" : "Cyan Confetti" : i == 0 ? "Sparks" : "Debris");
            child.transform.SetParent(go.transform, false);
            var ps = child.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false;
            main.duration = 2f; main.maxParticles = 80; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(delivery ? .65f : .15f, delivery ? 1.25f : .5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(delivery ? 1.4f : 2f, delivery ? 4f : 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(i == 0 && !delivery ? .018f : .045f, delivery ? .11f : .075f);
            main.startColor = delivery ? i == 0 ? new Color(1f, .74f, .08f) : new Color(.12f, .9f, 1f)
                : i == 0 ? new Color(1f, .65f, .1f) : new Color(.45f, .42f, .35f);
            main.gravityModifier = delivery ? .45f : 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = delivery ? 40f : 65f; shape.radius = delivery ? .45f : .05f;
            var color = ps.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .5f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var rotation = ps.rotationOverLifetime; rotation.enabled = true; rotation.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var renderer = child.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            if (i == 0 && !delivery) { renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = 1.5f; renderer.velocityScale = .04f; }
            systems[i] = ps;
        }
        Array(effect, "m_particles", systems);
        var data = new SerializedObject(effect); var counts = data.FindProperty("m_burstCounts"); counts.arraySize = 2;
        counts.GetArrayElementAtIndex(0).intValue = delivery ? 34 : 22;
        counts.GetArrayElementAtIndex(1).intValue = delivery ? 24 : 8;
        data.ApplyModifiedPropertiesWithoutUndo();
        Set(effect, "m_audio", Voice("Impact Audio", go.transform, delivery ? null : Clip("MetalCrash"), true));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + name + ".prefab").GetComponent<GameFeelWorldEffect>();
        Object.DestroyImmediate(go); return prefab;
    }

    public static void Validate()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameFeelSettings>(Settings);
        if (settings == null || settings.OverlayPrefab == null || settings.CrashPrefab == null ||
            settings.DeliveryPrefab == null || settings.DamageClip == null || settings.WindLoop == null || settings.CashComplete == null)
            throw new Exception("Game feel saved references are incomplete.");
        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(settings.OverlayPrefab));
        try
        {
            if (root.GetComponent<GraphicRaycaster>() != null || root.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget))
                throw new Exception("Feedback overlay must not intercept input.");
            if (root.GetComponentsInChildren<Image>(true).Length < 12 || root.GetComponentsInChildren<AudioSource>().Length != 3)
                throw new Exception("Saved overlay hierarchy incomplete.");
            var group = root.GetComponentInChildren<CanvasGroup>();
            if (group.alpha != 0f || group.blocksRaycasts || group.interactable) throw new Exception("Stamp startup must be hidden.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        File.WriteAllText("GameFeelAssetValidation.txt", "PASS: settings references, saved overlay hierarchy, nonblocking UI, hidden stamp, authored world bursts and audio.\n");
        Debug.Log("GAME_FEEL_ASSETS_PASS");
    }
}
