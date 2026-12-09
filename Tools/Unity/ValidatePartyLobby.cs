using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Networking;
using CouchGuys.Editor;
using CouchGuys.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class ValidatePartyLobby
{
    static readonly List<string> Results = new();
    static DepotMenuController Menu;
    static int Step;
    static double Next;
    static bool Failed;
    static string CharacterPreference;
    static bool ReloadEnabled;
    static EnterPlayModeOptions ReloadOptions;

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets")) throw new Exception("Use the isolated menu copy.");
        try
        {
            Results.Clear();
            DepotMenuAuthoring.Validate();
            Check(!SteamLobbyController.IsCrewMenuReady(Array.Empty<LobbyCrewMember>()), "Empty crew cannot start.");
            Check(SteamLobbyController.IsCrewMenuReady(new[] { Member(1,"couch-guy",true,false) }), "Solo host can start.");
            Check(!SteamLobbyController.IsCrewMenuReady(new[] { Member(1,"couch-guy",true,true), Member(2,"wheelie",false,false) }), "Unready guest blocks start.");
            Check(SteamLobbyController.IsCrewMenuReady(new[] { Member(1,"couch-guy",true,true), Member(2,"wheelie",false,true) }), "Ready crew can start.");
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity",OpenSceneMode.Single);
            Menu=Object.FindFirstObjectByType<DepotMenuController>();
            Check(!scene.GetRootGameObjects().First(r=>r.name=="Main Menu Depot").activeSelf,"Depot model is disabled in the saved main-menu scene.");
            Check(Menu.CrewStage.Slots.Length==4 && Menu.CrewView.Cards.Length==4,"Four saved robot slots and four saved UI cards.");
            Check(Menu.CrewStage.Slots.All(s=>s.Robots.Length==Menu.Characters.Count),"Every slot contains each saved robot variant.");
            Check(Menu.CrewStage.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Stage prefab has no missing scripts.");
            CharacterPreference=PlayerPrefs.GetString("Player.Character","");
            Menu.SteamBootstrapPrefab=null;
            ReloadEnabled=EditorSettings.enterPlayModeOptionsEnabled; ReloadOptions=EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled=true; EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            PlayerSettings.companyName="CouchGuysMenuValidation"; PlayerSettings.productName="PartyLobbyValidation";
            Application.logMessageReceived+=Log;
            EditorApplication.playModeStateChanged+=PlayState;
            EditorApplication.EnterPlaymode();
        }
        catch(Exception e) { Results.Add("FAIL: "+e); Finish(1); }
    }
    static LobbyCrewMember Member(ulong id,string robot,bool host,bool ready) => new LobbyCrewMember(id,"Player "+id,robot,host,id==1,ready);
    static void PlayState(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode)
        { Menu=Object.FindFirstObjectByType<DepotMenuController>(); Step=0; Next=EditorApplication.timeSinceStartup+.8; EditorApplication.update+=Tick; }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            PlayerPrefs.SetString("Player.Character",CharacterPreference); PlayerPrefs.Save();
            EditorSettings.enterPlayModeOptionsEnabled=ReloadEnabled; EditorSettings.enterPlayModeOptions=ReloadOptions;
            Finish(Failed?1:0);
        }
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next) return;
        Next=EditorApplication.timeSinceStartup+.8;
        try
        {
            switch(Step++)
            {
                case 0:
                    Menu.Begin(); break;
                case 1:
                    Check(Menu.CharacterAnchor.gameObject.activeInHierarchy,"Solo menu preview is independent of the disabled depot.");
                    var background = Menu.MenuCamera.GetComponentInChildren<MenuBackdrop>();
                    Check(background != null && background.Surface.sharedMaterial.shader.isSupported,"Saved unlit animated backdrop is attached to the menu camera.");
                    Check(background.GetComponentsInChildren<Renderer>().Length == 1 && background.GetComponentsInChildren<Collider>().Length == 0,"Backdrop uses one surface and no physics colliders.");
                    bool motion = Menu.ReducedMotionToggle.isOn;
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(true);
                    Check(!background.MotionEnabled,"Reduced Motion disables backdrop animation.");
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(false);
                    Check(background.MotionEnabled,"Backdrop animation can run independently of gameplay time.");
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(motion);
                    AuthorPartyLobby.SaveCapture(Menu,"MainMenu_Home_Runtime",1920,1080);
                    Next+=1; break;
                case 2:
                    Menu.OpenCustomise(); break;
                case 3:
                    Check(Menu.CustomisePage.gameObject.activeSelf,"Robot selection opens in Play mode.");
                    Menu.SelectCharacter(1); Check(Menu.CharacterName.text==Menu.Characters[Menu.Characters.SelectedIndex].DisplayName,"Selected robot updates the menu preview.");
                    Check(Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex].activeInHierarchy,"Solo preview uses the saved normalized robot variant.");
                    AuthorPartyLobby.SaveCapture(Menu,"MainMenu_Customise_Runtime",1920,1080);
                    Menu.Back(); break;
                case 4:
                    Check(Menu.HomePage.gameObject.activeSelf,"Robot selection returns to the main menu.");
                    // Exercise the same presentation methods used by real Steam lobby snapshots.
                    var crew=new[] {Member(1,"couch-guy",true,true),Member(2,"wheelie",false,true),Member(3,"hover-delivery",false,false)};
                    Menu.CrewStage.SetLobbyVisible(true); Menu.CrewStage.Present(crew,4,Menu.Characters); Menu.CrewView.Present(crew,4,Menu.Characters,false);
                    Check(Menu.CrewStage.Slots[0].Robots[0].activeSelf && Menu.CrewStage.Slots[1].Robots[1].activeSelf && Menu.CrewStage.Slots[2].Robots[2].activeSelf,"Three teammates display their different selected robot prefabs.");
                    Check(Menu.CrewStage.Slots[3].Robots.All(r=>!r.activeSelf) && Menu.CrewView.Cards[3].Invite.gameObject.activeSelf,"Empty slot shows a ring and an invite action.");
                    Check(Menu.CrewView.Cards[0].Role.text.Contains("HOST") && Menu.CrewView.Cards[2].Status.text=="Not ready","Host role and guest readiness are visible.");
                    int count=Menu.CrewStage.GetComponentsInChildren<Transform>(true).Length;
                    var changed=new[] {Member(1,"wheelie",true,true),Member(2,"couch-guy",false,false)};
                    Menu.CrewStage.Present(changed,2,Menu.Characters); Menu.CrewView.Present(changed,2,Menu.Characters,false);
                    Check(!Menu.CrewStage.Slots[0].Robots[0].activeSelf && Menu.CrewStage.Slots[0].Robots[1].activeSelf,"Robot changes replace the visible selection.");
                    Check(!Menu.CrewStage.Slots[2].Root.activeSelf && !Menu.CrewView.Cards[2].Root.activeSelf,"Capacity reduction hides unavailable slots.");
                    Check(Menu.CrewStage.GetComponentsInChildren<Transform>(true).Length==count,"Roster refreshes preserve the saved hierarchy without rebuilding it.");
                    Menu.CrewView.Present(changed,2,Menu.Characters,true);
                    Check(!Menu.CrewView.ChangeRobot.interactable,"Loading locks robot changes.");
                    PrepareRuntimeCapture(false); break;
                case 5:
                    var backdrop = Menu.MenuCamera.GetComponentInChildren<MenuBackdrop>();
                    backdrop.enabled=false; backdrop.ApplyTime(0);
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_Host_Runtime",1920,1080);
                    backdrop.ApplyTime(20);
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_Backdrop_20s_Runtime",1920,1080);
                    Check(BackgroundFramesDiffer(),"Rendered backdrop changes over its animation clock.");
                    PrepareRuntimeCapture(true); break;
                case 6:
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_Guest_Runtime",1920,1080);
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_720p_Runtime",1280,720);
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_Ultrawide_Runtime",2560,1080);
                    AuthorPartyLobby.SaveCapture(Menu,"PartyLobby_4x3_Runtime",1440,1080);
                    Check(Menu.CrewStage.Slots[0].Root.activeInHierarchy,"Robot staging remains visible independently of the disabled depot.");
                    Results.Add("PASS: Captured host and guest presentation in actual batch Play mode with a three-member roster fixture.");
                    WriteReport();
                    EditorApplication.update-=Tick; EditorApplication.ExitPlaymode(); break;
            }
        }
        catch(Exception e) { Results.Add("FAIL: "+e); Failed=true; EditorApplication.update-=Tick; EditorApplication.ExitPlaymode(); }
    }
    static bool BackgroundFramesDiffer()
    {
        var a=new Texture2D(2,2); var b=new Texture2D(2,2);
        try
        {
            a.LoadImage(File.ReadAllBytes("Artifacts/PartyLobby/PartyLobby_Host_Runtime.png"));
            b.LoadImage(File.ReadAllBytes("Artifacts/PartyLobby/PartyLobby_Backdrop_20s_Runtime.png"));
            float difference=0;
            for(int y=850;y<1050;y+=16) for(int x=550;x<1450;x+=16)
            { var delta=a.GetPixel(x,y)-b.GetPixel(x,y); difference+=Mathf.Abs(delta.r)+Mathf.Abs(delta.g)+Mathf.Abs(delta.b); }
            return difference>1;
        }
        finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
    }
    static void PrepareRuntimeCapture(bool guest)
    {
        Menu.StopAllCoroutines(); Menu.enabled=false;
        foreach(var page in Menu.GetComponentsInChildren<DepotMenuPage>(true))
        { page.gameObject.SetActive(page==Menu.LobbyPage); page.Group.alpha=1; }
        Menu.CharacterAnchor.gameObject.SetActive(false);
        Menu.Logo.anchoredPosition=Menu.HomeLogoPosition; Menu.Logo.sizeDelta=Menu.HomeLogoSize;
        Menu.ScreenTitle.text="YOUR CREW"; Menu.SettingsButton.gameObject.SetActive(false);
        Menu.CrewCount.text="3 / 4 crew members";
        Menu.LobbyMessage.text=guest?"Choose your robot, then ready up.":"Waiting for your crew to ready up.";
        Menu.ConnectionLabel.text="Crew preview";
        Menu.HintLabel.text="Your next delivery starts here.";
        var crew=new[] {new LobbyCrewMember(1,"Jaden","couch-guy",true,!guest,true),new LobbyCrewMember(2,"Alex","wheelie",false,false,true),new LobbyCrewMember(3,"Sam","hover-delivery",false,guest,false)};
        Menu.CrewView.Present(crew,4,Menu.Characters,false);
        Menu.CrewStage.SetLobbyVisible(true); Menu.CrewStage.Present(crew,4,Menu.Characters);
        Menu.StartButton.GetComponent<DepotMenuButton>().Label.text=guest?"Ready Up":"Start Game";
        Menu.StartButton.interactable=guest;
        var canvas=Menu.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=Menu.MenuCamera; canvas.planeDistance=1;
    }
    static void Check(bool condition,string message) { Results.Add((condition?"PASS: ":"FAIL: ")+message); if(!condition) throw new Exception(message); }
    static void Log(string message,string stack,LogType type)
    { if((type==LogType.Exception||type==LogType.Error||type==LogType.Assert) && !stack.Contains("UnityEditor.Search.SearchDatabase")) { Results.Add("FAIL: "+message); Failed=true; } }
    static void Finish(int code)
    {
        WriteReport();
        EditorApplication.playModeStateChanged-=PlayState; Application.logMessageReceived-=Log; EditorApplication.update-=Tick;
        EditorApplication.Exit(code);
    }
    static void WriteReport()
    {
        if(!Results.Any(line=>line.StartsWith("NOTE:"))) Results.Add("NOTE: Steam transport, invitations, member-data delivery, and two-account host/client interaction require a live Steam smoke test.");
        var directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../Artifacts/PartyLobby"));
        Directory.CreateDirectory(directory); File.WriteAllLines(Path.Combine(directory,"Validation.txt"),Results);
    }
}
