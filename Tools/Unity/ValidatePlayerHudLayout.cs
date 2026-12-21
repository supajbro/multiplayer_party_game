using System;
using System.IO;
using System.Reflection;
using System.Text;
using CouchGuys.Gameplay.Healing;
using CouchGuys.Gameplay.Weapons;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ValidatePlayerHudLayout
{
    // FishNet makes some synchronized fields public during IL post-processing.
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly StringBuilder Report = new();
    static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("HUD validation: " + message);
        Report.AppendLine("PASS " + message);
    }

    public static void Run()
    {
        Report.Clear();
        CapturePlayerWeaponHud.Capture("ReticleAmmo-Bright", 1920, 1080, view => {
            Set(view, "m_ammoTransitionDuration", 0f);
            ExerciseWeapons(view);
        }, background: new Color(.75f, .78f, .56f), includeReticle: true);
        CapturePlayerWeaponHud.Capture("PlayerWeaponHud-Implemented", 1920, 1080, ExerciseWeapons);
        CapturePlayerWeaponHud.Capture("PlayerWeaponHud-720p", 1280, 720, ReviewCorners, includeReticle: true);
        CapturePlayerWeaponHud.Capture("PlayerWeaponHud-4x3", 1440, 1080, ReviewCorners, includeReticle: true);
        CapturePlayerWeaponHud.Capture("PlayerWeaponHud-Ultrawide", 2560, 1080, ReviewCorners, includeReticle: true);
        CapturePlayerWeaponHud.Capture("PlayerWeaponHud-ActiveDeliveries", 1920, 1080, ActiveDeliveries);
        foreach (float progress in new[] { 0f, .5f, 1f })
            CapturePlayerWeaponHud.Capture("ReticleReload-" + progress.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), 1920, 1080, view => {
                view.m_ammoPanel.SetActive(true);
                view.m_ammoText.GetComponent<CanvasGroup>().alpha = 0;
                var ring = (WeaponReloadRing)Get(view, "m_reloadRing");
                ring.gameObject.SetActive(true); ring.Progress = progress;
                view.m_minimapRoot.gameObject.SetActive(true);
            }, includeReticle: true);
        File.WriteAllText("Logs/PlayerHudLayoutValidation.txt", Report.ToString());
        Debug.Log(Report.ToString());
        EditorApplication.Exit(0);
    }

    static void ReviewCorners(PlayerWeaponHudView view)
    {
        view.m_minimapRoot.gameObject.SetActive(true);
        view.m_ammoPanel.SetActive(true);
        view.m_ammoText.gameObject.SetActive(true);
        view.m_ammoText.text = "6 / 36";
        view.m_ammoText.GetComponent<CanvasGroup>().alpha = 1f;
    }

    static void ExerciseWeapons(PlayerWeaponHudView view)
    {
        Check(view.transform.Find("WeaponPanel/WeaponReadout") == null, "corner ammo capsule removed");
        Check(view.m_ammoText.rectTransform.anchoredPosition == new Vector2(0, -92), "ammo below reticle");
        Check(view.m_minimapRoot.anchorMin == new Vector2(1, 0) && view.m_minimapRoot.pivot == new Vector2(1, 0), "minimap anchored bottom right");
        Check(view.m_grappleChargeSlider != null && Get(view, "m_railgunPanel") is GameObject &&
            Get(view, "m_jetpackFlight") is Image && Get(view, "m_jetpackFuelPercent") is TMPro.TMP_Text,
            "special weapon gauge references preserved");
        Check(view.m_slotIcons.Length == 5 && view.m_slotOutlines.Length == 5, "five saved inventory slots");
        Check(view.m_deliveryDetail.transform.parent == view.m_deliveryTitle.transform.parent,
            "objective heading and description grouped");
        Check(!view.m_deliveryTimerFrame.gameObject.activeSelf, "empty delivery frame hidden by default");
        Set(view, "m_ammoTransitionDuration", 0f);
        int hierarchySize = view.GetComponentsInChildren<Transform>(true).Length;
        var probe = new GameObject("HUD state probe");
        probe.SetActive(false);
        var weapons = probe.AddComponent<PlayerWeaponController>();
        typeof(FishNet.Object.NetworkBehaviour).GetField("_networkObjectCache", Private)
            .SetValue(weapons, probe.GetComponent<FishNet.Object.NetworkObject>());
        var railgunSettings = ScriptableObject.CreateInstance<GnomeRailgunSettings>();
        var jetpackSettings = ScriptableObject.CreateInstance<JetpackSettings>();
        var healing = ScriptableObject.CreateInstance<HealingItemSettings>();
        var catalogue = ScriptableObject.CreateInstance<HealingItemCatalogue>();
        var catalogueField = typeof(HealingItemCatalogue).GetField("s_loaded", BindingFlags.Static | BindingFlags.NonPublic);
        var oldCatalogue = catalogueField.GetValue(null);
        try
        {
            var healingSerialized = new SerializedObject(healing);
            healingSerialized.FindProperty("m_displayName").stringValue = "Health Drink";
            healingSerialized.ApplyModifiedPropertiesWithoutUndo();
            var catalogueSerialized = new SerializedObject(catalogue);
            var items = catalogueSerialized.FindProperty("m_items"); items.arraySize = 1;
            items.GetArrayElementAtIndex(0).objectReferenceValue = healing;
            catalogueSerialized.ApplyModifiedPropertiesWithoutUndo();
            catalogueField.SetValue(null, catalogue);
            typeof(PlayerWeaponController).GetMethod("EnsureWeaponDefinitions", Private).Invoke(weapons, null);
            Set(weapons, "m_railgunSettings", railgunSettings);
            Set(weapons, "m_jetpackSettings", jetpackSettings);
            var selected = (SyncVar<int>)Get(weapons, "m_selectedHotbarSlot");
            var equipped = (SyncVar<int>)Get(weapons, "m_equippedIndex");
            var inventory = (SyncList<int>)Get(weapons, "m_inventory");
            var quantities = (SyncList<int>)Get(weapons, "m_healingQuantities");
            for (int i = 0; i < 5; i++) { inventory.Add(-1); quantities.Add(0); }
            var magazine = (int[])Get(weapons, "m_magazine");
            var reserve = (int[])Get(weapons, "m_reserve");
            void Present(int index)
            {
                inventory[0] = index; selected.Value = 0;
                equipped.Value = index >= 0 && index < 11 && index != 6 ? index : -1;
                view.PresentWeapon(weapons);
            }
            foreach (int index in new[] { 0, 1, 2, 4 })
            {
                magazine[index] = 8; reserve[index] = 24;
                Present(index);
                Check(view.m_ammoText.gameObject.activeSelf && view.m_ammoText.text.StartsWith("8 ") && view.m_ammoText.text.Contains("24"),
                    weapons.EquippedWeaponName + " ammunition updates");
            }
            Present(0);
            Set(weapons, "m_localReloading", true); Set(weapons, "m_localReloadIndex", 0);
            Set(weapons, "m_localReloadDuration", 2f);
            Set(weapons, "m_localReloadCompleteAt", Time.time + 1f);
            view.PresentWeapon(weapons);
            Check(Mathf.Abs(((WeaponReloadRing)Get(view, "m_reloadRing")).Progress - .5f) < .02f &&
                view.m_ammoText.GetComponent<CanvasGroup>().alpha == 0f,
                "reload progress follows weapon timing and hides ammo numbers");
            Check(((WeaponReloadRing)Get(view, "m_reloadRing")).gameObject.activeSelf &&
                ((WeaponReloadRing)Get(view, "m_reloadRing")).rectTransform.anchoredPosition == Vector2.zero,
                "reload ring centred around reticle");
            Set(weapons, "m_localReloading", false);
            magazine[3] = 4200; Present(3);
            Check(view.m_grappleChargeSlider.gameObject.activeSelf, "grapple charge presentation");
            Present(5);
            Check(!view.m_ammoPanel.activeSelf, "melee hides ammunition");
            ((SyncVar<RailgunState>)Get(weapons, "m_railgunState")).Value = new RailgunState { Energy = 80, Heat = .3f };
            Present(10);
            Check(((GameObject)Get(view, "m_railgunPanel")).activeSelf && !view.m_ammoText.gameObject.activeSelf, "railgun energy and heat presentation");
            var panel = (GameObject)Get(view, "m_railgunPanel");
            var countdown = (TMPro.TMP_Text)Get(view, "m_railgunCountdown");
            var energy = (TMPro.TMP_Text)Get(view, "m_railgunEnergyPercent");
            var reserveFill = (Image)Get(view, "m_railgunReserve");
            var pulse = (Image)Get(view, "m_railgunPulse");
            Check(energy.text == "80%" && !countdown.gameObject.activeSelf &&
                Mathf.Approximately(reserveFill.fillAmount, .7f), "energy and remaining thermal capacity");
            Color ready = reserveFill.color;
            var state = (SyncVar<RailgunState>)Get(weapons, "m_railgunState");
            inventory[4] = (int)PlayerWeaponType.Jetpack;
            ((SyncVar<float>)Get(weapons, "m_jetpackFuel")).Value = 18f;
            ((SyncVar<float>)Get(weapons, "m_jetpackCooldown")).Value = 2f;
            state.Value = new RailgunState { Energy = 44, Heat = .67f, Overheated = true };
            view.PresentWeapon(weapons);
            var jetTimer = (TMPro.TMP_Text)Get(view, "m_jetpackCountdown");
            Check(countdown.gameObject.activeSelf && countdown.text == "1.8s" && reserveFill.color != ready &&
                jetTimer.gameObject.activeSelf && jetTimer.text == "2.0s", "independent recovery timers");
            state.Value = new RailgunState { Energy = 0, Heat = 1f, Overheated = true };
            view.PresentWeapon(weapons);
            Check(energy.text == "0%" && !countdown.gameObject.activeSelf && reserveFill.fillAmount == 0f,
                "empty energy takes priority over cooling");
            state.Value = new RailgunState { Energy = 80, Heat = .2f, Firing = true };
            view.PresentWeapon(weapons);
            Check(!countdown.gameObject.activeSelf && reserveFill.color == ready && pulse.gameObject.activeSelf &&
                jetTimer.gameObject.activeSelf, "railgun fires while jetpack cools");
            inventory[4] = -1;
            ((SyncVar<float>)Get(weapons, "m_jetpackCooldown")).Value = 0f;
            Present(6);
            Check(!panel.activeSelf, "switching away hides railgun meters");
            Check(view.m_ammoText.text == "Health Drink  |  Click to use", "healing item name and use prompt");
            Present(-1);
            Check(!view.m_ammoPanel.activeSelf, "empty slot hides stale weapon and ammunition");
            inventory[4] = 100;
            view.PresentWeapon(weapons);
            Check(view.m_ammoPanel.activeSelf && !view.m_ammoText.gameObject.activeSelf && ((GameObject)Get(view, "m_jetpackGauge")).activeSelf,
                "passive jetpack fuel remains visible with an empty selected slot");
            ((SyncVar<float>)Get(weapons, "m_jetpackFuel")).Value = 12f;
            Present(100);
            Check(!view.m_ammoText.gameObject.activeSelf, "selected jetpack uses its saved fuel gauge");
            inventory[4] = -1;
            Present(4);
            view.PresentVehicleMode(true);
            Check(view.m_ammoPanel.GetComponent<CanvasGroup>().alpha == 0f, "weapon panel hides while mounted");
            view.PresentVehicleMode(false);
            Check(view.m_ammoPanel.GetComponent<CanvasGroup>().alpha == 1f, "weapon panel restores after dismounting");
            for (int i = 0; i < 5; i++) view.PresentHotbar(i);
            Check(view.GetComponentsInChildren<Transform>(true).Length == hierarchySize,
                "presentation uses the saved hierarchy without creating UI objects");
            Set(view, "m_highlightAnimationDuration", 0f);
            view.PresentHotbar(0);
            Present(0);
            view.m_minimapRoot.gameObject.SetActive(true);
        }
        finally
        {
            catalogueField.SetValue(null, oldCatalogue);
            Object.DestroyImmediate(probe);
            Object.DestroyImmediate(railgunSettings); Object.DestroyImmediate(jetpackSettings);
            Object.DestroyImmediate(healing); Object.DestroyImmediate(catalogue);
        }
    }

    static void ActiveDeliveries(PlayerWeaponHudView view)
    {
        view.m_deliveryTimerFrame.gameObject.SetActive(true);
        view.m_deliveryTimerFrame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 280);
        view.m_deliveryCount.text = "2";
        view.m_deliveryTitle.text = "Delivery 01";
        view.m_deliveryDetail.text = "Take couch to Sunnyvale Apartments";
        view.m_deliveryDistance.text = "240 m";
        for (int i = 0; i < 2; i++)
        {
            var row = Object.Instantiate(view.m_deliveryTimerTemplate, view.m_deliveryTimerContent, false);
            row.Bind(i + 1, "STANDARD 0" + (i + 1));
            row.Present(view, 120 - i * 30, 180, i == 0);
            ((RectTransform)row.transform).anchoredPosition = new(0, -i * 100);
            row.gameObject.SetActive(true);
        }
        view.m_minimapRoot.gameObject.SetActive(true);
    }
}
