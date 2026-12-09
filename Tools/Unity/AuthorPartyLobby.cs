using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.UI;
using CouchGuys.Player;
using CouchGuys.Networking;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit, isolated batch authoring. Never runs on import, reload, or entering Play mode.
public static class AuthorPartyLobby
{
    const string Folder = "Assets/_Project/Prefabs/UI/DepotMenu";
    const string Root = Folder + "/DepotMenuUI.prefab";
    const string Crew = Folder + "/CrewLobbyScreen.prefab";
    const string StagePath = Folder + "/PartyLobbyStage.prefab";
    const string Art = "Assets/_Project/Art/UI/PartyLobby";
    static readonly Color Cream = new Color32(255, 243, 216, 255);
    static TMP_FontAsset Body, Heading;
    static GameObject PanelAsset, ButtonAsset;

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\', '/').Contains("/.utmp/depot-menu-unity/Assets"))
            throw new Exception("Author only in the isolated menu validation project.");
        Body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
        Heading = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
        PanelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/DepotPanel.prefab");
        ButtonAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/DepotActionButton.prefab");
        EditCrewScreen();
        var ui = PrefabUtility.LoadPrefabContents(Root);
        try
        {
            var menu = ui.GetComponent<DepotMenuController>();
            var view = ui.GetComponentInChildren<PartyLobbyView>(true);
            menu.CrewView = view;
            var lobby = menu.LobbyPage.transform;
            menu.CrewCount = lobby.Find("Crew count").GetComponent<TMP_Text>();
            menu.LobbyMessage = lobby.Find("Lobby message").GetComponent<TMP_Text>();
            menu.InviteButton = lobby.Find("Invite Friends").GetComponent<Button>();
            menu.StartButton = lobby.Find("Start Game").GetComponent<Button>();
            menu.LeaveButton = lobby.Find("Leave Lobby").GetComponent<Button>();
            menu.CrewNames = view.Cards.Select(c => c.Name).ToArray();
            foreach (var t in ui.GetComponentsInChildren<Transform>(true))
                foreach (var component in t.GetComponents<Component>())
                    if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            PrefabUtility.SaveAsPrefabAsset(ui, Root);
        }
        finally { PrefabUtility.UnloadPrefabContents(ui); }
        InstallStage();
        AssetDatabase.SaveAssets();
        Capture();
        EditorApplication.Exit(0);
    }

    static void EditCrewScreen()
    {
        var root = PrefabUtility.LoadPrefabContents(Crew);
        try
        {
            var view = root.GetComponent<PartyLobbyView>() ?? root.AddComponent<PartyLobbyView>();
            // Keep the existing page and referenced controls; replace only the old text-list rows.
            foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                if (child.name.StartsWith("Crew slot ") || child.name.StartsWith("Crew name ") || child.name.StartsWith("Party ")) Object.DestroyImmediate(child.gameObject);
            Place(root.transform.Find("Crew terminal") as RectTransform, 0, 285, 420, 594);
            var count = root.transform.Find("Crew count").GetComponent<TMP_Text>();
            Place(count.rectTransform, 26, 313, 368, 46); count.fontSize = 30;
            view.Visibility = Label(root.transform, "Party visibility", "Friends Only", 26, 369, 368, 36, 24);
            Label(root.transform, "Party subtitle", "Your next shift starts here.", 26, 429, 368, 70, 28);
            view.ChangeRobot = Action(root.transform, "Party Change Robot", "Change Robot", 26, 524, 368, 78);
            var invite = root.transform.Find("Invite Friends").GetComponent<Button>();
            Place(invite.transform as RectTransform, 26, 620, 368, 78);
            var start = root.transform.Find("Start Game").GetComponent<Button>();
            Place(start.transform as RectTransform, 26, 716, 368, 82);
            var message = root.transform.Find("Lobby message").GetComponent<TMP_Text>();
            Place(message.rectTransform, 26, 814, 368, 56); message.fontSize = 24;
            Place(root.transform.Find("Leave Lobby") as RectTransform, 1448, 20, 280, 64);
            view.Cards = new PartyLobbyView.Card[4];
            for (int i = 0; i < 4; i++)
            {
                var card = new PartyLobbyView.Card();
                float x = 430 + i * 320;
                var frame = Rect("Party card " + i, root.transform, x, 288, 260, 168);
                card.Root = frame.gameObject;
                var border = InstantiatePanel(frame, "Local player outline", 0, 0, 260, 168);
                card.LocalBorder = border.GetComponent<Graphic>(); card.LocalBorder.color = new Color32(89, 220, 255, 255);
                InstantiatePanel(frame, "Card backing", 3, 3, 254, 162);
                card.Occupied = Rect("Member", frame, 0, 0, 260, 168).gameObject;
                card.Name = Label(card.Occupied.transform, "Name", "Player", 14, 9, 232, 43, 34, true);
                card.Name.richText = false;
                card.Name.textWrappingMode = TextWrappingModes.NoWrap; card.Name.overflowMode = TextOverflowModes.Ellipsis;
                card.Role = Label(card.Occupied.transform, "Role", "CREW MEMBER", 14, 54, 232, 26, 19);
                card.Role.color = new Color32(180, 202, 211, 255);
                card.Robot = Label(card.Occupied.transform, "Robot", "Couch Guy", 14, 86, 232, 34, 27);
                card.Status = Label(card.Occupied.transform, "Status", "Not ready", 14, 126, 232, 32, 25, true);
                card.Invite = Action(frame, "Invite empty slot", "+  Invite Friend", 6, 6, 248, 156);
                card.Invite.GetComponent<DepotMenuButton>().Label.fontSize = 28;
                card.Invite.gameObject.SetActive(false);
                view.Cards[i] = card;
            }
            root.GetComponent<DepotMenuPage>().FirstSelected = view.ChangeRobot;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                foreach (var component in t.GetComponents<Component>())
                    if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            PrefabUtility.SaveAsPrefabAsset(root, Crew);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void InstallStage()
    {
        Directory.CreateDirectory(Art); AssetDatabase.Refresh();
        var ring = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "/PlayerRing.asset");
        if (ring == null) { ring = RingMesh(); AssetDatabase.CreateAsset(ring, Art + "/PlayerRing.asset"); }
        var material = AssetDatabase.LoadAssetAtPath<Material>(Art + "/PlayerRing.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(.18f, .84f, 1f));
            AssetDatabase.CreateAsset(material, Art + "/PlayerRing.mat");
        }
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var menu = Object.FindFirstObjectByType<DepotMenuController>();
        foreach (var r in scene.GetRootGameObjects()) Debug.Log("MAIN MENU ROOT: " + r.name);
        var depot = scene.GetRootGameObjects().First(r => r.name == "Main Menu Depot");
        // The entrance markers were children of the environment; preserve them as menu bindings.
        foreach (var marker in new[] { menu.CharacterStart, menu.CharacterEnd }) marker.SetParent(null, true);
        if (menu.CharacterAnchor.GetComponentInParent<PartyLobbyStage>() == null)
        {
            menu.CharacterAnchor.SetParent(null, true);
            menu.CharacterAnchor.gameObject.SetActive(false);
        }
        depot.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(depot);
        var camera = menu.MenuCamera;
        camera.transform.SetPositionAndRotation(new Vector3(0, 4.7f, -16), Quaternion.Euler(8, 0, 0));
        camera.fieldOfView = 38; camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(39, 61, 81, 255);
        camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
        RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.65f, .77f, .9f);
        RenderSettings.ambientEquatorColor = new Color(.47f, .59f, .7f);
        RenderSettings.ambientGroundColor = new Color(.27f, .34f, .45f);
        var root = new GameObject("Party Lobby Stage");
        var stage = root.AddComponent<PartyLobbyStage>(); stage.Slots = new PartyLobbyStage.Slot[4];
        var catalog = menu.Characters;
        for (int i = 0; i < 4; i++)
        {
            var slot = new GameObject("Player slot " + (i + 1)); slot.transform.SetParent(root.transform);
            slot.transform.position = camera.ViewportToWorldPoint(new Vector3((656 + 320 * i) / 1920f, .235f, 16));
            stage.Slots[i] = new PartyLobbyStage.Slot { Root = slot, Robots = new GameObject[catalog.Count] };
            AddRing(slot.transform, ring, material);
            for (int j = 0; j < catalog.Count; j++)
            {
                var robot = (GameObject)PrefabUtility.InstantiatePrefab(catalog[j].MenuVisualPrefab, slot.transform);
                robot.name = catalog[j].DisplayName;
                robot.transform.localPosition = Vector3.zero;
                robot.transform.localRotation = Quaternion.Euler(0, 180, 0) * catalog[j].MenuVisualPrefab.transform.localRotation;
                foreach (var animator in robot.GetComponentsInChildren<Animator>())
                {
                    animator.Rebind();
                    if (animator.HasState(0, Animator.StringToHash("Idle"))) animator.Play("Idle", 0, 0);
                    animator.Update(0);
                }
                // Normalize the three existing art scales once in the saved staging prefab.
                var renderers = robot.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                var bounds = new Bounds(); bool first = true;
                foreach (var renderer in renderers) { if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
                float scale = 2.7f / Mathf.Max(.1f, bounds.size.y);
                robot.transform.localScale *= scale;
                bounds = new Bounds(); first = true;
                foreach (var renderer in renderers) { if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
                robot.transform.position += new Vector3(slot.transform.position.x - bounds.center.x, slot.transform.position.y + .12f - bounds.min.y, slot.transform.position.z - bounds.center.z);
                Debug.Log("ROBOT " + j + " height " + bounds.size.y + " rotation " + robot.transform.localEulerAngles);
                Record(robot); robot.SetActive(false); stage.Slots[i].Robots[j] = robot;
            }
        }
        var solo = new GameObject("Solo player ring"); solo.transform.SetParent(root.transform);
        solo.transform.position = camera.ViewportToWorldPoint(new Vector3(.67f, .235f, 16));
        AddRing(solo.transform, ring, material); stage.SoloRing = solo;
        stage.SoloRobots = new GameObject[catalog.Count];
        for (int j = 0; j < catalog.Count; j++)
        {
            var robot = Object.Instantiate(stage.Slots[0].Robots[j], solo.transform);
            robot.name = catalog[j].DisplayName;
            robot.transform.localPosition = stage.Slots[0].Robots[j].transform.localPosition;
            robot.SetActive(j == 0);
            stage.SoloRobots[j] = robot;
        }
        PrefabUtility.SaveAsPrefabAsset(root, StagePath); Object.DestroyImmediate(root);
        foreach (var old in scene.GetRootGameObjects().Where(r => r.GetComponent<PartyLobbyStage>() != null).ToArray()) Object.DestroyImmediate(old);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StagePath), scene);
        menu.CrewStage = instance.GetComponent<PartyLobbyStage>(); menu.CrewStage.SetLobbyVisible(false);
        menu.CharacterAnchor = menu.CrewStage.SoloRing.transform;
        menu.OriginalCharacter = menu.CrewStage.SoloRobots[0];
        // A standalone saved menu visual replaces the old environment-dependent original instance.
        menu.CharacterEnd.SetPositionAndRotation(soloPosition(camera), Quaternion.identity);
        menu.CharacterStart.SetPositionAndRotation(soloPosition(camera) + Vector3.left * 2, Quaternion.identity);
        menu.CharacterAnchor.SetPositionAndRotation(menu.CharacterEnd.position, menu.CharacterEnd.rotation);
        menu.CharacterAnchor.localScale = Vector3.one;
        menu.BrowserCharacterOffset = 1.2f;
        Record(instance);
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
        EditorSceneManager.SaveScene(scene);
    }

    static Vector3 soloPosition(Camera camera) => camera.ViewportToWorldPoint(new Vector3(.67f, .235f, 16));
    static void Record(GameObject root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
        }
    }
    static void AddRing(Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject("Player ring", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = material;
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }
    static Mesh RingMesh()
    {
        const int n = 128; var v = new Vector3[n * 4]; var triangles = new int[n * 12];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n;
            v[i * 4] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.03f;
            v[i * 4 + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.10f;
            v[i * 4 + 2] = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * 1.03f;
            v[i * 4 + 3] = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * 1.10f;
            int k = i * 12, t = i * 4;
            int[] local = { t, t+2, t+1, t+1, t+2, t+3, t+1, t+2, t, t+3, t+2, t+1 };
            Array.Copy(local, 0, triangles, k, 12);
        }
        var mesh = new Mesh { name = "Player ring", vertices = v, triangles = triangles }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }
    static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    { var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); Place(r,x,y,w,h); return r; }
    static void Place(RectTransform r,float x,float y,float w,float h)
    { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0,1); r.anchoredPosition = new Vector2(x,-y); r.sizeDelta = new Vector2(w,h); }
    static GameObject InstantiatePanel(Transform p,string name,float x,float y,float w,float h)
    { var go = (GameObject)PrefabUtility.InstantiatePrefab(PanelAsset,p); go.name=name; Place(go.transform as RectTransform,x,y,w,h); return go; }
    static TMP_Text Label(Transform p,string name,string value,float x,float y,float w,float h,float size,bool heading=false)
    { var t=Rect(name,p,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>(); t.font=heading?Heading:Body; t.text=value; t.fontSize=size; t.color=Cream; t.alignment=TextAlignmentOptions.Center; t.raycastTarget=false; return t; }
    static Button Action(Transform p,string name,string label,float x,float y,float w,float h)
    { var go=(GameObject)PrefabUtility.InstantiatePrefab(ButtonAsset,p); go.name=name; Place(go.transform as RectTransform,x,y,w,h); var f=go.GetComponent<DepotMenuButton>(); f.Label.text=label; f.Label.fontSize=32; f.Hint=label=="Change Robot"?"Choose your robot, then return to your crew.":"Invite a friend to your crew through Steam."; return go.GetComponent<Button>(); }

    public static void Capture()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var menu=Object.FindFirstObjectByType<DepotMenuController>();
        var members=new[] {
            new LobbyCrewMember(1,"Jaden","couch-guy",true,true,true),
            new LobbyCrewMember(2,"Alex","wheelie",false,false,true),
            new LobbyCrewMember(3,"Sam","hover-delivery",false,false,false) };
        foreach(var page in menu.GetComponentsInChildren<DepotMenuPage>(true)) { page.gameObject.SetActive(page==menu.LobbyPage); page.Group.alpha=1; }
        menu.CharacterAnchor.gameObject.SetActive(false);
        menu.Logo.anchoredPosition=menu.HomeLogoPosition; menu.Logo.sizeDelta=menu.HomeLogoSize;
        menu.ScreenTitle.text="YOUR CREW"; menu.SettingsButton.gameObject.SetActive(false);
        menu.CrewCount.text="3 / 4 crew members"; menu.LobbyMessage.text="Waiting for your crew to ready up.";
        menu.ConnectionLabel.text="Steam connected  /  Crew lobby";
        menu.HintLabel.text="Your next delivery starts here.";
        menu.CrewView.Present(members,4,menu.Characters,false);
        menu.CrewStage.SetLobbyVisible(true); menu.CrewStage.Present(members,4,menu.Characters);
        menu.StartButton.interactable=false;
        var canvas=menu.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=menu.MenuCamera; canvas.planeDistance=1;
        SaveCapture(menu,"PartyLobby_Host",1920,1080);
        menu.StartButton.GetComponent<DepotMenuButton>().Label.text="Ready Up"; menu.StartButton.interactable=true;
        menu.LobbyMessage.text="Choose your robot, then ready up.";
        var guest=new[] { new LobbyCrewMember(1,"Jaden","couch-guy",true,false,true),new LobbyCrewMember(2,"Alex","wheelie",false,false,true),new LobbyCrewMember(3,"Sam","hover-delivery",false,true,false) };
        menu.CrewView.Present(guest,4,menu.Characters,false);
        SaveCapture(menu,"PartyLobby_Guest",1920,1080);
        SaveCapture(menu,"PartyLobby_720p",1280,720);
        Debug.Log("Party lobby capture complete. Roster is a deterministic three-player fixture, not a live Steam session.");
    }
    public static void SaveCapture(DepotMenuController menu,string name,int width,int height)
    {
        var canvas=menu.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=menu.MenuCamera; canvas.planeDistance=1;
        var rt=new RenderTexture(width,height,24); menu.MenuCamera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(menu.GetComponent<CanvasScaler>(),null);
        Canvas.ForceUpdateCanvases();
        menu.CrewStage.AlignWithCards(menu.MenuCamera, menu.CrewView);
        foreach(var text in menu.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate(true,true);
        for(int i=0;i<3;i++) menu.MenuCamera.Render();
        var previous=RenderTexture.active; RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,width,height),0,0); image.Apply();
        Directory.CreateDirectory("Artifacts/PartyLobby"); File.WriteAllBytes("Artifacts/PartyLobby/"+name+".png",image.EncodeToPNG());
        RenderTexture.active=previous; menu.MenuCamera.targetTexture=null; Object.DestroyImmediate(image); Object.DestroyImmediate(rt);
    }
}
