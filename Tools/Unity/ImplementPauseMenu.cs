using System;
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

// Explicit batch-only authoring/review. No import or reload installation hooks.
public static class ImplementPauseMenu
{
    const string Path = "Assets/_Project/Prefabs/UI/PauseMenu.prefab";
    static Color Cream = new Color32(255,243,216,255), Navy = new Color32(20,41,54,255);
    static GameObject Root;
    static PauseMenuPresentation Motion;
    static SessionMenuView View;
    static Camera Camera;
    static string Output;
    static double Next;
    static int Step;
    static readonly BindingFlags Private = BindingFlags.Instance|BindingFlags.NonPublic;
    static System.Text.StringBuilder Results = new System.Text.StringBuilder();
    static void Guard() { if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets")) throw new Exception("Isolated batch project only"); }
    public static void Author()
    {
        Guard();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            var view = root.GetComponent<SessionMenuView>();
            var events = root.GetComponentInChildren<EventSystem>(true);
            foreach(Transform child in root.transform.Cast<Transform>().ToArray())
                if(child.gameObject != events.gameObject) Object.DestroyImmediate(child.gameObject);
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var backdrop = Rect("Gameplay contrast",root.transform,Vector2.zero,Vector2.zero);
            Stretch(backdrop);
            backdrop.gameObject.AddComponent<CanvasRenderer>();
            var scrim = backdrop.gameObject.AddComponent<PauseMenuScrim>();
            scrim.raycastTarget = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(new Color32(7,25,40,255),0),new GradientColorKey(Navy,1)},
                new[]{new GradientAlphaKey(.97f,0),new GradientAlphaKey(.88f,.28f),new GradientAlphaKey(.35f,.72f),new GradientAlphaKey(.28f,1)});
            var serialized = new SerializedObject(scrim); serialized.FindProperty("m_gradient").gradientValue=gradient; serialized.ApplyModifiedPropertiesWithoutUndo();
            var backdropOpacity = backdrop.gameObject.AddComponent<CanvasGroup>();
            var content = Rect("Pause content",root.transform,new Vector2(540,504),Vector2.zero);
            content.anchorMin=content.anchorMax=new Vector2(.075f,.5f); content.pivot=new Vector2(0,.5f);
            var opacity = content.gameObject.AddComponent<CanvasGroup>();
            var title = Rect("Title",content,new Vector2(540,104),new Vector2(0,252));
            var text = title.gameObject.AddComponent<TextMeshProUGUI>();
            text.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
            text.text="PAUSED"; text.fontSize=96; text.color=Cream; text.alignment=TextAlignmentOptions.MidlineLeft; text.raycastTarget=false;
            view.PrimaryButton=Action(content,"Resume",112,true);
            var settings=Action(content,"Settings",-16,false);
            view.ExitButton=Action(content,"Exit Game",-144,false);
            var controls=new[]{view.PrimaryButton,settings,view.ExitButton};
            for(int i=0;i<3;i++) controls[i].navigation=new Navigation {mode=Navigation.Mode.Explicit,selectOnUp=controls[(i+2)%3],selectOnDown=controls[(i+1)%3]};
            events.firstSelectedGameObject=view.PrimaryButton.gameObject;
            var module=events.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions(); module.deselectOnBackgroundClick=false;
            var motion=root.GetComponent<PauseMenuPresentation>()??root.AddComponent<PauseMenuPresentation>();
            motion.Content=content; motion.ContentOpacity=opacity; motion.BackdropOpacity=backdropOpacity; motion.SettingsButton=settings;
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
            PrefabUtility.SaveAsPrefabAsset(root,Path);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        EditorApplication.Exit(0);
    }
    static Button Action(Transform parent,string label,float y,bool primary)
    {
        var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/DepotMenu/DepotActionButton.prefab"));
        PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        root.transform.SetParent(parent,false); root.name=label;
        var rect=(RectTransform)root.transform;
        rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(0,y);rect.sizeDelta=new Vector2(540,104);
        var feedback=root.GetComponent<DepotMenuButton>();
        feedback.Label.text=label;feedback.Label.fontSize=48;feedback.Label.color=primary?Navy:Cream;
        var labelRect=feedback.Label.rectTransform;Stretch(labelRect);labelRect.offsetMin=new Vector2(42,0);labelRect.offsetMax=new Vector2(-20,0);
        var surface=root.transform.Find("Button face").GetComponent<TerminalScreenGraphic>();
        surface.color=primary?new Color32(255,191,71,255):new Color32(37,65,81,255);
        var pointer=(RectTransform)feedback.FocusPointer.transform;
        pointer.anchorMin=pointer.anchorMax=new Vector2(0,.5f);pointer.pivot=new Vector2(0,.5f);pointer.anchoredPosition=new Vector2(16,0);pointer.sizeDelta=new Vector2(32,64);
        feedback.FocusPointer.GetComponent<TMP_Text>().color=Cream;
        var button=root.GetComponent<Button>();button.transition=Selectable.Transition.None;button.onClick=new Button.ButtonClickedEvent();
        return button;
    }
    static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 position)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
        rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);rect.pivot=new Vector2(0,1);rect.sizeDelta=size;rect.anchoredPosition=position;return rect;
    }
    static void Stretch(RectTransform r) {r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    public static void Refine()
    {
        Guard();
        var root=PrefabUtility.LoadPrefabContents(Path);
        try
        {
            var motion=root.GetComponent<PauseMenuPresentation>();
            foreach(var button in new[]{root.GetComponent<SessionMenuView>().PrimaryButton,motion.SettingsButton,root.GetComponent<SessionMenuView>().ExitButton})
            {
                var feedback=button.GetComponent<DepotMenuButton>();
                feedback.Label.rectTransform.offsetMin=new Vector2(42,0);feedback.Label.rectTransform.offsetMax=new Vector2(-42,0);
                feedback.FocusPointer.GetComponent<TMP_Text>().alignment=TextAlignmentOptions.Center;
            }
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(new Color32(1,5,10,255),0),new GradientColorKey(new Color32(3,12,20,255),1)},
                new[]{new GradientAlphaKey(.97f,0),new GradientAlphaKey(.88f,.28f),new GradientAlphaKey(.35f,.72f),new GradientAlphaKey(.28f,1)});
            var serialized=new SerializedObject(root.GetComponentInChildren<PauseMenuScrim>());serialized.FindProperty("m_gradient").gradientValue=gradient;serialized.FindProperty("m_segments").intValue=64;serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,Path);AssetDatabase.SaveAssets();
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        EditorApplication.Exit(0);
    }
    public static void Review()
    {
        Guard();
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
        Root.SetActive(false);
        Camera=new GameObject("Review camera",typeof(Camera)).GetComponent<Camera>();Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=Color.gray;Camera.orthographic=true;
        var background=new GameObject("Gameplay photograph (capture fixture)",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        var bgCanvas=background.GetComponent<Canvas>();bgCanvas.renderMode=RenderMode.ScreenSpaceCamera;bgCanvas.worldCamera=Camera;bgCanvas.planeDistance=2;
        var image=Rect("Saved gameplay background",background.transform,Vector2.zero,Vector2.zero);Stretch(image);
        var raw=image.gameObject.AddComponent<RawImage>();raw.raycastTarget=false;
        var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes("../../Artifacts/SuburbsConceptImplementation/Implemented_Runtime_DepotFront.png"));raw.texture=texture;
        var canvas=Root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Camera;canvas.planeDistance=1;
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        View=Root.GetComponent<SessionMenuView>();Motion=Root.GetComponent<PauseMenuPresentation>();
        PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);Time.timeScale=0;Root.SetActive(true);
        Step=0;Next=EditorApplication.timeSinceStartup+.6;EditorApplication.update+=Tick;
    }
    static void Check(bool pass,string message) {Results.AppendLine((pass?"PASS: ":"FAIL: ")+message);if(!pass)throw new Exception(message);}
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.15;
        try
        {
            switch(Step++)
            {
                case 0:
                    Check(Mathf.Abs(Motion.Content.anchoredPosition.x)<.1f,"Entrance reaches saved position at timeScale zero");
                    Check(EventSystem.current.currentSelectedGameObject==View.PrimaryButton.gameObject,"Resume selected on open");
                    Check(Root.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"No missing saved components");
                    Capture("Pause-1920x1080",1920,1080);
                    Capture("Pause-1280x720",1280,720);Capture("Pause-1440x1080",1440,1080);Capture("Pause-2560x1080",2560,1080);
                    var move=new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down};
                    ExecuteEvents.Execute(View.PrimaryButton.gameObject,move,ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Motion.SettingsButton.gameObject,"Down reaches Settings");break;
                case 1:
                    Capture("Settings-focus",1920,1080);Motion.SettingsButton.onClick.Invoke();Check(Root.activeSelf,"Settings is an inert placeholder");
                    Check(Motion.SettingsButton.onClick.GetPersistentEventCount()==0,"No saved Settings callback");
                    ExecuteEvents.Execute(Motion.SettingsButton.gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);break;
                case 2:
                    Check(EventSystem.current.currentSelectedGameObject==View.ExitButton.gameObject,"Down reaches Exit Game");Capture("Exit-focus",1920,1080);
                    EventSystem.current.SetSelectedGameObject(View.PrimaryButton.gameObject);break;
                case 3:
                    // Deterministic animation phases use the same runtime function; actual elapsed motion checked above.
                    Apply(0);Capture("Entrance-start",1920,1080,false);
                    var startCorners=new Vector3[4];Motion.Content.GetWorldCorners(startCorners);
                    Check(startCorners.All(c=>Camera.WorldToViewportPoint(c).x<0),"Entrance starts fully offscreen including proportional anchor");
                    Apply(.07f);Capture("Entrance-mid",1920,1080,false);Apply(.28f);Capture("Entrance-end",1920,1080);
                    Root.SetActive(false);Root.SetActive(true);Apply(.04f);Root.SetActive(false);Root.SetActive(true);
                    Check(Motion.Content.anchoredPosition.x<0,"Rapid reopening immediately restarts entrance from left");Next=EditorApplication.timeSinceStartup+.5;break;
                case 4:
                    Check(Mathf.Abs(Motion.Content.anchoredPosition.x)<.1f,"Rapid reopened entrance completes");break;
                case 5:
                    Check(Mathf.Abs(Motion.Content.anchoredPosition.x)<.1f,"Rapid reopened entrance completes");
                    Root.SetActive(false);PlayerPrefs.SetInt("MainMenu.ReducedMotion",1);Root.SetActive(true);break;
                case 6:
                    Check(Mathf.Abs(Motion.Content.anchoredPosition.x)<.1f,"Reduced motion has no translation");Capture("Reduced-motion",1920,1080);
                    PlayerPrefs.SetInt("MainMenu.ReducedMotion",0);Time.timeScale=1;Finish(0);break;
            }
        }
        catch(Exception e){Debug.LogException(e);Results.AppendLine(e.ToString());Finish(1);}
    }
    static void Apply(float elapsed) {typeof(PauseMenuPresentation).GetMethod("ApplyEntrance",Private).Invoke(Motion,new object[]{elapsed});}
    static void Capture(string name,int width,int height,bool bounds=true)
    {
        var rt=new RenderTexture(width,height,24);Camera.targetTexture=rt;
        typeof(CanvasScaler).GetMethod("Handle",Private).Invoke(Root.GetComponent<CanvasScaler>(),null);Canvas.ForceUpdateCanvases();
        foreach(var text in Root.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        Camera.Render();Camera.Render();RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new UnityEngine.Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(System.IO.Path.Combine(Output,name+".png"),image.EncodeToPNG());
        if(bounds)foreach(var button in new[]{View.PrimaryButton,Motion.SettingsButton,View.ExitButton})
        {var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);foreach(var c in corners){var p=Camera.WorldToViewportPoint(c);Check(p.x>=.04f&&p.x<=.96f&&p.y>=.04f&&p.y<=.96f,name+" action inside safe area");}}
        RenderTexture.active=null;Camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
    }
    static void Finish(int exit) {File.WriteAllText(System.IO.Path.Combine(Output,"Validation.txt"),Results.ToString());EditorApplication.update-=Tick;EditorApplication.Exit(exit);}
}
