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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Isolated, offline runtime review. Ready/busy/error renders are presentation fixtures, not Steam sessions.
public static class ReviewHostGamePass5
{
    static DepotMenuController Menu;
    static string Output;
    static bool Full;
    static double Next;
    static int Step;
    static Gamepad Pad;
    static readonly List<string> Results=new();
    const BindingFlags PrivateStatic=BindingFlags.NonPublic|BindingFlags.Static;
    const BindingFlags PrivateInstance=BindingFlags.NonPublic|BindingFlags.Instance;
    public static void Run()=>Begin(false);
    public static void Validate()=>Begin(true);
    static void Begin(bool full)
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Isolated batch copy only");
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        Full=full;Results.Clear();EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        Menu=Object.FindFirstObjectByType<DepotMenuController>();
        Check(Menu.HostShowcaseAnchor!=null&&Menu.HostTitle!=null&&Menu.HostCharacterName!=null,"Saved Host presentation references resolve in the scene.");
        Check(Menu.HostPage.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Host prefab has no missing scripts.");
        Menu.SteamBootstrapPrefab=null;
        PlayerSettings.companyName="CouchGuysMenuValidation";PlayerSettings.productName="HostPass5Review";
        PlayerPrefs.SetString("Player.Character","wheelie");PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Menu=Object.FindFirstObjectByType<DepotMenuController>();Next=EditorApplication.timeSinceStartup+1;Step=0;EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.7;
        try
        {
            switch(Step++)
            {
                case 0:Menu.Begin();Next+=1;break;
                case 1:Menu.OpenHost();break;
                case 2:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Host opens from Home.");
                    Check(EventSystem.current.currentSelectedGameObject==Menu.PublicButton.gameObject,"Public receives initial focus.");
                    Check(!Menu.CreateButton.interactable,"Create Lobby remains unavailable while Steam is offline.");
                    Capture("HostGame-offline",1920,1080);ReadyPreview();break;
                case 3:
                    Capture("HostGame-ready-preview",1920,1080);
                    if(!Full){Finish(0);return;}
                    Capture("HostGame-1280x720",1280,720);Capture("HostGame-2560x1080",2560,1080);Capture("HostGame-1440x1080",1440,1080);
                    Menu.FriendsButton.onClick.Invoke();Menu.PlayerLimitButtons[1].onClick.Invoke();
                    Check(Mark(Menu.FriendsButton)&&!Mark(Menu.PublicButton),"Friends Only callback updates exclusive visibility checkmarks.");
                    Check(Mark(Menu.PlayerLimitButtons[1])&&!Mark(Menu.PlayerLimitButtons[0])&&!Mark(Menu.PlayerLimitButtons[2]),"Crew limit3 callback updates exclusive capacity checkmarks.");
                    Check(Menu.CreateButton.navigation.selectOnUp==Menu.PlayerLimitButtons[1],"Up from Create returns to the selected crew limit.");
                    Capture("HostGame-friends-3-preview",1920,1080);
                    Menu.VisibilityDescription.ForceMeshUpdate(true,true);
                    Check(Menu.VisibilityDescription.preferredHeight<=Menu.VisibilityDescription.rectTransform.rect.height+1,"Long Friends Only help fits its reserved area.");
                    Check(!Menu.VisibilityDescription.isTextOverflowing,"Visibility help does not overflow.");
                    Focus(Menu.PublicButton);Move(MoveDirection.Right);Check(Selected(Menu.FriendsButton),"Right moves Public to Friends Only.");
                    Move(MoveDirection.Down);Check(Selected(Menu.PlayerLimitButtons[2]),"Down moves Friends Only to crew4.");
                    Move(MoveDirection.Left);Move(MoveDirection.Left);Check(Selected(Menu.PlayerLimitButtons[0]),"Left navigation reaches crew2.");
                    Menu.PlayerLimitButtons[0].onClick.Invoke();Move(MoveDirection.Down);Check(Selected(Menu.CreateButton),"Down moves crew choice to Create Lobby.");
                    Move(MoveDirection.Up);Check(Selected(Menu.PlayerLimitButtons[0]),"Up returns to the newly selected crew2.");
                    Menu.Back();break;
                case 4:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Back restores Home.");
                    Check(Selected(Menu.HostButton),"Back restores the invoking Host Game selection.");
                    Capture("Home-regression",1920,1080);Check(HomeTopEdgeClear(),"Home return image has no player clipped along the top edge.");Menu.OpenHost();break;
                case 5:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Host reopens with settings retained.");
                    Check(Mark(Menu.FriendsButton)&&Mark(Menu.PlayerLimitButtons[0]),"Visibility and crew-size selections survive Back/reopen.");
                    foreach(var b in Menu.PlayerLimitButtons)b.interactable=false;
                    Menu.PublicButton.interactable=Menu.FriendsButton.interactable=Menu.HostBack.interactable=false;
                    Menu.CreateButton.interactable=false;Menu.CreateLabel.text="Creating lobby...";
                    Capture("HostGame-creating-preview",1920,1080);
                    typeof(DepotMenuController).GetMethod("UpdateServiceState",PrivateInstance).Invoke(Menu,null);
                    Menu.ConnectionLabel.text="Steam unavailable. Open Steam and try again.";Menu.ConnectionLabel.color=Menu.ErrorTextColor;
                    Capture("HostGame-error-preview",1920,1080);
                    ReadyPreview();Pad=InputSystem.AddDevice<Gamepad>();
                    InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.DpadDown));InputSystem.Update();break;
                case 6:
                    Check(Menu.NavigateKeyLabel.text=="D-pad","Virtual gamepad updates navigation keycaps.");
                    Check(Menu.ConfirmKeyLabel.text.Length<=6&&Menu.BackKeyLabel.text.Length<=6,"Gamepad button legends fit compact keycaps.");
                    Capture("HostGame-gamepad-preview",1920,1080);
                    for(int i=0;i<Menu.Characters.Count;i++){Capture("HostGame-robot-"+Menu.Characters[Menu.Characters.SelectedIndex].Id,1920,1080);Menu.SelectCharacter(1);}
                    while(Menu.Characters[Menu.Characters.SelectedIndex].Id!="wheelie")Menu.SelectCharacter(1);
                    var bg=Menu.MenuCamera.GetComponentInChildren<MenuBackdrop>();Menu.ReducedMotionToggle.SetIsOnWithoutNotify(true);
                    Check(!bg.MotionEnabled,"Reduced Motion still stops the background.");Menu.ReducedMotionToggle.SetIsOnWithoutNotify(false);
                    bg.enabled=false;bg.ApplyTime(0);Capture("HostGame-background-0s",1920,1080);bg.ApplyTime(20);Capture("HostGame-background-20s",1920,1080);
                    Check(BackgroundChanged(),"Saved delivery background visibly advances between animation phases.");bg.enabled=true;
                    Time.timeScale=0;Menu.Back();break;
                case 7:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Back animation completes while paused.");Menu.OpenHost();break;
                case 8:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Host transition completes while paused.");Time.timeScale=1;
                    if(Pad!=null){InputSystem.RemoveDevice(Pad);Pad=null;}
                    typeof(DepotMenuController).GetField("m_gamepad",PrivateInstance).SetValue(Menu,false);
                    typeof(DepotMenuController).GetMethod("UpdatePrompts",PrivateInstance).Invoke(Menu,null);
                    Menu.SetVisibility(true);Menu.SetLimit(4);ReadyPreview();break;
                case 9:Capture("HostGame-final-ready-preview",1920,1080);Finish(0);break;
            }
        }
        catch(Exception e){Results.Add("FAIL: "+e);Debug.LogException(e);Finish(1);}
    }
    static void ReadyPreview()
    {
        // No API/transport calls: only overrides existing view state in this isolated fixture.
        Menu.enabled=false;Menu.CreateButton.interactable=true;Menu.ConnectionLabel.text="Steam connected";Menu.ConnectionLabel.color=Menu.ConnectionTextColor;
        Focus(Menu.CreateButton);
    }
    static void Capture(string name,int width,int height)
    {
        var harness=typeof(ReviewMainMenuPass5);
        harness.GetField("Menu",PrivateStatic).SetValue(null,Menu);harness.GetField("Output",PrivateStatic).SetValue(null,Output);
        harness.GetMethod("Capture",PrivateStatic).Invoke(null,new object[]{name,width,height});
        if(Menu.HostPage.gameObject.activeInHierarchy)
        {
            var imageCanvas=Menu.GetComponent<Canvas>();var rt=new RenderTexture(width,height,24);Menu.MenuCamera.targetTexture=rt;
            typeof(CanvasScaler).GetMethod("Handle",PrivateInstance).Invoke(Menu.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
            typeof(DepotMenuController).GetMethod("LateUpdate",PrivateInstance).Invoke(Menu,null);
            var renderers=Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex].GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            bool fits=true;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {var v=Menu.MenuCamera.WorldToViewportPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z)));fits &= v.z>0&&v.x>.02f&&v.x<.98f&&v.y>.02f&&v.y<.98f;}
            Check(fits,name+" saved player stays inside screen bounds.");
            Results.Add($"RENDER: {name} {width}x{height} player={Menu.HostCharacterName.text} canvasScale={imageCanvas.scaleFactor}");
            Menu.MenuCamera.targetTexture=null;Object.DestroyImmediate(rt);
        }
    }
    static bool BackgroundChanged()
    {
        var a=new Texture2D(2,2);var b=new Texture2D(2,2);
        try
        {
            a.LoadImage(File.ReadAllBytes(Path.Combine(Output,"HostGame-background-0s.png")));b.LoadImage(File.ReadAllBytes(Path.Combine(Output,"HostGame-background-20s.png")));
            float delta=0;for(int y=850;y<1040;y+=16)for(int x=600;x<1500;x+=16){var d=a.GetPixel(x,y)-b.GetPixel(x,y);delta+=Mathf.Abs(d.r)+Mathf.Abs(d.g)+Mathf.Abs(d.b);}return delta>1;
        }
        finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
    }
    static bool HomeTopEdgeClear()
    {
        var image=new Texture2D(2,2);
        try
        {
            image.LoadImage(File.ReadAllBytes(Path.Combine(Output,"Home-regression.png")));
            int bright=0;
            for(int y=image.height-20;y<image.height;y+=2)for(int x=image.width/2;x<image.width-20;x+=4)
            {var c=image.GetPixel(x,y);if(c.r>.5f&&c.g>.5f&&c.b>.4f)bright++;}
            return bright<5;
        }
        finally{Object.DestroyImmediate(image);}
    }
    static bool Mark(Button b)=>b.GetComponent<DepotMenuButton>().ChosenMark.activeSelf;
    static bool Selected(Selectable b)=>EventSystem.current.currentSelectedGameObject==b.gameObject;
    static void Focus(Selectable b)=>EventSystem.current.SetSelectedGameObject(b.gameObject);
    static void Move(MoveDirection d)=>ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,new AxisEventData(EventSystem.current){moveDir=d},ExecuteEvents.moveHandler);
    static void Check(bool value,string note){Results.Add((value?"PASS: ":"FAIL: ")+note);if(!value)throw new Exception(note);}
    static void Finish(int code)
    {
        Time.timeScale=1;if(Pad!=null)InputSystem.RemoveDevice(Pad);
        Results.Add("NOTE: Offline batch run. Ready/creating/error preview images override only presentation in memory; no lobby creation or Steam API call was performed. HostGame-offline.png is the actual service-unavailable state.");
        File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=State;EditorApplication.Exit(code);
    }
}
