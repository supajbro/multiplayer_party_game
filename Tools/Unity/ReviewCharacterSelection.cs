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

public static class ReviewCharacterSelection
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static DepotMenuController Menu;static string Output;static int Step;static double Next;static bool Failed;static Gamepad Pad;
    static readonly List<string> Results=new();
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Isolated batch copy only.");
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");Menu=Object.FindFirstObjectByType<DepotMenuController>();
        Check(Menu.SelectionView!=null&&Menu.SelectionView.Choices.Length==3,"Saved view and three portrait controls resolve through scene/prefab.");
        Check(Menu.CustomisePage.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"No missing scripts on character selection.");
        Check(Menu.SelectionView.Choices.All(c=>c.Portrait.sprite!=null),"Every saved portrait has its actual rendered model sprite.");
        Menu.SteamBootstrapPrefab=null;PlayerSettings.companyName="CouchGuysMenuValidation";PlayerSettings.productName="CharacterSelectionReview";
        PlayerPrefs.SetString("Player.Character","wheelie");PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        Application.logMessageReceived+=Log;EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state){if(state!=PlayModeStateChange.EnteredPlayMode)return;Menu=Object.FindFirstObjectByType<DepotMenuController>();Next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.65;
        try
        {
            switch(Step++)
            {
                case 0:Menu.Begin();Next+=1;break;
                case 1:Menu.OpenCustomise();break;
                case 2:
                    Check(Menu.CustomisePage.gameObject.activeInHierarchy,"Existing Customise callback opens the updated screen.");
                    Check(EventSystem.current.currentSelectedGameObject==Menu.CustomiseDone.gameObject,"Done has initial focus.");
                    Capture("Customise-wheelie",1920,1080);Capture("Customise-720p",1280,720);Capture("Customise-ultrawide",2560,1080);Capture("Customise-4x3",1440,1080);
                    Menu.SelectionView.Choices[0].Button.onClick.Invoke();break;
                case 3:
                    Check(Menu.Characters.SelectedIndex==0&&PlayerPrefs.GetString("Player.Character")==Menu.Characters[0].Id,"Portrait callback selects and automatically saves Couch Guy.");
                    Capture("Customise-couch-guy",1920,1080);Capture("Customise-couch-guy-4x3",1440,1080);
                    Menu.SelectionView.Choices[2].Button.onClick.Invoke();break;
                case 4:
                    Check(Menu.Characters.SelectedIndex==2,"Third portrait selects Hover Delivery.");Capture("Customise-hover-delivery",1920,1080);Capture("Customise-hover-delivery-4x3",1440,1080);
                    Menu.NextCharacter.onClick.Invoke();Check(Menu.Characters.SelectedIndex==0,"Next wraps last character to first.");Menu.PreviousCharacter.onClick.Invoke();Check(Menu.Characters.SelectedIndex==2,"Previous wraps first character to last.");
                    EventSystem.current.SetSelectedGameObject(Menu.SelectionView.Choices[0].Button.gameObject);
                    ExecuteEvents.Execute(Menu.SelectionView.Choices[0].Button.gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Right},ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Menu.SelectionView.Choices[1].Button.gameObject,"Directional navigation reaches the next portrait.");
                    ExecuteEvents.Execute(Menu.SelectionView.Choices[1].Button.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);break;
                case 5:
                    Check(Menu.Characters.SelectedIndex==1,"Submitting portrait selects Wheelie.");Capture("Customise-portrait-focus",1920,1080);
                    EventSystem.current.SetSelectedGameObject(Menu.CustomiseDone.gameObject);Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.DpadDown));InputSystem.Update();break;
                case 6:
                    Check(Menu.NavigateKeyLabel.text.Contains("D-pad"),"Gamepad input updates saved keycaps.");Capture("Customise-gamepad",1920,1080);InputSystem.RemoveDevice(Pad);Pad=null;
                    typeof(DepotMenuController).GetField("m_gamepad",Private).SetValue(Menu,false);typeof(DepotMenuController).GetMethod("UpdatePrompts",Private).Invoke(Menu,null);
                    Menu.ReducedMotionToggle.SetIsOnWithoutNotify(true);Time.timeScale=0;Menu.CustomiseDone.onClick.Invoke();break;
                case 7:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Done returns to Home while paused.");Check(Menu.Logo.sizeDelta==Menu.HomeLogoSize&&Menu.HintLabel.gameObject.activeSelf,"Home chrome is restored.");Capture("Home-regression",1920,1080,false);Menu.OpenJoin();break;
                case 8:Check(Menu.JoinPage.gameObject.activeInHierarchy,"Join remains reachable.");Capture("Join-regression",1920,1080,false);Menu.Back();break;
                case 9:Menu.OpenHost();break;
                case 10:Check(Menu.HostPage.gameObject.activeInHierarchy,"Host remains reachable.");Capture("Host-regression",1920,1080,false);Menu.Back();break;
                case 11:Menu.OpenCustomise();break;
                case 12:
                    Check(Menu.Characters.SelectedIndex==1,"Saved robot persists when reopening Customise.");Menu.SelectionView.BackButton.onClick.Invoke();break;
                case 13:
                    Check(Menu.HomePage.gameObject.activeInHierarchy,"Top Back uses the existing return flow.");Time.timeScale=1;Menu.ReducedMotionToggle.SetIsOnWithoutNotify(false);Menu.OpenCustomise();break;
                case 14:
                    EventSystem.current.SetSelectedGameObject(Menu.CustomiseDone.gameObject);Capture("Customise-final",1920,1080);Finish();break;
            }
        }
        catch(Exception e){Failed=true;Results.Add("FAIL: "+e);Debug.LogException(e);Finish();}
    }
    static void Capture(string name,int width,int height,bool selection=true)
    {
        var canvas=Menu.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Menu.MenuCamera;canvas.planeDistance=1;
        var rt=new RenderTexture(width,height,24);Menu.MenuCamera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",Private).Invoke(Menu.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();typeof(DepotMenuController).GetMethod("LateUpdate",Private).Invoke(Menu,null);
        foreach(var animator in Menu.CrewStage.GetComponentsInChildren<Animator>())animator.Update(0);
        foreach(var text in Menu.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        foreach(var feedback in Menu.CustomisePage.GetComponentsInChildren<DepotMenuButton>())typeof(DepotMenuButton).GetMethod("Update",Private).Invoke(feedback,null);
        for(int i=0;i<3;i++)Menu.MenuCamera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());RenderTexture.active=previous;
        if(selection)ValidateGeometry(name);
        Menu.MenuCamera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
    static void ValidateGeometry(string name)
    {
        var view=Menu.SelectionView;var region=Rect(view.PreviewRegion);Vector2 min=new(float.MaxValue,float.MaxValue),max=new(float.MinValue,float.MinValue);
        var robot=Menu.CrewStage.SoloRobots[Menu.Characters.SelectedIndex];
        foreach(var renderer in robot.GetComponentsInChildren<Renderer>().Where(r=>r.enabled))
        {var b=renderer.bounds;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){var p=Menu.MenuCamera.WorldToScreenPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));min=Vector2.Min(min,p);max=Vector2.Max(max,p);}}
        Results.Add($"BOUNDS {name}: robot {min}..{max}; reserved {region}");
        Check(min.x>=region.xMin&&max.x<=region.xMax&&min.y>=region.yMin&&max.y<=region.yMax,name+" full robot stays in its reserved preview region.");
        var silhouette=UnityEngine.Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        foreach(var control in Menu.CustomisePage.GetComponentsInChildren<Button>())Check(!silhouette.Overlaps(Rect(control.GetComponent<RectTransform>())),name+" robot clears "+control.name);
        Check(!Menu.CharacterName.isTextOverflowing&&!Menu.CharacterDescription.isTextOverflowing&&!Menu.CharacterIndex.isTextOverflowing,name+" character information fits fixed regions.");
        Check(view.Choices.Count(c=>c.SelectedBorder.enabled)==1,name+" exactly one portrait denotes saved selection.");
        Check(view.Choices[Menu.Characters.SelectedIndex].SelectedBorder.enabled,name+" portrait marker matches catalog selection.");
        foreach(var choice in view.Choices)Check(!choice.Name.isTextOverflowing,name+" portrait label fits: "+choice.CharacterId);
    }
    static UnityEngine.Rect Rect(RectTransform transform){var corners=new Vector3[4];transform.GetWorldCorners(corners);var a=RectTransformUtility.WorldToScreenPoint(Menu.MenuCamera,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(Menu.MenuCamera,corners[2]);return UnityEngine.Rect.MinMaxRect(a.x,a.y,b.x,b.y);}
    static void Check(bool okay,string message){Results.Add((okay?"PASS: ":"FAIL: ")+message);if(!okay)throw new Exception(message);}
    static void Log(string message,string stack,LogType type){if((type==LogType.Error||type==LogType.Exception||type==LogType.Assert)&&!stack.Contains("UnityEditor.Search.SearchDatabase")){Failed=true;Results.Add("ERROR: "+message);}}
    static void Finish(){EditorApplication.update-=Tick;Time.timeScale=1;if(Pad!=null)InputSystem.RemoveDevice(Pad);Results.Add("NOTE: Offline runtime validation; live Steam crew publication and two-account return-to-lobby behavior were not exercised.");File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.Exit(Failed?1:0);}
}
