using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class ReviewSharedSettings
{
    static SharedSettingsMenuView View;
    static Camera Camera;
    static Button Caller;
    static EventSystem Outside;
    static GameObject Pause;
    static DepotMenuController Main;
    static bool MainContext;
    static string Output;
    static int Step;
    static double Next;
    static double EntranceDeadline;
    static readonly StringBuilder Results=new StringBuilder();
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Review()
    {
        MainContext=false;
        AuthorSharedSettings.Guard();var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Camera=new GameObject("Settings capture camera",typeof(Camera)).GetComponent<Camera>();Camera.orthographic=true;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=new Color(.02f,.04f,.06f);
        var background=new GameObject("Gameplay photograph fixture",typeof(RectTransform),typeof(Canvas));var canvas=background.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Camera;canvas.planeDistance=2;
        var image=new GameObject("Gameplay image",typeof(RectTransform),typeof(RawImage));image.transform.SetParent(background.transform,false);var rect=(RectTransform)image.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes("../../Artifacts/SuburbsConceptImplementation/Implemented_Runtime_DepotFront.png"));image.GetComponent<RawImage>().texture=texture;image.GetComponent<RawImage>().raycastTarget=false;
        Caller=new GameObject("Invoking Settings button",typeof(RectTransform),typeof(Button)).GetComponent<Button>();
        Outside=new GameObject("Invoking menu EventSystem",typeof(EventSystem)).GetComponent<EventSystem>();
        View=Object.Instantiate(AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(AuthorSharedSettings.PrefabPath));
        PlayerSettings.companyName="CouchGuysSettingsValidation";PlayerSettings.productName="SharedSettingsReview";
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        if(MainContext)
        {
            Main=Object.FindFirstObjectByType<DepotMenuController>();Camera=Main.MenuCamera;Step=0;Next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=MainTick;return;
        }
        Camera=GameObject.Find("Settings capture camera").GetComponent<Camera>();
        Caller=GameObject.Find("Invoking Settings button").GetComponent<Button>();Outside=GameObject.Find("Invoking menu EventSystem").GetComponent<EventSystem>();
        View=Object.FindObjectsByType<SharedSettingsMenuView>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
        Time.timeScale=0;GameSettings.Commit(GameSettings.Defaults());View.Open(Caller.gameObject);Step=0;Next=EditorApplication.timeSinceStartup+.6;EntranceDeadline=EditorApplication.timeSinceStartup+30;EditorApplication.update+=Tick;
    }
    static void Check(bool value,string message){Results.AppendLine((value?"PASS: ":"FAIL: ")+message);if(!value)throw new Exception(message);}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.2;
        if(Step==0&&View.PanelOpacity.alpha<.99f&&EditorApplication.timeSinceStartup<EntranceDeadline)return;
        try
        {
            switch(Step++)
            {
                case 0:
                    Check(!Outside.enabled,"Settings contains input by suspending the invoking EventSystem");
                    Check(View.PanelOpacity.alpha>.99f,"Settings entrance completes at timeScale zero");
                    Check(View.Tabs.Length==4,"Four saved tabs");
                    Check(View.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"No missing saved components");
                    for(int i=0;i<View.Tabs.Length;i++)
                    {
                        View.ShowTab(i);View.MenuEvents.SetSelectedGameObject(View.Tabs[i].Button.gameObject);Capture(View.Tabs[i].Title+"-1920x1080",1920,1080);
                        Check(View.Tabs.Count(t=>t.Page.activeSelf)==1,"Only selected "+View.Tabs[i].Title+" page active");
                        View.MenuEvents.SetSelectedGameObject(View.Tabs[i].Button.gameObject);
                        ExecuteEvents.Execute(View.Tabs[i].Button.gameObject,new AxisEventData(View.MenuEvents){moveDir=MoveDirection.Right},ExecuteEvents.moveHandler);
                        Check(View.MenuEvents.currentSelectedGameObject.transform.IsChildOf(View.Tabs[i].Page.transform),"Right navigation enters "+View.Tabs[i].Title+" settings");
                    }
                    View.ShowTab(2);View.MenuEvents.SetSelectedGameObject(View.Tabs[2].Button.gameObject);Capture("Audio-1280x720",1280,720);Capture("Audio-1440x1080",1440,1080);Capture("Audio-2560x1080",2560,1080);break;
                case 1:
                    View.Set(SettingKey.MasterVolume,.42f);View.Set(SettingKey.MusicVolume,.6f);View.Set(SettingKey.UiVolume,.7f);
                    View.Set(SettingKey.MouseSensitivity,2);View.Set(SettingKey.InvertY,1);
                    Check(Mathf.Abs(AudioListener.volume-.42f)<.01f,"Master volume previews immediately");
                    Check(GameSettings.AdjustLook(new Vector2(1,1),false)==new Vector2(2,-2),"Mouse sensitivity and invert Y affect look");
                    View.RequestBack();Check(View.Confirmation.activeSelf,"Unsaved changes require Apply/Discard/Cancel");Capture("Unsaved-confirmation",1920,1080);View.CancelModal();
                    Check(View.gameObject.activeSelf,"Cancel preserves settings screen and draft");
                    View.ShowTab(1);View.Set(SettingKey.DisplayMode,((int)View.Draft[SettingKey.DisplayMode]+1)%3);View.Apply();
                    Check(View.Confirmation.activeSelf&&!View.MainControls.interactable,"Display changes have contained confirmation");Capture("Display-confirmation",1920,1080);
                    typeof(SharedSettingsMenuView).GetField("m_deadline",Private).SetValue(View,Time.unscaledTime-.1f);break;
                case 2:
                    Check(!View.Confirmation.activeSelf,"Display timeout reverts automatically with timeScale zero");
                    Check(View.Draft[SettingKey.DisplayMode]==GameSettings.Saved[SettingKey.DisplayMode],"Timeout restores display mode");
                    Check(Mathf.Abs(View.Draft[SettingKey.MasterVolume]-.42f)<.01f,"Display revert preserves non-video draft");
                    View.Apply();Check(Mathf.Abs(GameSettings.Saved[SettingKey.MasterVolume]-.42f)<.01f,"Apply persists preferences");
                    View.ShowTab(2);View.RequestReset();Capture("Reset-tab-confirmation",1920,1080);View.Confirm();
                    Check(View.Draft[SettingKey.MusicVolume]==1,"Reset restores Audio defaults");
                    Check(View.Draft[SettingKey.InvertY]==1,"Reset preserves settings in other tabs");
                    View.RequestBack();View.Secondary();Check(!View.gameObject.activeSelf&&Outside.enabled,"Discard closes and restores invoking EventSystem");
                    Check(Outside.currentSelectedGameObject==Caller.gameObject,"Closing restores invoking selection");
                    View.Open(Caller.gameObject);break;
                case 3:
                    Check(Mathf.Abs(View.Draft[SettingKey.MasterVolume]-.42f)<.01f,"Reopening reloads saved changes, discarding reset preview");
                    View.RequestBack();
                    Pause=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PauseMenu.prefab"));
                    Pause.GetComponent<PauseMenuPresentation>().SettingsButton.onClick.Invoke();
                    Check(SharedSettingsMenuView.IsOpen,"Actual pause Settings button opens shared prefab");
                    var paused=SharedSettingsMenuView.Active;
                    Check(paused.GetComponent<Canvas>().overrideSorting||paused.GetComponent<Canvas>().isRootCanvas,"Pause settings uses its saved sorting order");
                    Check(Mathf.Abs(paused.Draft[SettingKey.MasterVolume]-.42f)<.01f,"Pause and menu use identical saved preferences");
                    paused.ShowTab(3);break;
                case 4:
                    var shared=SharedSettingsMenuView.Active;Capture("Pause-entry-controls",1920,1080,shared);
                    var settingsButton=Pause.GetComponent<PauseMenuPresentation>().SettingsButton;
                    shared.RequestBack();Check(Pause.activeSelf&&!SharedSettingsMenuView.IsOpen,"Back returns to pause without resuming game");
                    Check(EventSystem.current.currentSelectedGameObject==settingsButton.gameObject,"Pause Settings button focus restored");
                    Object.Destroy(Pause);break;
                case 5:
                    View.Open(Caller.gameObject);View.Set(SettingKey.DisplayMode,((int)View.Draft[SettingKey.DisplayMode]+1)%3);
                    View.RequestBack();View.Confirm();Check(View.Confirmation.activeSelf,"Apply-on-exit enters display confirmation");
                    View.gameObject.SetActive(false);View.Open(Caller.gameObject);View.Set(SettingKey.UiVolume,.55f);View.Apply();
                    Check(View.gameObject.activeSelf,"Interrupted display confirmation does not close the next settings session on Apply");
                    View.RequestBack();Time.timeScale=1;Finish(0);break;
            }
        }
        catch(Exception e){Results.AppendLine(e.ToString());Debug.LogException(e);Finish(1);}
    }
    static void Capture(string name,int width,int height,SharedSettingsMenuView view=null)
    {
        view=view??View;
        foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Camera;canvas.planeDistance=canvas.sortingOrder>0?1:2;}
        var rt=new RenderTexture(width,height,24);Camera.targetTexture=rt;
        foreach(var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None))typeof(CanvasScaler).GetMethod("Handle",Private).Invoke(scaler,null);
        Canvas.ForceUpdateCanvases();
        foreach(var text in view.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        foreach(var button in view.GetComponentsInChildren<DepotMenuButton>())typeof(DepotMenuButton).GetMethod("Update",Private).Invoke(button,null);
        Camera.Render();Camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new UnityEngine.Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        var corners=new Vector3[4];((RectTransform)view.PanelOpacity.transform).GetWorldCorners(corners);
        Check(corners.All(c=>{var p=Camera.WorldToViewportPoint(c);return p.x>=.049f&&p.x<=.951f&&p.y>=.049f&&p.y<=.951f;}),name+" panel fits 5% safe area");
        foreach(var row in view.Tabs.SelectMany(t=>t.Rows).Where(r=>r.gameObject.activeInHierarchy))
        {Check(!row.Label.isTextOverflowing,name+" label fits: "+row.Key);Check(!row.ValueLabel.isTextOverflowing,name+" value fits: "+row.Key);}
        RenderTexture.active=null;Camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
    }
    static void Finish(int code){File.WriteAllText(Path.Combine(Output,"Validation.txt"),Results.ToString());EditorApplication.update-=Tick;EditorApplication.Exit(code);}
    public static void MainMenu()
    {
        AuthorSharedSettings.Guard();MainContext=true;var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");Main=Object.FindFirstObjectByType<DepotMenuController>();Main.SteamBootstrapPrefab=null;
        PlayerSettings.companyName="CouchGuysSettingsValidation";PlayerSettings.productName="SharedSettingsReview";
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void MainTick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.8;
        try
        {
            switch(Step++)
            {
                case 0:Main.Begin();Next+=1;break;
                case 1:Outside=EventSystem.current;Main.SettingsButton.onClick.Invoke();break;
                case 2:
                    View=SharedSettingsMenuView.Active;Check(View!=null,"Actual main-menu Settings opens shared prefab");
                    Check(View.GetComponent<Canvas>().overrideSorting||View.GetComponent<Canvas>().isRootCanvas,"Main-menu settings uses its saved sorting order");
                    View.ShowTab(2);View.MenuEvents.SetSelectedGameObject(View.Tabs[2].Button.gameObject);Capture("Main-menu-Audio",1920,1080);View.ShowTab(1);View.MenuEvents.SetSelectedGameObject(View.Tabs[1].Button.gameObject);Capture("Main-menu-Video",1920,1080);
                    View.RequestBack();Check(Main.HomePage.gameObject.activeInHierarchy,"Closing settings keeps original Home page");
                    Check(EventSystem.current.currentSelectedGameObject==Main.SettingsButton.gameObject,"Main-menu Settings button focus restored");
                    Check(EventSystem.current==Outside && Outside.currentInputModule!=null,"Home input module survives closing Settings");
                    ExecuteEvents.Execute(Main.SettingsButton.gameObject,new BaseEventData(Outside),ExecuteEvents.submitHandler);
                    Check(SharedSettingsMenuView.IsOpen,"Settings reopens from Home");
                    SharedSettingsMenuView.Active.RequestBack();
                    ExecuteEvents.Execute(Main.HostButton.gameObject,new BaseEventData(Outside),ExecuteEvents.submitHandler);break;
                case 3:
                    Check(Main.HostPage.gameObject.activeInHierarchy,"Host opens after repeated Settings visits");
                    File.WriteAllText(Path.Combine(Output,"MainMenuValidation.txt"),Results.ToString());EditorApplication.update-=MainTick;EditorApplication.Exit(0);break;
            }
        }
        catch(Exception e){Results.AppendLine(e.ToString());Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"MainMenuValidation.txt"),Results.ToString());EditorApplication.Exit(1);}
    }
    public static void Refine()
    {
        AuthorSharedSettings.Guard();
        var root=PrefabUtility.LoadPrefabContents(AuthorSharedSettings.PrefabPath);
        foreach(var row in root.GetComponentsInChildren<SettingsRow>(true))
        {
            if(row.Slider!=null)
            {
                row.Slider.transform.Find("Track").GetComponent<Graphic>().raycastTarget=true;
                var area=(RectTransform)row.Slider.transform.Find("Handle area");area.sizeDelta=new Vector2(400,38);area.anchoredPosition=new Vector2(16,-13);
                row.Slider.handleRect.sizeDelta=new Vector2(38,0);
            }
            else if(row.CheckMark!=null)
            {
                Object.DestroyImmediate(row.CheckMark);
                var box=Rect("Toggle box",row.Increase.transform,22,18,28,28);Surface(box,new Color32(180,202,211,255),6).raycastTarget=false;
                Surface(Rect("Inset",box,2,2,24,24),new Color32(20,41,54,255),4).raycastTarget=false;
                var mark=Rect("Checked",box,0,0,28,28);row.CheckMark=mark.gameObject;
                Stroke(mark,8.5f,17.5f,10,-45);Stroke(mark,17,14,18,45);
            }
        }
        var view=root.GetComponent<SharedSettingsMenuView>();
        foreach(var tab in view.Tabs)
        {
            var marker=(RectTransform)tab.SelectedMark.transform;Object.DestroyImmediate(marker.GetComponent<Graphic>());
            marker.anchorMin=Vector2.zero;marker.anchorMax=Vector2.one;marker.offsetMin=marker.offsetMax=Vector2.zero;marker.SetAsFirstSibling();
            Surface(marker,new Color32(89,220,255,255),20).raycastTarget=false;
        }
        PrefabUtility.SaveAsPrefabAsset(root,AuthorSharedSettings.PrefabPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
    public static void FinalRefine()
    {
        AuthorSharedSettings.Guard();var root=PrefabUtility.LoadPrefabContents(AuthorSharedSettings.PrefabPath);
        var view=root.GetComponent<SharedSettingsMenuView>();var controls=view.Tabs[3];
        var unsupported=controls.Rows.FirstOrDefault(r=>r.Key==SettingKey.ControllerSensitivity);
        if(unsupported!=null){controls.Rows=controls.Rows.Where(r=>r!=unsupported).ToArray();Object.DestroyImmediate(unsupported.gameObject);}
        for(int i=0;i<controls.Rows.Length;i++)((RectTransform)controls.Rows[i].transform).anchoredPosition=new Vector2(0,-i*90);
        PrefabUtility.SaveAsPrefabAsset(root,AuthorSharedSettings.PrefabPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
    public static void Polish()
    {
        AuthorSharedSettings.Guard();var root=PrefabUtility.LoadPrefabContents(AuthorSharedSettings.PrefabPath);
        var rect=(RectTransform)root.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        root.GetComponent<Canvas>().overrideSorting=true;
        PrefabUtility.SaveAsPrefabAsset(root,AuthorSharedSettings.PrefabPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
    static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
    {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
    static TerminalScreenGraphic Surface(RectTransform rect,Color color,float radius)
    {if(rect.GetComponent<CanvasRenderer>()==null)rect.gameObject.AddComponent<CanvasRenderer>();var g=rect.gameObject.AddComponent<TerminalScreenGraphic>();g.color=color;var so=new SerializedObject(g);so.FindProperty("m_cornerRadius").floatValue=radius;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static void Stroke(Transform parent,float x,float y,float width,float angle)
    {var r=Rect("Check stroke",parent,x,y,width,4);r.pivot=new Vector2(.5f,.5f);r.localRotation=Quaternion.Euler(0,0,angle);Surface(r,new Color32(89,220,255,255),2).raycastTarget=false;}
}
