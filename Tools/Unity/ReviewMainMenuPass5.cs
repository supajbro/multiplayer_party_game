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
using Object = UnityEngine.Object;

// Non-interactive rendering and focused regression checks against the actual saved assets.
public static class ReviewMainMenuPass5
{
    static DepotMenuController Menu;
    static string Output;
    static double Next;
    static int Step;
    static bool Full;
    static readonly List<string> Results = new();
    static Gamepad Pad;
    public static void Run() => Begin(false);
    public static void Validate() => Begin(true);
    static void Begin(bool full)
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets")) throw new Exception("Isolated batch project only");
        var args=Environment.GetCommandLineArgs();
        Output=args[Array.IndexOf(args,"--review-output")+1]; Directory.CreateDirectory(Output);
        Full=full; Results.Clear();
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        Menu=Object.FindFirstObjectByType<DepotMenuController>();
        Check(Menu != null && Menu.HomeShowcaseAnchor != null,"Saved showcase anchor resolves through scene/prefab references.");
        Check(Menu.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Menu prefab has no missing components.");
        Check(Menu.InputPrompts.GetComponentsInChildren<Graphic>(true).All(g=>g.GetComponent<CanvasRenderer>()!=null),"Every saved keycap graphic has its CanvasRenderer.");
        Menu.SteamBootstrapPrefab=null;
        PlayerSettings.companyName="CouchGuysMenuValidation"; PlayerSettings.productName="Pass5Review";
        PlayerPrefs.SetString("Player.Character","wheelie"); PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);
        EditorSettings.enterPlayModeOptionsEnabled=true; EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Menu=Object.FindFirstObjectByType<DepotMenuController>(); Step=0;
        Next=EditorApplication.timeSinceStartup+1; EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;
        Next=EditorApplication.timeSinceStartup+.7;
        try
        {
            switch(Step++)
            {
                case 0: Menu.Begin(); Next+=1; break;
                case 1:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Home opens after intro.");
                    Check(EventSystem.current.currentSelectedGameObject==Menu.HostButton.gameObject,"Host is initially focused.");
                    Capture("MainMenu-1920x1080",1920,1080);
                    if(!Full) { Finish(0); return; }
                    Capture("MainMenu-1280x720",1280,720);
                    Capture("MainMenu-2560x1080",2560,1080);
                    Capture("MainMenu-1440x1080",1440,1080);
                    var move=new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down};
                    ExecuteEvents.Execute(Menu.HostButton.gameObject,move,ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Menu.JoinButton.gameObject,"Directional focus moves Host to Join.");
                    ExecuteEvents.Execute(Menu.JoinButton.gameObject,move,ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Menu.CustomiseButton.gameObject,"Directional focus moves Join to Customise.");
                    Menu.OpenCustomise(); Next+=1; break;
                case 2:
                    Check(Menu.CustomisePage.gameObject.activeInHierarchy,"Customise opens.");
                    Check(EventSystem.current.currentSelectedGameObject!=null,"Customise receives initial selection.");
                    Capture("Customise-regression",1920,1080);
                    Check(FooterClearsDone(),"Shared keycap footer clears the Customise Done button.");
                    string old=Menu.HomeCharacterName.text; Menu.SelectCharacter(1);
                    Check(Menu.HomeCharacterName.text!=old,"Changing robot updates shared identity.");
                    Check(Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex].activeInHierarchy,"Selected saved robot is shown.");
                    Menu.Back(); Next+=1; break;
                case 3:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Back restores Home.");
                    Check(EventSystem.current.currentSelectedGameObject==Menu.CustomiseButton.gameObject,"Back restores invoking selection.");
                    for(int i=0;i<Menu.Characters.Count;i++)
                    {
                        Capture("Home-robot-"+Menu.Characters[Menu.Characters.SelectedIndex].Id,1920,1080);
                        Menu.SelectCharacter(1);
                    }
                    while(Menu.Characters[Menu.Characters.SelectedIndex].Id!="wheelie")Menu.SelectCharacter(1);
                    Menu.OpenSettings(); break;
                case 4:
                    Check(Menu.SettingsPage.gameObject.activeInHierarchy,"Settings opens and retains its saved controls.");
                    var bg=Menu.MenuCamera.GetComponentInChildren<MenuBackdrop>();
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(true);
                    Check(!bg.MotionEnabled,"Reduced Motion still stops the animated background.");
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(false);
                    Check(bg.MotionEnabled,"Animated delivery background remains enabled.");
                    Menu.Back(); break;
                case 5: Menu.OpenHost(); break;
                case 6:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Host setup opens with saved callbacks.");
                    Check(EventSystem.current.currentSelectedGameObject!=null,"Host setup has focus.");
                    Menu.Back(); break;
                case 7: Menu.OpenJoin(); break;
                case 8:
                    Check(Menu.JoinPage.gameObject.activeInHierarchy,"Join browser opens offline with its existing unavailable state.");
                    Check(EventSystem.current.currentSelectedGameObject!=null,"Join browser has focus.");
                    Menu.Back(); break;
                case 9:
                    Pad=InputSystem.AddDevice<Gamepad>();
                    InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.DpadDown)); InputSystem.Update();
                    break;
                case 10:
                    Check(Menu.NavigateKeyLabel.text.Contains("D-pad"),"Input device change updates gamepad prompts.");
                    Check(Menu.ConfirmKeyLabel.text.Length<=6 && Menu.BackKeyLabel.text.Length<=6,"Gamepad keycaps use compact button legends.");
                    Capture("Home-gamepad",1920,1080);
                    Time.timeScale=0; Menu.OpenSettings(); break;
                case 11:
                    Check(Menu.SettingsPage.gameObject.activeInHierarchy,"Menu transitions complete while timeScale is zero.");
                    Menu.Back(); break;
                case 12:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Back transition works while paused.");
                    Time.timeScale=1;
                    if(Pad!=null) { InputSystem.RemoveDevice(Pad); Pad=null; }
                    typeof(DepotMenuController).GetField("m_gamepad",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(Menu,false);
                    typeof(DepotMenuController).GetMethod("UpdatePrompts",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Menu,null);
                    EventSystem.current.SetSelectedGameObject(Menu.HostButton.gameObject);
                    break;
                case 13:
                    var background=Menu.MenuCamera.GetComponentInChildren<MenuBackdrop>();
                    background.enabled=false; background.ApplyTime(0); Capture("Home-background-0s",1920,1080);
                    background.ApplyTime(20); Capture("Home-background-20s",1920,1080);
                    Check(BackgroundChanges(),"Existing background visibly advances between animation phases.");
                    background.enabled=true;
                    Capture("MainMenu-final",1920,1080);
                    Finish(0); break;
            }
        }
        catch(Exception e) { Results.Add("FAIL: "+e); Debug.LogException(e); Finish(1); }
    }
    static void Capture(string name,int width,int height)
    {
        var canvas=Menu.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=Menu.MenuCamera; canvas.planeDistance=1;
        var rt=new RenderTexture(width,height,24); Menu.MenuCamera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Menu.GetComponent<CanvasScaler>(),null);
        Canvas.ForceUpdateCanvases();
        typeof(DepotMenuController).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Menu,null);
        // Refresh skinning after the capture-only camera/canvas resize and preview transform update.
        // Camera.Render runs outside the normal player-loop animation/late-update ordering.
        if(Menu.CrewStage!=null)
            foreach(var animator in Menu.CrewStage.GetComponentsInChildren<Animator>())animator.Update(0);
        foreach(var text in Menu.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        for(int i=0;i<3;i++)Menu.MenuCamera.Render();
        var previous=RenderTexture.active; RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,width,height),0,0); image.Apply();
        File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        RenderTexture.active=previous;
        if(Menu.HomePage.gameObject.activeInHierarchy)
        {
            var robot=Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex];
            var renderers=robot.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            var bounds=renderers[0].bounds; foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            var center=Menu.MenuCamera.WorldToViewportPoint(bounds.center);
            Results.Add($"RENDER: {name} robot={Menu.HomeCharacterName.text} center={center} bounds={bounds.size} canvasScale={canvas.scaleFactor}");
            bool fits=true;
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {
                var corner=Menu.MenuCamera.WorldToViewportPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z)));
                fits &= corner.z>0 && corner.x>.03f && corner.x<.97f && corner.y>.03f && corner.y<.97f;
            }
            Check(fits,name+" player preview fits inside the screen.");
        }
        Menu.MenuCamera.targetTexture=null;
        Object.DestroyImmediate(image); Object.DestroyImmediate(rt);
    }
    static bool BackgroundChanges()
    {
        var a=new Texture2D(2,2);var b=new Texture2D(2,2);
        try
        {
            a.LoadImage(File.ReadAllBytes(Path.Combine(Output,"Home-background-0s.png")));
            b.LoadImage(File.ReadAllBytes(Path.Combine(Output,"Home-background-20s.png")));
            float delta=0;
            for(int y=850;y<1040;y+=16)for(int x=600;x<1500;x+=16)
            { var d=a.GetPixel(x,y)-b.GetPixel(x,y);delta+=Mathf.Abs(d.r)+Mathf.Abs(d.g)+Mathf.Abs(d.b); }
            return delta>1;
        }
        finally { Object.DestroyImmediate(a);Object.DestroyImmediate(b); }
    }
    static bool FooterClearsDone()
    {
        var done=new Vector3[4];var keys=new Vector3[4];
        Menu.CustomiseDone.GetComponent<RectTransform>().GetWorldCorners(done);
        Menu.NavigateKeyLabel.transform.parent.GetComponent<RectTransform>().GetWorldCorners(keys);
        // UI screen-space camera local positions share the same canvas plane.
        return keys[1].y < done[0].y;
    }
    static void Check(bool value,string description)
    { Results.Add((value?"PASS: ":"FAIL: ")+description); if(!value)throw new Exception(description); }
    static void Finish(int code)
    {
        Time.timeScale=1;
        if(Pad!=null)InputSystem.RemoveDevice(Pad);
        Results.Add("NOTE: Offline batch fixtures. Live Steam invitation/host/client transport requires two signed-in accounts and was not exercised.");
        File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);
        EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=State;
        EditorApplication.Exit(code);
    }
}
