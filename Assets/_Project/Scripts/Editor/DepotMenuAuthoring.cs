using System;
using System.IO;
using System.Linq;
using CouchGuys.Player;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CouchGuys.Editor
{
    /// <summary>Explicit installation only. No import, reload or Play-mode hooks.</summary>
    public static class DepotMenuAuthoring
    {
        public const string Folder = "Assets/_Project/Prefabs/UI/DepotMenu";
        public const string RootPath = Folder + "/DepotMenuUI.prefab";
        private static readonly Color Navy = new Color32(20, 41, 54, 255);
        private static readonly Color Cream = new Color32(255, 243, 216, 255);
        private static readonly Color Cyan = new Color32(89, 220, 255, 255);
        private static readonly Color Amber = new Color32(255, 191, 71, 255);
        private static TMP_FontAsset s_body, s_heading;
        private static GameObject s_button, s_panel;

        [MenuItem("Couch Guys/Main Menu/Install Connected Depot Menu (Once)")]
        public static void Install()
        {
            if (File.Exists(RootPath)) throw new InvalidOperationException("Depot menu already exists. Edit the saved prefabs; installation never overwrites them.");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            s_body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
            s_heading = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
            if (s_body == null || s_heading == null) throw new Exception("Existing Barlow fonts are required.");
            BuildControls();
            var root = Rect("Depot Menu UI", null, 0, 0, 1920, 1080).gameObject;
            var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();
            var controller = root.AddComponent<DepotMenuController>();
            var audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 0;
            controller.UiAudio = audio;
            controller.ConfirmClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/UI/floraphonic-casual-click-pop-ui-5-262124.mp3");
            controller.Characters = AssetDatabase.LoadAssetAtPath<PlayerCharacterCatalog>("Assets/_Project/Resources/PlayerCharacters.asset");
            controller.SteamBootstrapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SteamMultiplayerBootstrap.prefab");
            var dim = Rect("Backdrop contrast", root.transform, 0, 0, 0, 0); Stretch(dim);
            var image = dim.gameObject.AddComponent<Image>(); image.color = new Color(0, .025f, .045f, .20f); image.raycastTarget = false;
            var safe = Rect("Safe Area", root.transform, 0, 0, 0, 0); Stretch(safe); safe.anchorMin = new Vector2(.05f, .05f); safe.anchorMax = new Vector2(.95f, .95f);

            controller.EnterPage = Page("Enter", safe);
            var enter = controller.EnterPage.transform;
            Text(enter, "Depot label", "COUCH GUYS  /  DELIVERY DEPOT", 0, 505, 780, 44, 28);
            controller.EnterPrompt = Text(enter, "Enter prompt", "Press any key or click to start", 0, 565, 780, 60, 38, true);
            Text(enter, "Enter caption", "Clock in. Team up. Move couches.", 0, 646, 780, 48, 30);

            controller.HomePage = Page("Home", safe);
            var home = controller.HomePage.transform;
            Panel(home, "Home terminal", 0, 285, 660, 500);
            Text(home, "Terminal heading", "READY FOR YOUR NEXT SHIFT?", 32, 311, 596, 42, 28);
            controller.HostButton = Button(home, "Host Game", 32, 377, 596, 102, "Create a lobby and invite your crew.", true);
            controller.JoinButton = Button(home, "Join Game", 32, 499, 596, 102, "Find an available public lobby.");
            controller.CustomiseButton = Button(home, "Customise", 32, 643, 596, 92, "Choose your character.");
            controller.HomeCharacterName = Text(home, "Selected character", "Couch Guy", 870, 400, 610, 48, 32, true, TextAlignmentOptions.Center);
            controller.HomeCharacterName.rectTransform.anchorMin = controller.HomeCharacterName.rectTransform.anchorMax = new Vector2(.5f, 1);
            controller.HomeCharacterName.rectTransform.pivot = new Vector2(.5f, 1);
            controller.HomeCharacterName.rectTransform.anchoredPosition = new Vector2(240, -400);
            controller.HomePage.FirstSelected = controller.HostButton;

            controller.HostPage = Page("Host", safe);
            var host = controller.HostPage.transform;
            Panel(host, "Host terminal", 0, 285, 720, 594);
            Text(host, "Visibility heading", "VISIBILITY", 32, 310, 650, 42, 28);
            controller.PublicButton = Button(host, "Public", 32, 368, 314, 88, "Anyone can find your lobby in the public browser.");
            controller.FriendsButton = Button(host, "Friends Only", 370, 368, 318, 88, "Friends can join through Steam or accept an invitation.");
            controller.VisibilityDescription = Text(host, "Visibility description", "", 32, 472, 656, 76, 28);
            Text(host, "Capacity heading", "CREW SIZE", 32, 554, 656, 42, 28);
            controller.PlayerLimitButtons = new Button[3];
            for (int i = 0; i < 3; i++) controller.PlayerLimitButtons[i] = Button(host, (i + 2).ToString(), 32 + i * 224, 612, 208, 82, $"Allow up to {i + 2} crew members.");
            controller.CreateButton = Button(host, "Create Lobby", 32, 738, 656, 104, "Create the lobby. You can invite friends before starting.", true);
            controller.CreateLabel = controller.CreateButton.GetComponent<DepotMenuButton>().Label;
            controller.HostBack = Button(host, "Back", 800, 205, 210, 64, "Return to the main menu.");
            controller.HostPage.FirstSelected = controller.PublicButton;

            controller.JoinPage = Page("Join", safe);
            var join = controller.JoinPage.transform;
            Panel(join, "Browser terminal", 0, 285, 1180, 580);
            Text(join, "Host column", "HOST", 32, 315, 650, 42, 28);
            Text(join, "Players column", "PLAYERS", 724, 315, 180, 42, 28, false, TextAlignmentOptions.Center);
            var viewport = Rect("Lobby viewport", join, 24, 377, 1132, 346);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportImage = viewport.gameObject.AddComponent<Image>(); viewportImage.color = new Color(0, 0, 0, .01f);
            var content = Rect("Saved lobby row instances", viewport, 0, 0, 0, 0);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 12; layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            controller.BrowserRows = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40;
            controller.BrowserScroll = scroll;
            controller.RowPrefab = BuildRow();
            controller.BrowserMessage = Text(join, "Browser state", "Finding public games...", 90, 454, 980, 150, 32, false, TextAlignmentOptions.Center);
            controller.RefreshButton = Button(join, "Refresh", 32, 757, 420, 80, "Search for available public games again.");
            controller.BrowserHostButton = Button(join, "Host Game", 728, 757, 420, 80, "Create your own lobby.");
            controller.JoinBack = Button(join, "Back", 1230, 205, 210, 64, "Return to the main menu.");
            controller.JoinPage.FirstSelected = controller.RefreshButton;

            controller.LobbyPage = Page("Crew Lobby", safe);
            var lobby = controller.LobbyPage.transform;
            Panel(lobby, "Crew terminal", 0, 285, 900, 594);
            controller.CrewCount = Text(lobby, "Crew count", "1 / 4 crew members", 32, 310, 836, 48, 32, true);
            controller.CrewNames = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                Panel(lobby, "Crew slot " + (i + 1), 32, 381 + i * 66, 836, 58);
                controller.CrewNames[i] = Text(lobby, "Crew name " + (i + 1), "Waiting for a crew member...", 56, 387 + i * 66, 788, 46, 30);
            }
            controller.LobbyMessage = Text(lobby, "Lobby message", "Invite your friends, then start when your crew is ready.", 32, 657, 836, 64, 28);
            controller.InviteButton = Button(lobby, "Invite Friends", 32, 753, 370, 88, "Open the Steam friend invitation overlay.");
            controller.StartButton = Button(lobby, "Start Game", 434, 753, 434, 88, "Start the delivery shift with your current crew.", true);
            controller.LeaveButton = Button(lobby, "Leave Lobby", 1000, 205, 270, 64, "Leave this crew and return to the main menu.");
            controller.LobbyPage.FirstSelected = controller.InviteButton;

            controller.CustomisePage = Page("Customise", safe);
            var customise = controller.CustomisePage.transform;
            Panel(customise, "Character card", 0, 325, 550, 470);
            Text(customise, "Character heading", "MEET YOUR MOVER", 32, 355, 486, 44, 28);
            controller.CharacterName = Text(customise, "Character name", "Couch Guy", 32, 425, 486, 75, 52, true);
            controller.CharacterDescription = Text(customise, "Character description", "", 32, 515, 486, 100, 30);
            controller.CharacterIndex = Text(customise, "Character index", "1 of 3", 32, 642, 486, 44, 28);
            Text(customise, "Autosave message", "Changes saved automatically", 32, 714, 486, 44, 26);
            controller.PreviousCharacter = Button(customise, "<", -262, 620, 96, 96, "Preview the previous character.");
            controller.NextCharacter = Button(customise, ">", 168, 620, 96, 96, "Preview the next character.");
            ((RectTransform)controller.PreviousCharacter.transform).anchorMin = ((RectTransform)controller.PreviousCharacter.transform).anchorMax = new Vector2(.5f, 1);
            ((RectTransform)controller.NextCharacter.transform).anchorMin = ((RectTransform)controller.NextCharacter.transform).anchorMax = new Vector2(.5f, 1);
            controller.PreviousCharacter.GetComponent<DepotMenuButton>().FocusPointer = null;
            controller.NextCharacter.GetComponent<DepotMenuButton>().FocusPointer = null;
            controller.CustomiseDone = Button(customise, "Done", 0, 815, 550, 72, "Return to the depot with this character.", true);
            controller.CustomisePage.FirstSelected = controller.NextCharacter;

            controller.SettingsPage = Page("Settings", safe);
            var settings = controller.SettingsPage.transform;
            Panel(settings, "Settings terminal", 0, 285, 720, 510);
            Text(settings, "Volume heading", "MASTER VOLUME", 32, 317, 656, 44, 28);
            controller.VolumeSlider = BuildSlider(settings, 32, 397, 656);
            controller.ReducedMotionToggle = BuildToggle(settings, 32, 519, 656);
            Text(settings, "Motion explanation", "Use short fades instead of camera travel and animated button movement.", 32, 623, 656, 100, 28);
            controller.SettingsBack = Button(settings, "Done", 0, 815, 550, 72, "Save settings and return to the depot.", true);
            controller.SettingsPage.FirstSelected = controller.VolumeSlider;

            // Shared chrome renders above pages; all geometry is saved with this prefab.
            var logo = Rect("Couch Guys Logo", safe, 0, 72, 720, 382);
            var logoImage = logo.gameObject.AddComponent<Image>(); logoImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Logo/couch-guys-1024.png"); logoImage.preserveAspect = true; logoImage.raycastTarget = false;
            controller.Logo = logo; controller.HomeLogoPosition = new Vector2(0, -8); controller.HomeLogoSize = new Vector2(370, 196);
            controller.ScreenTitle = Text(safe, "Screen title", "", 0, 202, 1150, 72, 60, true);
            controller.SettingsButton = Button(safe, "Settings", 1498, 10, 230, 72, "Adjust volume and menu motion.");
            var settingsRect = (RectTransform)controller.SettingsButton.transform;
            settingsRect.anchorMin = settingsRect.anchorMax = settingsRect.pivot = Vector2.one;
            settingsRect.anchoredPosition = new Vector2(0, -10);
            controller.HintLabel = Text(safe, "Context hint", "Get your crew together.", 0, 1014, 1180, 40, 26);
            controller.InputPrompts = Text(safe, "Input prompts", "Arrow keys  Navigate     Enter  Confirm     Esc  Back", 0, 970, 1180, 40, 26);
            controller.InputPrompts.gameObject.SetActive(false);
            controller.ConnectionLabel = Text(safe, "Connection status", "Connecting to Steam...", 1210, 916, 518, 104, 26, false, TextAlignmentOptions.BottomRight);
            // Footer anchors remain inside the safe area regardless of aspect ratio.
            Bottom(controller.HintLabel.rectTransform, 0, 0, 1180, 36);
            Bottom(controller.InputPrompts.rectTransform, 0, 40, 1180, 36);
            Bottom(controller.ConnectionLabel.rectTransform, -518, 0, 518, 104, true);
            var events = new GameObject("Menu Event System", typeof(EventSystem), typeof(InputSystemUIInputModule)); events.transform.SetParent(root.transform, false);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            events.GetComponent<EventSystem>().sendNavigationEvents = true;

            // Save each screen independently, then nest its prefab instance into the root.
            // Saving the connected hierarchy remaps all controller references automatically.
            foreach (var page in new[] { controller.EnterPage, controller.HomePage, controller.HostPage, controller.JoinPage, controller.LobbyPage, controller.CustomisePage, controller.SettingsPage })
            {
                RecordOverrides(page.gameObject);
                PrefabUtility.SaveAsPrefabAssetAndConnect(page.gameObject, Folder + "/" + page.name.Replace(" ", "") + "Screen.prefab", InteractionMode.AutomatedAction);
                page.gameObject.SetActive(page == controller.EnterPage);
            }
            RecordOverrides(root);
            PrefabUtility.SaveAsPrefabAsset(root, RootPath);
            Object.DestroyImmediate(root);
            InstallScene(); AssetDatabase.SaveAssets(); Validate();
        }

        private static void BuildControls()
        {
            var panel = Rect("Depot panel", null, 0, 0, 660, 500).gameObject;
            panel.AddComponent<CanvasRenderer>();
            var graphic = panel.AddComponent<TerminalScreenGraphic>(); graphic.color = Navy; graphic.raycastTarget = false;
            Radius(graphic, 24);
            s_panel = PrefabUtility.SaveAsPrefabAsset(panel, Folder + "/DepotPanel.prefab"); Object.DestroyImmediate(panel);
            var button = Rect("Depot action", null, 0, 0, 596, 102).gameObject;
            var focus = Rect("Cyan focus border", button.transform, 0, 0, 0, 0); Stretch(focus);
            focus.gameObject.AddComponent<CanvasRenderer>();
            var border = focus.gameObject.AddComponent<TerminalScreenGraphic>(); border.color = Cyan; border.raycastTarget = false; Radius(border, 20); border.enabled = false;
            var body = Rect("Button face", button.transform, 0, 0, 0, 0); Stretch(body, 4);
            body.gameObject.AddComponent<CanvasRenderer>();
            var surface = body.gameObject.AddComponent<TerminalScreenGraphic>(); surface.color = new Color32(37, 65, 81, 255); Radius(surface, 16);
            var control = button.AddComponent<Button>(); control.targetGraphic = surface;
            ColorBlock colors = control.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f); colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.75f, .75f, .75f); colors.disabledColor = new Color(.45f, .45f, .45f, .7f); colors.fadeDuration = .1f; control.colors = colors;
            var label = Text(button.transform, "Label", "Action", 44, 8, 508, 86, 38, true, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 22);
            var pointer = Text(button.transform, "Focus pointer", ">", 10, 22, 26, 58, 32, true); pointer.gameObject.SetActive(false);
            var chosen = Text(button.transform, "Chosen mark", "*", 0, 0, 32, 44, 32, true);
            chosen.rectTransform.anchorMin = chosen.rectTransform.anchorMax = new Vector2(1, .5f); chosen.rectTransform.pivot = new Vector2(1, .5f); chosen.rectTransform.anchoredPosition = new Vector2(-14, 0); chosen.gameObject.SetActive(false);
            var feedback = button.AddComponent<DepotMenuButton>(); feedback.Label = label; feedback.FocusBorder = border; feedback.FocusPointer = pointer.gameObject; feedback.ChosenMark = chosen.gameObject;
            s_button = PrefabUtility.SaveAsPrefabAsset(button, Folder + "/DepotActionButton.prefab"); Object.DestroyImmediate(button);
        }
        private static DepotLobbyRow BuildRow()
        {
            var root = Rect("Lobby row", null, 0, 0, 1132, 88).gameObject;
            root.AddComponent<LayoutElement>().preferredHeight = 88;
            var row = root.AddComponent<DepotLobbyRow>();
            Panel(root.transform, "Row backing", 0, 0, 1132, 88);
            row.HostName = Text(root.transform, "Host name", "Alex's game", 24, 16, 650, 56, 32);
            row.HostName.overflowMode = TextOverflowModes.Ellipsis; row.HostName.textWrappingMode = TextWrappingModes.NoWrap; row.HostName.richText = false;
            row.PlayerCount = Text(root.transform, "Player count", "2 / 4", 700, 16, 180, 56, 30, false, TextAlignmentOptions.Center);
            row.JoinButton = Button(root.transform, "Join", 914, 6, 204, 76, "Join this crew.", true);
            row.ActionLabel = row.JoinButton.GetComponent<DepotMenuButton>().Label;
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/DepotLobbyRow.prefab").GetComponent<DepotLobbyRow>(); Object.DestroyImmediate(root); return saved;
        }
        private static Slider BuildSlider(Transform parent, float x, float y, float width)
        {
            var rect = Rect("Master Volume", parent, x, y, width, 70);
            var slider = rect.gameObject.AddComponent<Slider>(); slider.minValue = 0; slider.maxValue = 1; slider.value = 1;
            var track = Rect("Track", rect, 0, 27, width, 16); var bg = track.gameObject.AddComponent<Image>(); bg.color = new Color32(55, 79, 93, 255);
            var fillArea = Rect("Fill area", rect, 12, 27, width - 24, 16);
            var fill = Rect("Fill", fillArea, 0, 0, 0, 0); Stretch(fill); fill.gameObject.AddComponent<Image>().color = Cyan;
            var handleArea = Rect("Handle area", rect, 12, 0, width - 24, 70);
            var handle = Rect("Handle", handleArea, 0, 0, 28, 62); handle.anchorMin = new Vector2(0, .5f); handle.anchorMax = new Vector2(0, .5f); handle.pivot = new Vector2(.5f, .5f); handle.anchoredPosition = Vector2.zero;
            handle.gameObject.AddComponent<CanvasRenderer>();
            var handleGraphic = handle.gameObject.AddComponent<TerminalScreenGraphic>(); handleGraphic.color = Cream; Radius(handleGraphic, 8);
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handleGraphic;
            return slider;
        }
        private static Toggle BuildToggle(Transform parent, float x, float y, float width)
        {
            var rect = Rect("Reduced Motion", parent, x, y, width, 76);
            var toggle = rect.gameObject.AddComponent<Toggle>();
            var box = Rect("Toggle box", rect, 0, 0, 76, 76); box.gameObject.AddComponent<CanvasRenderer>(); var bg = box.gameObject.AddComponent<TerminalScreenGraphic>(); bg.color = new Color32(55, 79, 93, 255); Radius(bg, 14);
            var mark = Text(box, "Check", "X", 6, 5, 64, 64, 38, true, TextAlignmentOptions.Center); mark.color = Cyan;
            toggle.targetGraphic = bg; toggle.graphic = mark;
            Text(rect, "Label", "Reduced motion", 100, 7, width - 100, 62, 36);
            return toggle;
        }
        private static DepotMenuPage Page(string name, Transform parent)
        {
            var rect = Rect(name, parent, 0, 0, 0, 0); Stretch(rect);
            var page = rect.gameObject.AddComponent<DepotMenuPage>(); page.Group = rect.gameObject.AddComponent<CanvasGroup>(); return page;
        }
        private static Button Button(Transform parent, string label, float x, float y, float w, float h, string hint, bool primary = false)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(s_button, parent);
            root.name = label; Place((RectTransform)root.transform, x, y, w, h);
            var feedback = root.GetComponent<DepotMenuButton>(); feedback.Label.text = label; feedback.Hint = hint;
            if (h < 90) feedback.Label.fontSize = 30;
            if (primary)
            {
                root.transform.Find("Button face").GetComponent<TerminalScreenGraphic>().color = Amber;
                feedback.Label.color = Navy;
            }
            return root.GetComponent<Button>();
        }
        private static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(s_panel, parent); root.name = name;
            var rect = (RectTransform)root.transform; Place(rect, x, y, w, h); return rect;
        }
        private static TMP_Text Text(Transform parent, string name, string content, float x, float y, float w, float h, float size, bool heading = false, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var rect = Rect(name, parent, x, y, w, h); var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = heading ? s_heading : s_body; text.text = content; text.fontSize = size; text.enableAutoSizing = false;
            text.color = Cream; text.alignment = alignment; text.raycastTarget = false; return text;
        }
        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); if (parent != null) rect.SetParent(parent, false); Place(rect, x, y, w, h); return rect;
        }
        private static void Place(RectTransform rect, float x, float y, float w, float h)
        { rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h); }
        private static void Stretch(RectTransform rect, float inset = 0)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f); rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset; }
        private static void Bottom(RectTransform rect, float x, float y, float w, float h, bool right = false)
        { rect.anchorMin = rect.anchorMax = new Vector2(right ? 1 : 0, 0); rect.pivot = Vector2.zero; rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(w, h); }
        private static void Radius(TerminalScreenGraphic graphic, float radius)
        { var so = new SerializedObject(graphic); so.FindProperty("m_cornerRadius").floatValue = radius; so.ApplyModifiedPropertiesWithoutUndo(); }
        private static void RecordOverrides(GameObject root)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(transform.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);
                foreach (var component in transform.GetComponents<Component>())
                    if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        }

        private static void InstallScene()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var intro = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuIntro>(true)).Single();
            var source = new SerializedObject(intro);
            T Read<T>(string field) where T : Object => source.FindProperty(field).objectReferenceValue as T;
            var camera = Read<Camera>("m_menuCamera"); var anchor = Read<Transform>("m_robotAnchor");
            var start = Read<Transform>("m_robotStart"); var end = Read<Transform>("m_robotEnd"); var animator = Read<Animator>("m_robotAnimator");
            var canvas = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).First(c => c.name == "Main Menu Canvas");
            Object.DestroyImmediate(canvas.gameObject);
            // Retire the old scene controllers; their saved UI assets remain untouched.
            var managerRoot = intro.gameObject; Object.DestroyImmediate(managerRoot);
            foreach (var e in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).ToArray()) Object.DestroyImmediate(e.gameObject);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RootPath), scene);
            var controller = root.GetComponent<DepotMenuController>();
            controller.MenuCamera = camera; controller.CharacterAnchor = anchor; controller.CharacterStart = start; controller.CharacterEnd = end;
            controller.OriginalCharacter = animator.gameObject;
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Couch Guys/Main Menu/Validate Connected Depot Menu")]
        public static void Validate()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RootPath);
            if (prefab == null) throw new Exception("Saved depot menu is missing.");
            var menu = prefab.GetComponent<DepotMenuController>();
            var all = prefab.GetComponentsInChildren<MonoBehaviour>(true);
            if (all.Any(c => c == null)) throw new Exception("Missing script in saved UI hierarchy.");
            if (prefab.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length != 0) throw new Exception("Legacy text in depot menu.");
            if (prefab.GetComponentsInChildren<Graphic>(true).Any(g => g.GetComponent<CanvasRenderer>() == null)) throw new Exception("UI graphic is missing its saved CanvasRenderer.");
            foreach (var field in typeof(DepotMenuController).GetFields())
            {
                if (!typeof(Object).IsAssignableFrom(field.FieldType)) continue;
                if (new[] { "MenuCamera", "CharacterAnchor", "CharacterStart", "CharacterEnd", "OriginalCharacter", "CrewStage" }.Contains(field.Name)) continue;
                if (field.GetValue(menu) as Object == null) throw new Exception("Missing prefab reference: " + field.Name);
            }
            if (menu.PlayerLimitButtons.Length != 3 || menu.CrewNames.Length != 4) throw new Exception("Capacity controls incomplete.");
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var instance = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DepotMenuController>(true)).Single();
            if (instance.MenuCamera == null || instance.CharacterAnchor == null || instance.OriginalCharacter == null) throw new Exception("Missing scene bindings.");
            if (scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EventSystem>(true)).Count() != 1) throw new Exception("Expected one event system.");
            Directory.CreateDirectory("Tools");
            File.WriteAllText("Tools/DepotMenuValidation.txt", "PASS: saved nested screen prefabs, all controller references, TMP-only text, scene bindings, single EventSystem, 2/3/4 capacity and four crew slots.\n");
            Debug.Log("Connected depot menu asset validation passed.");
        }
    }
}
