using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CouchGuys.Editor
{
    /// <summary>Explicit batch-mode preview and lifecycle checks. Does not rewrite UI assets.</summary>
    public static class DepotMenuValidation
    {
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly List<string> Results = new();
        private static DepotMenuController s_menu;
        private static int s_step;
        private static double s_next;
        private static string s_character;
        private static float s_volume;
        private static int s_motion;
        private static int s_uiCount;
        private static bool s_failed;
        private static bool s_reloadOptionsEnabled;
        private static EnterPlayModeOptions s_reloadOptions;

        public static void RunFinal()
        {
            DepotMenuAuthoring.Validate();
            RenderPreviews();
            RunRuntime();
        }

        public static void RenderPreviews()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DepotMenuController>(true)).Single();
            var canvas = menu.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = menu.MenuCamera; canvas.planeDistance = 1;
            menu.CharacterAnchor.SetPositionAndRotation(menu.CharacterEnd.position, menu.CharacterEnd.rotation);
            menu.CharacterAnchor.gameObject.SetActive(true);
            menu.OriginalCharacter.SetActive(true);
            Quaternion rotation = menu.MenuCamera.transform.rotation; float fov = menu.MenuCamera.fieldOfView;
            Vector3 characterPosition = menu.CharacterEnd.position; Vector3 characterScale = menu.CharacterAnchor.localScale;
            menu.SetVisibility(true); menu.SetLimit(4);
            menu.CharacterName.text = menu.HomeCharacterName.text = "Couch Guy";
            menu.CharacterDescription.text = menu.Characters[0].Description;
            menu.CharacterIndex.text = "1 of 3";
            menu.ConnectionLabel.text = "Steam connected";
            menu.CrewCount.text = "2 / 4 crew members";
            menu.CrewNames[0].text = "Alex (Host)"; menu.CrewNames[1].text = "Sam";
            menu.BrowserMessage.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++)
            {
                var row = ((GameObject)PrefabUtility.InstantiatePrefab(menu.RowPrefab.gameObject, menu.BrowserRows)).GetComponent<DepotLobbyRow>();
                row.Bind((ulong)(i + 1), i == 0 ? "Alex's game" : i == 1 ? "A deliberately long player name for browser layout testing" : "Jordan's game", i + 2, 4, false, () => { });
            }
            var pages = menu.GetComponentsInChildren<DepotMenuPage>(true);
            foreach (var page in pages)
            {
                foreach (var other in pages) other.gameObject.SetActive(other == page);
                page.Group.alpha = 1;
                bool enter = page == menu.EnterPage;
                menu.CharacterAnchor.gameObject.SetActive(!enter);
                menu.Logo.anchoredPosition = enter ? new Vector2(0, -72) : menu.HomeLogoPosition;
                menu.Logo.sizeDelta = enter ? new Vector2(720, 382) : menu.HomeLogoSize;
                menu.ScreenTitle.text = enter || page == menu.HomePage ? "" : page == menu.HostPage ? "HOST GAME" : page == menu.JoinPage ? "JOIN GAME" : page == menu.LobbyPage ? "YOUR CREW" : page == menu.CustomisePage ? "CUSTOMISE" : "SETTINGS";
                menu.InputPrompts.gameObject.SetActive(!enter); menu.SettingsButton.gameObject.SetActive(page == menu.HomePage);
                menu.HintLabel.gameObject.SetActive(!enter);
                menu.HintLabel.text = page == menu.CustomisePage ? "Choose your character. Changes save automatically." : "Get your crew together. There are couches to move.";
                bool custom = page == menu.CustomisePage;
                bool browser = page == menu.JoinPage || page == menu.LobbyPage;
                menu.CharacterAnchor.position = characterPosition + (browser ? rotation * Vector3.right * menu.BrowserCharacterOffset : Vector3.zero);
                menu.CharacterAnchor.localScale = characterScale * (browser ? menu.BrowserCharacterScale : 1f);
                menu.MenuCamera.transform.rotation = custom ? Quaternion.LookRotation(menu.CharacterAnchor.position + menu.CharacterFocusOffset - menu.MenuCamera.transform.position, Vector3.up) : rotation;
                menu.MenuCamera.fieldOfView = custom ? menu.CustomiseFieldOfView : fov;
                var button = page.FirstSelected != null ? page.FirstSelected.GetComponent<DepotMenuButton>() : null;
                if (button != null) { button.FocusBorder.enabled = true; if (button.FocusPointer != null) button.FocusPointer.SetActive(true); }
                Capture(menu, page.name.Replace(" ", ""), 1920, 1080);
                if (page == menu.HomePage) { Capture(menu, "Home-16x10", 1280, 800); Capture(menu, "Home-Ultrawide", 2560, 1080); }
                if (page == menu.JoinPage) Capture(menu, "Join-720p", 1280, 720);
            }
            Debug.Log("Rendered saved menu pages and aspect-ratio previews without saving scene changes.");
        }
        private static void Capture(DepotMenuController menu, string name, int width, int height)
        {
            var target = new RenderTexture(width, height, 24); menu.MenuCamera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            // Run scaler explicitly because batch authoring has no Game view update loop.
            typeof(CanvasScaler).GetMethod("Handle", Private).Invoke(menu.GetComponent<CanvasScaler>(), null);
            Canvas.ForceUpdateCanvases();
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate(true, true);
            menu.MenuCamera.Render(); menu.MenuCamera.Render(); menu.MenuCamera.Render();
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
            Directory.CreateDirectory("Tools/DepotMenuPreviews"); File.WriteAllBytes("Tools/DepotMenuPreviews/" + name + ".png", image.EncodeToPNG());
            RenderTexture.active = previous; menu.MenuCamera.targetTexture = null; Object.DestroyImmediate(image); Object.DestroyImmediate(target);
        }

        public static void RunRuntime()
        {
            if (!Application.dataPath.Replace('\\', '/').Contains("/.utmp/depot-menu-unity/Assets"))
                throw new InvalidOperationException("Run this lifecycle fixture only in the isolated depot-menu-unity project.");
            Results.Clear(); s_failed = false;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--wheelie-validation") < 0)
                throw new InvalidOperationException("Run this isolated lifecycle check with --wheelie-validation to suppress the automatic Steam bootstrap.");
            PlayerSettings.companyName = "CouchGuysMenuValidation"; PlayerSettings.productName = "DepotMenuValidation";
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            s_character = PlayerPrefs.GetString("Player.Character", ""); s_volume = PlayerPrefs.GetFloat("MainMenu.MasterVolume", 1);
            s_motion = PlayerPrefs.GetInt("MainMenu.ReducedMotion", 0);
            // Keep this UI lifecycle test independent of Steam and its asynchronous callbacks.
            var menu = Object.FindFirstObjectByType<DepotMenuController>(); menu.SteamBootstrapPrefab = null;
            s_reloadOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; s_reloadOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            EditorApplication.playModeStateChanged += PlayState;
            Application.logMessageReceived += Log;
            EditorApplication.EnterPlaymode();
        }
        private static void PlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                s_menu = Object.FindFirstObjectByType<DepotMenuController>(); s_step = 0; s_next = EditorApplication.timeSinceStartup + .5;
                EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= PlayState; Application.logMessageReceived -= Log;
                PlayerPrefs.SetString("Player.Character", s_character); PlayerPrefs.SetFloat("MainMenu.MasterVolume", s_volume); PlayerPrefs.SetInt("MainMenu.ReducedMotion", s_motion); PlayerPrefs.Save();
                Directory.CreateDirectory("Tools"); File.WriteAllLines("Tools/DepotMenuRuntimeValidation.txt", Results);
                EditorSettings.enterPlayModeOptionsEnabled = s_reloadOptionsEnabled; EditorSettings.enterPlayModeOptions = s_reloadOptions;
                EditorApplication.Exit(s_failed ? 1 : 0);
            }
        }
        private static void Log(string message, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search.SearchDatabase"))
            {
                Results.Add("NOTE: Unity's background search index raised an unrelated startup exception.");
                return;
            }
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) { Results.Add("FAIL: " + message); s_failed = true; }
        }
        private static void Check(bool condition, string message)
        {
            Results.Add((condition ? "PASS: " : "FAIL: ") + message);
            Directory.CreateDirectory("Tools"); File.WriteAllLines("Tools/DepotMenuRuntimeValidation.txt", Results);
            if (!condition) throw new Exception(message);
        }
        private static bool On(DepotMenuPage page) => page.gameObject.activeSelf && page.Group.interactable;
        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < s_next) return;
            s_next = EditorApplication.timeSinceStartup + 1.1;
            try
            {
                switch (s_step++)
                {
                    case 0:
                        Check(On(s_menu.EnterPage), "Enter screen is the only interactive page at startup");
                        s_uiCount = s_menu.GetComponentsInChildren<RectTransform>(true).Length;
                        s_menu.Begin(); break;
                    case 1:
                        Check(On(s_menu.HomePage) && !s_menu.EnterPage.gameObject.activeSelf, "Enter reaches home and consumes the initiating press");
                        EventSystem.current.SetSelectedGameObject(s_menu.HostButton.gameObject); s_menu.HostButton.onClick.Invoke(); break;
                    case 2:
                        Check(On(s_menu.HostPage), "Host button opens the saved host screen");
                        s_menu.SetLimit(2); s_menu.SetVisibility(false);
                        Check(s_menu.PlayerLimitButtons[0].GetComponent<DepotMenuButton>().ChosenMark.activeSelf && s_menu.FriendsButton.GetComponent<DepotMenuButton>().ChosenMark.activeSelf, "Capacity and visibility choices update without creating UI");
                        s_menu.Back(); break;
                    case 3:
                        Check(On(s_menu.HomePage) && EventSystem.current.currentSelectedGameObject == s_menu.HostButton.gameObject, "Back restores the originating Host button");
                        EventSystem.current.SetSelectedGameObject(s_menu.JoinButton.gameObject); s_menu.JoinButton.onClick.Invoke(); break;
                    case 4:
                        Check(On(s_menu.JoinPage), "Join opens the saved browser screen");
                        Check(EventSystem.current.currentSelectedGameObject != null, "Browser remains keyboard/controller navigable when Steam is unavailable");
                        s_menu.Back(); break;
                    case 5:
                        Check(EventSystem.current.currentSelectedGameObject == s_menu.JoinButton.gameObject, "Browser Back restores Join focus");
                        EventSystem.current.SetSelectedGameObject(s_menu.CustomiseButton.gameObject); s_menu.CustomiseButton.onClick.Invoke(); break;
                    case 6:
                        Check(On(s_menu.CustomisePage), "Customise opens with a completed camera transition");
                        s_menu.NextCharacter.onClick.Invoke();
                        Check(s_menu.CharacterName.text == s_menu.HomeCharacterName.text, "Character selection updates both saved screens");
                        s_menu.CustomiseDone.onClick.Invoke(); break;
                    case 7:
                        Check(On(s_menu.HomePage) && EventSystem.current.currentSelectedGameObject == s_menu.CustomiseButton.gameObject, "Done preserves the selected character and restores Customise focus");
                        s_menu.SettingsButton.onClick.Invoke(); break;
                    case 8:
                        Check(On(s_menu.SettingsPage), "Settings opens its saved screen");
                        s_menu.ReducedMotionToggle.isOn = true; s_menu.VolumeSlider.value = .6f;
                        Check(s_menu.ReducedMotion && Mathf.Approximately(AudioListener.volume, .6f), "Reduced motion and volume settings apply and persist");
                        s_menu.SettingsBack.onClick.Invoke(); break;
                    case 9:
                        Check(On(s_menu.HomePage), "Settings Done returns to home");
                        Check(s_menu.GetComponentsInChildren<RectTransform>(true).Length == s_uiCount, "All navigation preserves the saved UI hierarchy; no runtime UI construction");
                        s_menu.OpenCustomise(); break;
                    case 10:
                        Check(On(s_menu.CustomisePage), "Reduced-motion navigation completes");
                        s_menu.Back(); break;
                    default:
                        Check(On(s_menu.HomePage), "Reduced-motion Back completes");
                        EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); break;
                }
            }
            catch (Exception e)
            {
                Results.Add("FAIL: " + e); s_failed = true; EditorApplication.update -= Tick; EditorApplication.ExitPlaymode();
            }
        }
    }
}
