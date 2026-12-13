using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Read-only batch review of the saved HUD. No author/import/play-mode hooks.
public static class ReviewTruckHealthHud
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly StringBuilder Results = new();
    static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Fields).GetValue(owner);
    static bool HoverboardReview => Pass.StartsWith("Hoverboard");
    static string Pass => Environment.GetEnvironmentVariable("TRUCK_HUD_PASS") ?? "Pass01";
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Results.AppendLine("PASS: " + message);
    }
    public static void Run()
    {
        try
        {
            Results.Clear();
            Render("Normal", 1920, 1080, 1f, false);
            Render("Critical", 1920, 1080, .18f, false);
            Render("Critical-Bright", 1920, 1080, .18f, true);
            if (Pass != "Pass01" && Pass != "Hoverboard01")
            {
                Render("Critical-720p", 1280, 720, .18f, true);
                Render("Normal-Ultrawide", 2560, 1080, .55f, false);
                Render("Critical-4x3", 1440, 1080, 0f, true);
                Render("Threshold", 1920, 1080, .2f, false);
            }
            File.WriteAllText("Logs/TruckHud-" + Pass + "-Checks.txt", Results.ToString());
            if (Pass == "Pass05" || Pass == "Centered03" || Pass == "Hoverboard03")
            {
                if (HoverboardReview) CaptureHoverboardHealthGameplay.Run();
                else CaptureTruckHealthGameplay.Run();
                return;
            }
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText("Logs/TruckHud-" + Pass + "-Checks.txt", Results + "\nFAIL: " + e);
            Debug.LogException(e); EditorApplication.Exit(1);
        }
    }
    static void Render(string state, int width, int height, float fraction, bool bright)
    {
        CapturePlayerWeaponHud.Capture("TruckHud-" + Pass + "-" + state, width, height, view =>
        {
            void Present(bool mounted, float health, float threshold)
            {
                if (HoverboardReview) view.PresentHoverboardHealth(mounted, health, threshold);
                else view.PresentTruckHealth(mounted, health, threshold);
            }
            var truckPanel = Get<GameObject>(view, "m_truckHealthPanel");
            var fill = Get<Image>(Get<PlayerStatusBar>(view, "m_truckHealthBar"), "m_fill");
            var warning = Get<GameObject>(view, "m_truckCriticalWarning");
            Check(!truckPanel.activeSelf, "Saved truck panel starts hidden");
            var groups = view.GetComponentsInChildren<CanvasGroup>(true);
            var before = groups.Select(g => (g, g.alpha, g.interactable, g.blocksRaycasts)).ToArray();
            var hidden = Get<CanvasGroup[]>(view, HoverboardReview ? "m_hideInVehicle" : "m_hideInTruck");
            Check(hidden.Length == 2 && hidden.Any(g => g.name == "Hotbar") && hidden.Any(g => g.name == "StaminaPanel"), "Truck hide list is exactly hotbar and stamina");
            // Verify exact restoration, including non-default Inspector/runtime states.
            hidden[0].alpha = .63f; hidden[0].interactable = false; hidden[0].blocksRaycasts = false;
            view.PresentVehicleMode(true, !HoverboardReview);
            view.PresentVehicleMode(true, !HoverboardReview);
            foreach (var previous in before)
                if (!hidden.Contains(previous.g))
                    Check(previous.g.alpha == previous.alpha && previous.g.interactable == previous.interactable && previous.g.blocksRaycasts == previous.blocksRaycasts, "Truck mode preserves " + previous.g.name);
            Check(hidden.All(g => g.alpha == 0f && !g.interactable && !g.blocksRaycasts), "Truck hides only designated groups");
            view.PresentVehicleMode(false);
            Check(hidden[0].alpha == .63f && !hidden[0].interactable && !hidden[0].blocksRaycasts, "Exit restores previous customized state");
            foreach (var previous in before) { previous.g.alpha=previous.alpha; previous.g.interactable=previous.interactable; previous.g.blocksRaycasts=previous.blocksRaycasts; }
            view.PresentVehicleMode(true, false);
            Check(Get<CanvasGroup[]>(view,"m_hideInVehicle").All(g => g == null || g.alpha == 0), "Existing hoverboard visibility retained");
            view.PresentVehicleMode(true, true);
            foreach (var previous in before)
                if (!hidden.Contains(previous.g)) Check(previous.g.alpha == previous.alpha, "Hoverboard to truck restores " + previous.g.name);
            Present(true, .21f, .2f);
            Check(!warning.activeSelf, "Warning absent above configured threshold");
            Present(true, .2f, .2f);
            Check(warning.activeSelf, "Warning shown at configured threshold");
            Present(true, -.1f, .2f);
            Check(fill.fillAmount == 0, "Health clamps at zero");
            Present(true, 1.5f, .2f);
            Check(fill.fillAmount == 1, "Health clamps at full");
            Present(false, 0, .2f);
            Check(!truckPanel.activeSelf, "Truck panel clears on exit");
            Present(true, fraction, .2f);
            Check(fill.fillAmount == fraction && warning.activeSelf == (fraction <= .2f), "Health and critical state synchronized");
            Check(truckPanel.GetComponentsInChildren<TMPro.TMP_Text>(true).All(t => t.text.Contains("CRITICAL") || t.text == "!"), "No truck title, percentage or numeric label");
            Check(truckPanel.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "Truck decoration cannot intercept gameplay input");
            // Existing visibility is left alone, including ammo and minimap. No forced ammo fixture.
            view.PresentCurrency(0,0);
            view.m_healthText.text="100 / 100";
            view.m_healthBar.SetValue(1f);
            var playerFill = Get<Image>(view.m_healthBar, "m_fill");
            Check(fill.material.shader == playerFill.material.shader, "Truck uses the player health shader");
            Check(fill.material != playerFill.material, "Truck and player health have independent material state");
            Check(Mathf.Approximately(fill.material.GetFloat("_Fill"), fraction), "Shader fill matches truck health");
            Check(Mathf.Approximately(playerFill.material.GetFloat("_Fill"), 1f), "Truck health does not change player shader fill");
            Check(fill.rectTransform.anchorMax == Vector2.one, "Shader receives the full fixed track rather than a resized mesh");
            view.m_deliveryCount.text="0";
            view.m_deliveryEmptyState.SetActive(true);
            view.m_timerPanel.SetActive(false);
            view.m_interactionPrompt.Present("Hold E to Exit",0,1);
        }, (image, view, camera) =>
        {
            var rect = (RectTransform)Get<GameObject>(view, "m_truckHealthPanel").transform;
            var fill = Get<Image>(Get<PlayerStatusBar>(view, "m_truckHealthBar"), "m_fill");
            var centre = rect.TransformPoint(rect.rect.center);
            var fillCentre = fill.rectTransform.TransformPoint(fill.rectTransform.rect.center);
            Check(Vector3.Distance(centre, fillCentre) < .001f, "Truck fill is centered in its housing");
            var warningRect = (RectTransform)Get<GameObject>(view,"m_truckCriticalWarning").transform;
            var warningCorners = new Vector3[4]; warningRect.GetWorldCorners(warningCorners);
            var housingCorners = new Vector3[4]; rect.GetWorldCorners(housingCorners);
            Check(warningCorners[0].y > housingCorners[1].y, "Critical warning is entirely above the housing");
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            foreach(var corner in corners)
            {
                var p=camera.WorldToViewportPoint(corner);
                Check(p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1,"Truck housing inside " + width + "x" + height);
            }
        }, background: bright ? new Color(.8f,.83f,.62f) : new Color(.08f,.13f,.18f));
    }
}
