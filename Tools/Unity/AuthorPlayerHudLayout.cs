using System;
using System.IO;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit batch authoring only. Never runs on import, reload, or entering Play mode.
public static class AuthorPlayerHudLayout
{
    const string HudPath = "Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab";
    const string ArtPath = "Assets/_Project/Art/UI/HudLayout";
    static readonly Color Cyan = new(0.05f, 0.92f, 1f);

    public static void Run()
    {
        var root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var view = root.GetComponent<PlayerWeaponHudView>();
            var serialized = new SerializedObject(view);
            RectTransform Rect(string path) => (RectTransform)root.transform.Find(path);

            // Scale complete existing widgets uniformly so their artwork and slot positions agree.
            var healthPanel = Rect("HealthPanel");
            Place(healthPanel, Vector2.zero, Vector2.zero, new(54, 40), new(440, 440f * 491f / 1855f));
            var health = (RectTransform)view.m_healthBar.transform;
            health.anchorMin = Vector2.zero; health.anchorMax = Vector2.one;
            health.offsetMin = health.offsetMax = Vector2.zero; health.localScale = Vector3.one;
            PrefabUtility.RecordPrefabInstancePropertyModifications(health);
            view.m_healthText.transform.SetParent(health.Find("Fill"), false);
            Stretch(view.m_healthText.rectTransform);
            view.m_healthText.alignment = TextAnchor.MiddleCenter;
            view.m_healthText.fontSize = 22;
            view.m_healthText.gameObject.SetActive(true);
            var healthOutline = view.m_healthText.GetComponent<Outline>() ?? view.m_healthText.gameObject.AddComponent<Outline>();
            healthOutline.effectColor = new(0, .08f, .03f, .95f);
            healthOutline.effectDistance = new(1, -1);

            Place(Rect("StaminaPanel"), Vector2.zero, new(0, .5f), new(54, 242), new(400, 110));
            var stamina = (RectTransform)view.m_staminaBar.transform;
            stamina.anchorMin = Vector2.zero; stamina.anchorMax = Vector2.one;
            stamina.offsetMin = stamina.offsetMax = Vector2.zero;
            PrefabUtility.RecordPrefabInstancePropertyModifications(stamina);
            var staminaVisual = view.m_staminaBar.GetComponent<StaminaHudVisual>();
            var staminaSettings = new SerializedObject(staminaVisual);
            staminaSettings.FindProperty("m_artworkScale").floatValue = 1f;
            staminaSettings.ApplyModifiedPropertiesWithoutUndo();
            typeof(StaminaHudVisual).GetMethod("ApplyLayout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(staminaVisual, null);
            foreach (var component in stamina.GetComponentsInChildren<RectTransform>(true))
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);

            Place(Rect("Hotbar"), new(.5f, 0), new(.5f, 0), new(0, 14), new(720, 240));
            Rect("Hotbar").localScale = Vector3.one * .88f;
            Place(Rect("InteractionPrompt"), new(.5f, 0), new(.5f, .5f), new(0, 263), new(480, 64));
            Rect("InteractionPrompt").localScale = Vector3.one * .9f;
            Place(Rect("CurrencyPanel"), Vector2.one, Vector2.one, new(-24, -32), new(280, 93.33333f));

            // Reuse the existing frame art for an objective, then keep active delivery rows below it.
            var objective = Rect("DeliveryPanel");
            Place(objective, new(0, 1), new(0, 1), new(40, -40), new(468, 128));
            objective.gameObject.SetActive(true);
            var frame = view.m_deliveryTimerFrame.GetComponent<Image>();
            var objectiveImage = objective.GetComponent<Image>();
            objectiveImage.sprite = frame.sprite;
            objectiveImage.color = Color.white;
            objectiveImage.pixelsPerUnitMultiplier = frame.pixelsPerUnitMultiplier;
            objectiveImage.raycastTarget = false;
            foreach (var effect in objective.GetComponents<Shadow>()) effect.enabled = false;
            view.m_deliveryTitle.text = "OBJECTIVE";
            view.m_deliveryTitle.color = Cyan;
            view.m_deliveryTitle.fontSize = 22;
            Place(view.m_deliveryTitle.rectTransform, new(0, 1), new(0, 1), new(22, -20), new(300, 30));
            view.m_deliveryDetail.transform.SetParent(objective, false);
            Place(view.m_deliveryDetail.rectTransform, new(0, 1), new(0, 1), new(22, -60), new(424, 48));
            view.m_deliveryDetail.alignment = TextAnchor.UpperLeft;
            view.m_deliveryDetail.fontSize = 24;
            view.m_deliveryDetail.resizeTextForBestFit = true;
            view.m_deliveryDetail.resizeTextMinSize = 19;
            view.m_deliveryDetail.resizeTextMaxSize = 24;
            view.m_deliveryDetail.gameObject.SetActive(true);
            Place(view.m_deliveryDistance.rectTransform, new(1, 1), new(1, 1), new(-22, -22), new(120, 26));
            view.m_deliveryDistance.alignment = TextAnchor.MiddleRight;
            view.m_deliveryDistance.fontSize = 18;
            view.m_deliveryDistance.text = "";
            var divider = Image("ObjectiveDivider", objective);
            Place(divider.rectTransform, new(0, 1), new(0, 1), new(22, -54), new(424, 1));
            divider.color = new(0, .8f, .9f, .55f);

            Place(view.m_deliveryTimerFrame, new(0, 1), new(0, 1), new(40, -172), new(440, 124));
            view.m_deliveryTimerFrame.Find("DeliveriesHeading").gameObject.SetActive(true);
            view.m_deliveryTimerFrame.Find("ActiveCoun").gameObject.SetActive(true);
            view.m_deliveryTimerFrame.gameObject.SetActive(false);
            view.m_deliveryEmptyState.SetActive(false);
            view.m_deliveryTimerContent.sizeDelta = new(396, 48);
            view.m_deliveryTimerBottomMargin = 300f;

            // Reticle ammo stays centred; the minimap occupies the bottom-right corner.
            Place(view.m_minimapRoot, new(1, 0), new(1, 0), new(-108, 108), new(250, 250));
            view.m_minimapRoot.localScale = Vector3.one * .8f;
            Place((RectTransform)view.m_ammoPanel.transform, new(.5f, .5f), new(.5f, .5f), Vector2.zero, Vector2.zero);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Saved PlayerWeaponHud layout. No runtime builder or automatic authoring was installed.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        CapturePlayerWeaponHud.Run();
    }

    static void BuildCapsule(RectTransform parent)
    {
        Directory.CreateDirectory(ArtPath);
        AssetDatabase.Refresh();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/UI/currency_holder.png");
        // Saved sprite regions reuse the existing housing texture, with its curved end mirrored.
        var cap = SpriteRegion("WeaponCapsuleEnd", texture, new(1650, 0, 390, 724));
        var middle = SpriteRegion("WeaponCapsuleMiddle", texture, new(1250, 0, 8, 724));
        var centre = Image("HousingMiddle", parent);
        centre.sprite = middle;
        Stretch(centre.rectTransform);
        centre.rectTransform.offsetMin = new(54, 0); centre.rectTransform.offsetMax = new(-54, 0);
        var left = Image("HousingLeft", parent); left.sprite = cap;
        Place(left.rectTransform, new(0, .5f), new(.5f, .5f), new(27, 0), new(54, 100));
        left.rectTransform.localScale = new(-1, 1, 1);
        var right = Image("HousingRight", parent); right.sprite = cap;
        Place(right.rectTransform, new(1, .5f), new(.5f, .5f), new(-27, 0), new(54, 100));
    }

    static Sprite SpriteRegion(string name, Texture2D texture, Rect rect)
    {
        string path = ArtPath + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;
        var sprite = Sprite.Create(texture, rect, new(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        AssetDatabase.CreateAsset(sprite, path);
        return sprite;
    }

    static RectTransform Child(string name, Transform parent)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null) return existing;
        var child = new GameObject(name, typeof(RectTransform));
        child.layer = 5; child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }
    static Image Image(string name, Transform parent)
    {
        var rect = Child(name, parent);
        var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
    static Text Label(string name, Transform parent, string value, int size, Color color)
    {
        var rect = Child(name, parent);
        var text = rect.GetComponent<Text>() ?? rect.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value; text.fontSize = size; text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleLeft; text.color = color; text.raycastTarget = false;
        return text;
    }
    static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot;
        rect.anchoredPosition = position; rect.sizeDelta = size; rect.localScale = Vector3.one;
    }
    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
    }
}
