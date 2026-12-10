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

// Actual saved UI in batch Play mode. Populated lists use explicit offline fixture data.
public static class ReviewJoinGameConcept
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static DepotMenuController Menu;
    static List<DepotLobbyRow> Rows;
    static string Output;
    static bool Full, Failed;
    static int Step, JoinRequests;
    static double Next;
    static Gamepad Pad;
    static readonly List<string> Results=new();
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Use isolated batch copy.");
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);Full=args.Contains("--join-full-validation");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");Menu=Object.FindFirstObjectByType<DepotMenuController>();
        Check(Menu.JoinTitle!=null&&Menu.JoinShowcaseAnchor!=null&&Menu.BrowserEmptyTitle!=null,"Saved Join presentation references resolve through root prefab and scene.");
        Check(Menu.JoinPage.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Join screen has no missing scripts.");
        Menu.SteamBootstrapPrefab=null;
        PlayerSettings.companyName="CouchGuysMenuValidation";PlayerSettings.productName="JoinConceptReview";
        PlayerPrefs.SetString("Player.Character","wheelie");PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        Application.logMessageReceived+=Log;EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Menu=Object.FindFirstObjectByType<DepotMenuController>();Rows=(List<DepotLobbyRow>)typeof(DepotMenuController).GetField("m_rows",Private).GetValue(Menu);
        Next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;
    }
    static void Fixture(int count=4,bool ready=true,bool searching=false,bool busy=false,string error=null)
    {
        foreach(var row in Rows){row.gameObject.SetActive(false);Object.Destroy(row.gameObject);}Rows.Clear();
        for(int i=0;i<count;i++)
        {
            var row=Object.Instantiate(Menu.RowPrefab,Menu.BrowserRows,false);row.gameObject.SetActive(true);
            string name=i==0?"Alex":i==1?"Sam":i==2?"MovingDayCrewWithAReallyLongSteamName":i==3?"Riley":"Crew "+(i+1);
            row.Bind((ulong)(i+1),name,i==1?1:i==3?4:2,i==1?3:4,busy,()=>JoinRequests++);Rows.Add(row);
        }
        Present(ready,busy,searching,error);Menu.BrowserScroll.verticalNormalizedPosition=1;
        Focus(Rows.FirstOrDefault(r=>r.JoinButton.IsInteractable())?.JoinButton??(Menu.RefreshButton.IsInteractable()?Menu.RefreshButton:Menu.BrowserHostButton));
    }
    static void Present(bool ready,bool busy,bool searching,string error=null)
    {
        Menu.RefreshButton.interactable=ready&&!busy&&!searching;Menu.JoinBack.interactable=!busy;
        typeof(DepotMenuController).GetMethod("UpdateBrowserPresentation",Private).Invoke(Menu,new object[]{ready,busy,searching,error});
        Menu.ConnectionLabel.text=error??(!ready?"Steam unavailable":searching?"Searching...":busy?"Joining lobby...":"Steam connected");
        Menu.ConnectionLabel.color=error==null?Menu.ConnectionTextColor:Menu.ErrorTextColor;
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.65;
        try
        {
            switch(Step++)
            {
                case 0:Menu.Begin();Next+=1;break;
                case 1:Menu.OpenJoin();break;
                case 2:
                    Check(Menu.JoinPage.gameObject.activeInHierarchy,"Join Game opens through the existing navigation callback.");
                    Check(Menu.BrowserEmptyTitle.text.Contains("Steam"),"Unavailable service uses truthful offline copy.");
                    Capture("JoinGame-offline",1920,1080);
                    Menu.enabled=false;Fixture();break;
                case 3:
                    Check(Rows.Count==4&&Rows[3].IsFull&&!Rows[3].JoinButton.interactable,"Four fixture rows bind, and full lobby is disabled.");
                    Check(Menu.BrowserCount.text=="4 games found","Game count reflects bound rows.");
                    Capture("JoinGame-populated",1920,1080);Capture("JoinGame-1440x1080",1440,1080);
                    if(!Full){Finish();return;}
                    Capture("JoinGame-1280x720",1280,720);Capture("JoinGame-2560x1080",2560,1080);
                    Move(MoveDirection.Down);Check(Selected(Rows[1].JoinButton),"Down moves focus to next joinable row.");
                    ExecuteEvents.Execute(Rows[1].JoinButton.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                    Check(JoinRequests==1,"Submitting a bound row invokes its join callback once.");
                    Focus(Rows[2].JoinButton);Move(MoveDirection.Down);Check(!Selected(Rows[3].JoinButton),"Navigation skips Full row.");
                    Fixture(0);break;
                case 4:
                    Check(Menu.BrowserEmptyPanel.activeSelf&&!Menu.BrowserColumnHeadings.activeSelf,"Empty results replace table headings with saved empty-state panel.");
                    Check(Menu.BrowserEmptyTitle.text=="No public games found.","No results remains distinct from offline.");
                    Capture("JoinGame-empty",1920,1080);Capture("JoinGame-empty-4x3",1440,1080);
                    Present(true,false,true);break;
                case 5:
                    Check(!Menu.RefreshButton.interactable&&Menu.BrowserCount.text=="Searching...","Searching disables repeated refresh and labels progress.");
                    Capture("JoinGame-searching",1920,1080);
                    Fixture(4,true,false,true);break;
                case 6:
                    Check(Rows.All(r=>!r.JoinButton.interactable)&&!Menu.JoinBack.interactable,"Pending join disables all row actions and Back.");
                    Capture("JoinGame-joining",1920,1080);
                    Fixture(0,true,false,false,"Steam couldn't refresh the list. Please try again.");break;
                case 7:
                    Capture("JoinGame-error",1920,1080);Fixture(12);break;
                case 8:
                    Focus(Rows[11].JoinButton);Capture("JoinGame-scrolled-list",1920,1080,false);
                    var last=ScreenRect(Rows[11].GetComponent<RectTransform>());var viewport=ScreenRect(Menu.BrowserScroll.viewport);
                    Results.Add($"SCROLL: selected last row {last}, viewport {viewport}, content {Menu.BrowserScroll.content.anchoredPosition}");
                    Check(last.yMin>=viewport.yMin-1&&last.yMax<=viewport.yMax+1,"Controller selection scrolls the complete last row into view.");
                    Fixture();Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.DpadDown));InputSystem.Update();break;
                case 9:
                    Check(Menu.NavigateKeyLabel.text.Contains("D-pad"),"Controller input switches the shared boxed hints.");
                    Capture("JoinGame-gamepad",1920,1080);
                    InputSystem.RemoveDevice(Pad);Pad=null;
                    typeof(DepotMenuController).GetField("m_gamepad",Private).SetValue(Menu,false);typeof(DepotMenuController).GetMethod("UpdatePrompts",Private).Invoke(Menu,null);
                    Focus(Rows[0].JoinButton);ExecuteEvents.Execute(Rows[0].JoinButton.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerDownHandler);break;
                case 10:
                    Capture("JoinGame-pressed",1920,1080);
                    ExecuteEvents.Execute(Rows[0].JoinButton.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerUpHandler);
                    foreach(var robot in Enumerable.Range(0,Menu.Characters.Count))
                    {
                        while(Menu.Characters.SelectedIndex!=robot)Menu.SelectCharacter(1);
                        Capture("JoinGame-robot-"+Menu.Characters[robot].Id,1920,1080);Capture("JoinGame-robot-"+Menu.Characters[robot].Id+"-4x3",1440,1080);
                    }
                    while(Menu.Characters[Menu.Characters.SelectedIndex].Id!="wheelie")Menu.SelectCharacter(1);
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(true);Time.timeScale=0;Menu.Back();break;
                case 11:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Back restores Home while game time is paused.");
                    Check(Menu.Logo.sizeDelta==Menu.HomeLogoSize&&Menu.HintLabel.gameObject.activeSelf,"Home restores its saved chrome after Join.");
                    CaptureOther("Home-regression");Menu.OpenHost();break;
                case 12:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Host setup retains its existing navigation.");CaptureOther("Host-regression");Menu.Back();break;
                case 13:Menu.OpenCustomise();break;
                case 14:
                    Check(Menu.CustomisePage.gameObject.activeInHierarchy,"Customise remains reachable.");CaptureOther("Customise-regression");Menu.Back();break;
                case 15:Menu.OpenJoin();break;
                case 16:
                    Fixture();Menu.ReducedMotionToggle.SetIsOnWithoutNotify(false);Time.timeScale=1;break;
                case 17:Capture("JoinGame-final",1920,1080);Finish();break;
            }
        }
        catch(Exception e){Failed=true;Results.Add("FAIL: "+e);Debug.LogException(e);Finish();}
    }
    static void CaptureOther(string name)=>Capture(name,1920,1080,false,false);
    static void Capture(string name,int width,int height,bool fourRows=true,bool join=true)
    {
        var canvas=Menu.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Menu.MenuCamera;canvas.planeDistance=1;
        var rt=new RenderTexture(width,height,24);Menu.MenuCamera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",Private).Invoke(Menu.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Menu.BrowserRows as RectTransform);Canvas.ForceUpdateCanvases();
        typeof(DepotMenuController).GetMethod("LateUpdate",Private).Invoke(Menu,null);
        foreach(var animator in Menu.CrewStage.GetComponentsInChildren<Animator>())animator.Update(0);
        foreach(var text in Menu.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        foreach(var feedback in Menu.JoinPage.GetComponentsInChildren<DepotMenuButton>())
            typeof(DepotMenuButton).GetMethod("Update",Private).Invoke(feedback,null);
        for(int i=0;i<3;i++)Menu.MenuCamera.Render();
        var previous=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
        File.WriteAllBytes(Path.Combine(Output,name+".png"),texture.EncodeToPNG());RenderTexture.active=previous;
        if(join)CheckGeometry(name,fourRows);
        Menu.MenuCamera.targetTexture=null;Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);
    }
    static void CheckGeometry(string name,bool fourRows)
    {
        var camera=Menu.MenuCamera;var viewport=ScreenRect(Menu.BrowserScroll.viewport);
        Check(Rows.Count(r=>r.JoinButton.GetComponent<DepotMenuButton>().FocusBorder.enabled)<=1,name+" at most one lobby action has a focus highlight.");
        var robot=Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex];Vector2 min=new(float.MaxValue,float.MaxValue),max=new(float.MinValue,float.MinValue);
        foreach(var renderer in robot.GetComponentsInChildren<Renderer>().Where(r=>r.enabled))
        {
            var b=renderer.bounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
            {var p=camera.WorldToScreenPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
        }
        Results.Add($"BOUNDS {name}: robot {min}..{max}, list {viewport}");
        Check(min.x>viewport.xMax+8&&max.x<camera.pixelWidth*.99f&&min.y>ScreenRect(Menu.JoinCharacterName.rectTransform).yMax+12&&max.y<camera.pixelHeight*.89f,name+" complete robot clears browser, identity text, header and screen edges.");
        foreach(var row in Rows)
        {
            var host=ScreenRect(row.HostName.rectTransform);var crew=ScreenRect(row.PlayerCount.rectTransform);var action=ScreenRect(row.JoinButton.GetComponent<RectTransform>());
            Check(host.xMax+12<crew.xMin&&crew.xMax+12<action.xMin,name+" host/crew/action columns have separate bounded regions.");
            Check(!row.PlayerCount.isTextOverflowing&&!row.ActionLabel.isTextOverflowing,name+" crew count and action labels fit.");
            if(fourRows&&Rows.Count<=4)
            {
                var r=ScreenRect(row.GetComponent<RectTransform>());Check(r.yMin>=viewport.yMin-1&&r.yMax<=viewport.yMax+1,name+" full row fits the browser viewport.");
            }
        }
        if(Rows.Count==0)Check(!Menu.BrowserMessage.isTextOverflowing&&!Menu.BrowserEmptyTitle.isTextOverflowing,name+" empty/state copy fits.");
    }
    static Rect ScreenRect(RectTransform r)
    {
        var corners=new Vector3[4];r.GetWorldCorners(corners);var a=RectTransformUtility.WorldToScreenPoint(Menu.MenuCamera,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(Menu.MenuCamera,corners[2]);return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
    }
    static void Focus(Selectable target)=>EventSystem.current.SetSelectedGameObject(target.gameObject);
    static bool Selected(Selectable target)=>EventSystem.current.currentSelectedGameObject==target.gameObject;
    static void Move(MoveDirection direction)=>ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject,new AxisEventData(EventSystem.current){moveDir=direction},ExecuteEvents.moveHandler);
    static void Check(bool okay,string message){Results.Add((okay?"PASS: ":"FAIL: ")+message);if(!okay)throw new Exception(message);}
    static void Log(string message,string stack,LogType type){if((type==LogType.Error||type==LogType.Exception||type==LogType.Assert)&&!stack.Contains("UnityEditor.Search.SearchDatabase")){Failed=true;Results.Add("ERROR: "+message);}}
    static void Finish(){Time.timeScale=1;if(Pad!=null)InputSystem.RemoveDevice(Pad);EditorApplication.update-=Tick;Results.Add("NOTE: Offline batch Play mode. Populated browser rows are fixture data bound to the saved row prefab. No live Steam discovery/join or two-account test was run.");File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.Exit(Failed?1:0);}
}
