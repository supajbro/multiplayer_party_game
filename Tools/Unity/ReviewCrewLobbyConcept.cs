using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Networking;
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

// Real batch Play-mode renders; roster snapshots are offline fixtures, not Steam connections.
public static class ReviewCrewLobbyConcept
{
    static DepotMenuController Menu;
    static string Output;
    static int Step, HierarchyCount;
    static bool Full, Failed;
    static bool JoinOnly;
    static double Next;
    static Gamepad Pad;
    static readonly List<string> Results=new();
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void RunJoin() { JoinOnly=true; Run(); }
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Isolated batch copy only");
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);Full=args.Contains("--crew-full-validation");
        Application.logMessageReceived+=Log;
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");Menu=Object.FindFirstObjectByType<DepotMenuController>();
        Check(Menu.LobbyPage.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Saved crew screen has no missing scripts.");
        Check(Menu.CrewView.Cards.All(c=>c.PreviewBounds!=null&&c.ReadyMark!=null&&c.EmptyLabel!=null),"Four editable preview regions and state graphics resolve through prefab references.");
        Menu.SteamBootstrapPrefab=null;
        PlayerSettings.companyName="CouchGuysMenuValidation";PlayerSettings.productName="CrewConceptReview";
        PlayerPrefs.SetString("Player.Character","wheelie");PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Menu=Object.FindFirstObjectByType<DepotMenuController>();Next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;
    }
    static LobbyCrewMember[] Roster(bool guest=false,bool ready=true,bool full=true,bool longNames=false)
    {
        var result=new List<LobbyCrewMember>{
            new LobbyCrewMember(1,longNames?"Jaden_ExtraordinarilyLongPlayerName":"Jaden","couch-guy",true,!guest,true),
            new LobbyCrewMember(2,longNames?"Alex_LongDeliveryCrewName":"Alex","wheelie",false,false,true),
            new LobbyCrewMember(3,longNames?"Sam_AReallyLongSteamDisplayName":"Sam","hover-delivery",false,guest,ready)};
        if(full)result.Add(new LobbyCrewMember(4,"Riley","couch-guy",false,false,true));
        return result.ToArray();
    }
    static void Show(IReadOnlyList<LobbyCrewMember> roster,int capacity=4,bool guest=false,bool loading=false)
    {
        Menu.StopAllCoroutines();Menu.enabled=false;
        foreach(var page in Menu.GetComponentsInChildren<DepotMenuPage>(true)){page.gameObject.SetActive(page==Menu.LobbyPage);page.Group.alpha=1;page.Group.interactable=page.Group.blocksRaycasts=true;}
        typeof(DepotMenuController).GetField("m_page",Private).SetValue(Menu,Menu.LobbyPage);
        typeof(DepotMenuController).GetMethod("SetChrome",Private).Invoke(Menu,new object[]{Menu.LobbyPage});
        Menu.CrewCount.text=$"{roster.Count} / {capacity} crew members";Menu.CrewView.Visibility.text="Friends Only  ·";
        Menu.CrewView.Present(roster,capacity,Menu.Characters,loading);
        Menu.CrewView.PresentActions(!guest,false,true,roster.All(m=>m.IsHost||m.IsReady),loading,roster.Count<capacity);
        Menu.CrewStage.Present(roster,capacity,Menu.Characters);
        EventSystem.current.SetSelectedGameObject(loading?null:Menu.StartButton.interactable?Menu.StartButton.gameObject:Menu.CrewView.ChangeRobot.gameObject);
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.65;
        try
        {
            switch(Step++)
            {
                case 0:Menu.Begin();Next+=1;break;
                case 1:
                    if(JoinOnly){Menu.OpenJoin();break;}
                    HierarchyCount=Menu.CrewStage.GetComponentsInChildren<Transform>(true).Length;
                    Capture("Home-regression",1920,1080,false);Show(Roster());break;
                case 2:
                    if(JoinOnly)
                    {
                        Check(Menu.JoinPage.gameObject.activeInHierarchy,"Current saved Join Game page opens.");
                        Capture("JoinGame-current-offline",1920,1080,false);
                        Results.Add("NOTE: Actual offline service state; no lobby rows or Steam availability were simulated.");
                        Finish();return;
                    }
                    Check(Menu.StartButton.interactable&&!Menu.InviteButton.interactable,"Ready host can start; inviting is disabled at full capacity.");
                    Check(EventSystem.current.currentSelectedGameObject==Menu.StartButton.gameObject,"Primary action has visible initial focus.");
                    Capture("Crew-full-ready",1920,1080);
                    if(!Full){Finish();return;}
                    Capture("Crew-1280x720",1280,720);Capture("Crew-2560x1080",2560,1080);Capture("Crew-1440x1080",1440,1080);
                    Show(Roster(false,false,false));break;
                case 3:
                    Check(!Menu.StartButton.interactable&&Menu.InviteButton.interactable,"Waiting host cannot start and can invite into open slot.");
                    Check(Menu.CrewView.Cards[3].Invite.gameObject.activeInHierarchy&&Menu.CrewView.Cards[3].EmptyLabel.activeInHierarchy,"Empty slot shows its saved invite button and label.");
                    Capture("Crew-waiting-empty",1920,1080);
                    EventSystem.current.SetSelectedGameObject(Menu.CrewView.ChangeRobot.gameObject);
                    ExecuteEvents.Execute(Menu.CrewView.ChangeRobot.gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Right},ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Menu.InviteButton.gameObject,"Right navigation moves Change Robot to Invite Friends.");
                    Show(Roster(true,false,false),4,true);break;
                case 4:
                    Check(Menu.StartButton.interactable&&Menu.StartButton.GetComponent<DepotMenuButton>().Label.text=="Ready Up","Guest gets an enabled Ready Up action.");
                    Check(Menu.CrewView.Cards[2].Role.text=="YOU"&&Menu.CrewView.Cards[2].LocalBorder.enabled,"Guest ownership follows the local member.");
                    Capture("Crew-guest-not-ready",1920,1080);
                    Menu.CrewView.PresentActions(false,true,false,true,false,true);
                    Check(Menu.StartButton.GetComponent<DepotMenuButton>().Label.text=="Unready","Ready guest can unready.");
                    Capture("Crew-guest-ready",1920,1080);
                    Menu.CrewView.PresentActions(false,true,false,true,false,true,"Steam invite failed. Please try again.");
                    Check(Menu.CrewView.ActionMessage.color==Menu.CrewView.ErrorColor,"Crew service errors remain visible in the footer.");
                    Capture("Crew-error",1920,1080);
                    Show(Roster(),4,false,true);break;
                case 5:
                    Check(!Menu.StartButton.interactable&&!Menu.InviteButton.interactable&&!Menu.LeaveButton.interactable&&!Menu.CrewView.ChangeRobot.interactable,"Loading locks all crew actions.");
                    Capture("Crew-loading",1920,1080);Show(Roster(false,true,true,true));break;
                case 6:
                    Capture("Crew-long-names-4x3",1440,1080);
                    Check(Menu.CrewView.Cards[0].Name.overflowMode==TextOverflowModes.Ellipsis,"Long Steam names use bounded ellipsis without wrapping over robots.");
                    Show(Roster().Take(2).ToArray(),2);break;
                case 7:
                    Check(!Menu.CrewView.Cards[2].Root.activeSelf&&!Menu.CrewStage.Slots[2].Root.activeSelf,"Two-player capacity hides unavailable saved bays.");
                    Capture("Crew-capacity-2",1920,1080);Show(Roster().Take(3).ToArray(),3);break;
                case 8:
                    Capture("Crew-capacity-3",1920,1080);Show(Roster().Take(1).ToArray());break;
                case 9:
                    Capture("Crew-host-alone",1920,1080);
                    Check(Menu.CrewStage.GetComponentsInChildren<Transform>(true).Length==HierarchyCount,"Roster changes retain the complete saved stage hierarchy.");
                    Show(Roster());
                    Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.DpadDown));InputSystem.Update();break;
                case 10:
                    Check(Menu.NavigateKeyLabel.text.Contains("D-pad"),"Gamepad input switches shared boxed prompts.");
                    Capture("Crew-gamepad",1920,1080);InputSystem.RemoveDevice(Pad);Pad=null;
                    for(int robot=0;robot<Menu.Characters.Count;robot++)
                    {
                        var members=Enumerable.Range(0,4).Select(i=>new LobbyCrewMember((ulong)(i+1),"Player "+(i+1),Menu.Characters[robot].Id,i==0,i==0,true)).ToArray();Show(members);
                        for(int phase=0;phase<3;phase++)
                        {
                            foreach(var a in Menu.CrewStage.GetComponentsInChildren<Animator>())a.Update(.5f);
                            Capture("Crew-all-"+Menu.Characters[robot].Id+"-pose"+phase,phase==2?1440:1920,1080);
                        }
                    }
                    Show(Roster());Time.timeScale=0;Menu.OpenCustomise();break;
                case 11:
                    Check(Menu.CustomisePage.gameObject.activeInHierarchy,"Change Robot opens the existing saved Customise page while paused.");
                    Capture("Customise-regression",1920,1080,false);Menu.Back();break;
                case 12:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Offline back flow restores Home.");
                    Check(Menu.Logo.sizeDelta==Menu.HomeLogoSize&&Menu.HintLabel.gameObject.activeSelf,"Leaving crew restores the normal shared menu chrome.");
                    Check(Menu.InputPrompts.rectTransform.anchoredPosition!=Menu.CrewView.PromptPosition,"Shared prompts restore their original menu position.");
                    Time.timeScale=1;Menu.OpenHost();break;
                case 13:
                    Check(Menu.HostPage.gameObject.activeInHierarchy,"Existing Host setup remains reachable.");
                    Capture("Host-regression",1920,1080,false);Show(Roster());break;
                case 14:Capture("Crew-final",1920,1080);Finish();break;
            }
        }
        catch(Exception e){Failed=true;Results.Add("FAIL: "+e);Debug.LogException(e);Finish();}
    }
    static void Capture(string name,int width,int height,bool crew=true)
    {
        var canvas=Menu.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Menu.MenuCamera;canvas.planeDistance=1;
        var rt=new RenderTexture(width,height,24);Menu.MenuCamera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",Private).Invoke(Menu.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
        if(crew)Menu.CrewStage.AlignWithCards(Menu.MenuCamera,Menu.CrewView);
        else typeof(DepotMenuController).GetMethod("LateUpdate",Private).Invoke(Menu,null);
        foreach(var a in Menu.CrewStage.GetComponentsInChildren<Animator>())a.Update(0);
        foreach(var text in Menu.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        for(int i=0;i<3;i++)Menu.MenuCamera.Render();
        var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        RenderTexture.active=previous;
        if(crew)CheckClearance(name);
        Menu.MenuCamera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
    static void CheckClearance(string name)
    {
        var camera=Menu.MenuCamera;
        for(int i=0;i<Menu.CrewStage.Slots.Length;i++)
        {
            var slot=Menu.CrewStage.Slots[i];if(!slot.Root.activeInHierarchy)continue;
            var corners=new Vector3[4];Menu.CrewView.Cards[i].PreviewBounds.GetWorldCorners(corners);
            Vector2 min=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),max=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
            var reserved=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            var card=Menu.CrewView.Cards[i];
            if(card.Occupied.activeInHierarchy)
            {
                foreach(var label in new[]{card.Name,card.Role,card.Robot,card.Status})
                {
                    label.rectTransform.GetWorldCorners(corners);
                    Vector2 a=RectTransformUtility.WorldToScreenPoint(camera,corners[0]),b=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                    Check(!reserved.Overlaps(Rect.MinMaxRect(a.x,a.y,b.x,b.y)),name+" "+label.name+" clears the reserved character region.");
                }
            }
            bool fits=true;Vector2 actualMin=new(float.MaxValue,float.MaxValue),actualMax=new(float.MinValue,float.MinValue);
            foreach(var renderer in slot.Root.GetComponentsInChildren<Renderer>())
            {
                if(!renderer.enabled)continue;
                var bounds=renderer.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                {
                    var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z));
                    var screen=camera.WorldToScreenPoint(point);
                    actualMin=Vector2.Min(actualMin,screen);actualMax=Vector2.Max(actualMax,screen);
                    bool pointFits=screen.z>0&&screen.x>=min.x&&screen.x<=max.x&&screen.y>=min.y&&screen.y<=max.y;
                    if(!pointFits)Results.Add($"OUTSIDE {renderer.name}: world bounds {bounds}, point {screen}");
                    fits&=pointFits;
                }
            }
            Results.Add($"BOUNDS {name} slot{i}: visible {actualMin}..{actualMax}, reserved {min}..{max}");
            Check(fits,name+" slot "+i+" entire rendered robot/ring stays inside reserved preview region.");
        }
        Check(!Menu.CrewView.ActionMessage.isTextOverflowing,name+" action message fits.");
        foreach(var card in Menu.CrewView.Cards.Where(c=>c.Occupied.activeInHierarchy))
            Check(!card.Robot.isTextOverflowing&&!card.Status.isTextOverflowing&&!card.Role.isTextOverflowing,name+" robot/status/role labels fit.");
    }
    static void Check(bool ok,string message){Results.Add((ok?"PASS: ":"FAIL: ")+message);if(!ok)throw new Exception(message);}
    static void Log(string message,string stack,LogType type){if((type==LogType.Error||type==LogType.Exception||type==LogType.Assert)&&!stack.Contains("UnityEditor.Search.SearchDatabase")){Failed=true;Results.Add("ERROR: "+message);}}
    static void Finish()
    {
        EditorApplication.update-=Tick;Time.timeScale=1;
        if(Pad!=null)InputSystem.RemoveDevice(Pad);
        Results.Add("NOTE: Offline roster presentation fixtures. Live two-account Steam invitations, ready synchronization and launch require a separate smoke test.");
        File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.Exit(Failed?1:0);
    }
}

