using System;
using System.IO;
using System.Reflection;
using System.Text;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ValidateStaminaHud
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly StringBuilder Report = new();
    static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Stamina validation: " + message);
        Report.AppendLine("PASS " + message);
    }

    public static void Run()
    {
        Report.Clear();
        foreach (var state in new[] { ("Full", 1f), ("Partial", .6f), ("Low", .15f), ("Empty", 0f) })
        {
            float value = state.Item2;
            CapturePlayerWeaponHud.Capture("Stamina_" + state.Item1, 1920, 1080,
                view => view.m_staminaBar.SetValue(value),
                (image, view, camera) => VerifyRenderedFill(image, view, camera, value));
        }
        CapturePlayerWeaponHud.Capture("Stamina_States", 1920, 1080, StateSheet);
        CapturePlayerWeaponHud.Capture("Stamina_720p", 1280, 720, view => view.m_staminaBar.SetValue(.6f));
        CapturePlayerWeaponHud.Capture("Stamina_4x3", 1440, 1080, view => view.m_staminaBar.SetValue(.6f));
        CapturePlayerWeaponHud.Capture("Stamina_Ultrawide", 2560, 1080, view => view.m_staminaBar.SetValue(.6f));
        CapturePlayerWeaponHud.Capture("Stamina_Checked", 1920, 1080, Exercise);
        File.WriteAllText("Logs/StaminaValidation.txt", Report.ToString());
        Debug.Log(Report.ToString());
        EditorApplication.Exit(0);
    }

    static void VerifyRenderedFill(Texture2D image, PlayerWeaponHudView view, Camera camera, float value)
    {
        var visual = view.m_staminaBar.GetComponent<StaminaHudVisual>();
        var fill = (Image)Get(visual, "m_energy");
        var icon = (Image)Get(visual, "m_lightningIcon");
        Check(Mathf.Approximately(visual.NormalizedValue, value), "owner stamina value " + value);
        Check(Mathf.Approximately(fill.material.GetFloat("_Fill"), value), "per-instance shader fill " + value);
        Color Pixel(float horizontal)
        {
            var rect = fill.rectTransform;
            var point = rect.TransformPoint(new Vector3(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, horizontal), rect.rect.center.y));
            var screen = camera.WorldToScreenPoint(point);
            return image.GetPixel(Mathf.Clamp(Mathf.RoundToInt(screen.x), 0, image.width - 1),
                Mathf.Clamp(Mathf.RoundToInt(screen.y), 0, image.height - 1));
        }
        bool Cyan(Color color) => color.r < .3f && color.g > .5f && color.b > .5f;
        bool Amber(Color color) => color.r > .6f && color.g > .3f && color.b < .3f;
        bool Dark(Color color) => color.r < .3f && color.g < .4f && color.b < .5f;
        if (value == 1f)
            Check(Cyan(Pixel(.1f)) && Cyan(Pixel(.9f)), "full fill renders across the track");
        else if (value == .6f)
            Check(Cyan(Pixel(.1f)) && Cyan(Pixel(.5f)) && Dark(Pixel(.7f)) && Dark(Pixel(.9f)),
                "60 percent fill has an actual dark empty right-hand region");
        else if (value > 0f)
            Check(Amber(Pixel(.08f)) && Dark(Pixel(.3f)) && Amber(icon.color), "low fill and bolt render amber");
        else
            Check(!fill.enabled && Dark(Pixel(.1f)) && Dark(Pixel(.9f)), "zero stamina renders a genuinely empty track");
    }

    static void Exercise(PlayerWeaponHudView view)
    {
        var visual = view.m_staminaBar.GetComponent<StaminaHudVisual>();
        Check(visual.transform.Find("HolderImage/TopSegments") == null, "old eight-segment meter removed from saved prefab");
        Check(visual.GetComponentsInChildren<Image>(true).Length == 3, "one housing, one fill, one lightning icon");
        var fill = (Image)Get(visual, "m_energy");
        var icon = (Image)Get(visual, "m_lightningIcon");
        Check(icon.sprite != null && ((Image)Get(visual, "m_holder")).sprite != null, "production artwork references saved");
        int count = visual.GetComponentsInChildren<Transform>(true).Length;
        view.m_staminaBar.SetValue(2f);
        Check(visual.NormalizedValue == 1f, "over-capacity stamina clamps to full");
        view.m_staminaBar.SetValue(.15f);
        Check(visual.DisplayedValue == .15f, "consumption is visible immediately");
        view.m_staminaBar.SetValue(-1f);
        Check(visual.NormalizedValue == 0f && visual.DisplayedValue == 0f && !fill.enabled, "negative stamina clamps to empty immediately");
        view.m_staminaBar.SetValue(.6f);
        Check(visual.DisplayedValue == 0f, "recovery starts from the depleted level");
        typeof(StaminaHudVisual).GetMethod("AdvancePresentation", Private).Invoke(visual, new object[] { 1f });
        Check(Mathf.Abs(visual.DisplayedValue - .6f) < .001f && fill.enabled, "recovery settles to the supplied stamina value");
        var other = Object.Instantiate(visual.gameObject);
        try
        {
            var second = other.GetComponent<StaminaHudVisual>();
            second.SetValue(.2f);
            var secondFill = (Image)Get(second, "m_energy");
            Check(fill.material != secondFill.material && Mathf.Abs(fill.material.GetFloat("_Fill") - .6f) < .001f &&
                Mathf.Abs(secondFill.material.GetFloat("_Fill") - .2f) < .001f,
                "separate players do not share mutable fill materials");
        }
        finally { Object.DestroyImmediate(other); }
        Check(visual.GetComponentsInChildren<Transform>(true).Length == count, "runtime presentation does not create or rebuild UI hierarchy");
        var before = fill.color;
        view.PresentVehicleMode(true);
        Check(visual.transform.parent.GetComponent<CanvasGroup>().alpha == 0f, "stamina hides with existing vehicle HUD policy");
        view.PresentVehicleMode(false);
        Check(visual.transform.parent.GetComponent<CanvasGroup>().alpha == 1f && fill.color == before,
            "stamina restores after dismounting");
    }

    static void StateSheet(PlayerWeaponHudView view)
    {
        foreach (Transform child in view.transform) child.gameObject.SetActive(child.name == "StaminaPanel");
        var panel = (RectTransform)view.transform.Find("StaminaPanel");
        panel.anchorMin = panel.anchorMax = panel.pivot = new(.5f, .5f);
        panel.anchoredPosition = new(0, 270);
        panel.sizeDelta = new(400, 110);
        panel.localScale = Vector3.one * 2.1f;
        view.m_staminaBar.SetValue(1f);
        AddLabel(view.transform, "FULL", 440);
        for (int i = 0; i < 2; i++)
        {
            var copy = Object.Instantiate(view.m_staminaBar, view.transform, false);
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new(.5f, .5f);
            rect.anchoredPosition = new(0, -40 - i * 310);
            rect.sizeDelta = new(400, 110);
            rect.localScale = Vector3.one * 2.1f;
            copy.SetValue(i == 0 ? .6f : .15f);
            AddLabel(view.transform, i == 0 ? "60% REMAINING" : "LOW", 130 - i * 310);
        }
    }

    static void AddLabel(Transform parent, string value, float y)
    {
        var label = new GameObject(value, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        label.transform.SetParent(parent, false);
        var rect = (RectTransform)label.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new(.5f, .5f);
        rect.anchoredPosition = new(0, y); rect.sizeDelta = new(800, 40);
        var text = label.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 28; text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.text = value;
    }
}
