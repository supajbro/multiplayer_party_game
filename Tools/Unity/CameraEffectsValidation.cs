using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using CouchGuys.Feedback;
using CouchGuys.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit batch entry points. Never runs on import, reload, or Play mode entry.
public static partial class CameraEffectsValidation
{
    const string SettingsPath = "Assets/_Project/Prefabs/UI/Settings/SharedSettingsMenu.prefab";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static string Output;
    static readonly List<string> Results = new();
    static void Set(object o, string field, object value) => o.GetType().GetField(field, Private).SetValue(o, value);
    static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Private).GetValue(o);
    static void Call(object o, string method, params object[] args) => o.GetType().GetMethod(method, Private).Invoke(o, args);
    static void Check(bool value, string message) { if (!value) throw new Exception(message); Results.Add("PASS: " + message); }
    static void Setup()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))
            throw new Exception("Use isolated batch project only");
        var args = Environment.GetCommandLineArgs(); Output = args[Array.IndexOf(args, "--camera-output") + 1];
        Directory.CreateDirectory(Output);
        PlayerSettings.companyName = "CouchGuysCameraValidation";
        PlayerSettings.productName = "CameraEffectsValidation";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }
    public static void Author() => Run(true);
    public static void Review() => Run(false);
    static void Run(bool author)
    {
        try
        {
            Setup();
            if (author) AddSettingsRows();
            ValidateCamera(); RenderSettings(); RenderCamera();
            File.WriteAllLines(Path.Combine(Output,"Validation.txt"), Results);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (Output != null) File.WriteAllText(Path.Combine(Output,"Validation.txt"), string.Join("\n",Results)+"\nFAIL: "+e);
            EditorApplication.Exit(1);
        }
    }
    static void AddSettingsRows()
    {
        var root = PrefabUtility.LoadPrefabContents(SettingsPath);
        try
        {
            var view = root.GetComponent<SharedSettingsMenuView>();
            var tab = view.Tabs[0]; var rows = tab.Rows.ToList();
            if (!rows.Any(r => r.Key == SettingKey.CameraShake))
            {
                var row = Object.Instantiate(view.Tabs[4].Rows.First(r=>r.Slider!=null), tab.Page.transform);
                row.name = "Camera shake"; row.Key = SettingKey.CameraShake; row.Label.text = "Camera shake";
                row.Description = "Adjust camera kicks, landing dips and nearby impacts. Zero disables camera movement effects.";
                row.Slider.minValue = 0; row.Slider.maxValue = 1; row.ValueLabel.text = "100%";
                rows.Add(row);
            }
            if (!rows.Any(r => r.Key == SettingKey.DynamicFov))
            {
                var row = Object.Instantiate(tab.Rows[0], tab.Page.transform);
                row.name = "Dynamic FOV"; row.Key = SettingKey.DynamicFov; row.Label.text = "Dynamic FOV";
                row.Description = "Widen the view gently during driving, speed boosts and fast grapples. Reduced motion disables this.";
                rows.Add(row);
            }
            tab.Rows = rows.ToArray();
            for(int i=0;i<tab.Rows.Length;i++) ((RectTransform)tab.Rows[i].transform).anchoredPosition = new Vector2(0,-90*i);
            var reduced = view.Tabs[4].Rows.First(r=>r.Key==SettingKey.ReducedMotion);
            reduced.Description = "Disable camera reactions, dynamic FOV and speed streaks, and reduce menu animation.";
            PrefabUtility.SaveAsPrefabAsset(root,SettingsPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }
    static void ValidateCamera()
    {
        var settings = Resources.Load<GameFeelSettings>("Feedback/GameFeel");
        Check(settings != null,"Saved camera tuning asset resolves");
        var root = new GameObject("Camera validation player");
        var rig = new GameObject("Authored camera rig"); rig.transform.SetParent(root.transform,false);
        rig.transform.SetPositionAndRotation(new Vector3(2,2,-5),Quaternion.Euler(12,25,0));
        var motion = new GameObject("Cosmetic motion"); motion.transform.SetParent(rig.transform,false);
        var camera = new GameObject("Saved camera",typeof(Camera)).GetComponent<Camera>(); camera.transform.SetParent(motion.transform,false);
        camera.transform.localPosition = new Vector3(.1f,.2f,0);
        var feel = root.AddComponent<PlayerGameFeel>();
        try
        {
            Set(feel,"m_settings",settings); Set(feel,"m_camera",camera); Set(feel,"m_cameraMotion",motion.transform);
            Call(feel,"InitialiseActions");
            Ray before = PlayerGameFeel.AimRay(camera);
            Set(feel,"m_bump",new Vector3(100,-100,100)); Set(feel,"m_angles",new Vector3(70,-80,90));
            Call(feel,"ApplyMotion",1f);
            Check(motion.transform.localPosition.magnitude<=settings.MaximumPositionOffset+.0001f,"Combined positional effects obey global limit");
            Check(Quaternion.Angle(motion.transform.localRotation,Quaternion.identity)<=settings.MaximumAngleOffset+.01f,"Combined angular effects obey global limit");
            Check(Mathf.Abs(Mathf.DeltaAngle(motion.transform.localEulerAngles.z,0))<.01f,"Camera reactions preserve a level horizon");
            Ray after = PlayerGameFeel.AimRay(camera);
            Check(Vector3.Distance(before.origin,after.origin)<.0001f && Vector3.Angle(before.direction,after.direction)<.001f,"Cosmetic reactions do not change aim ray");
            Call(feel,"ApplyMotion",0f);
            Check(motion.transform.localPosition==Vector3.zero && motion.transform.localRotation==Quaternion.identity,"Zero motion preference removes all positional and angular effects");
            foreach(float frame in new[]{1f/30f,1f/60f,1f/144f,.2f})
            {
                Call(feel,"ResetMotion"); Set(feel,"m_bumpVelocity",new Vector3(2,2,2)); Set(feel,"m_liftVelocity",-2f);
                for(int i=0;i<Mathf.CeilToInt(2f/frame);i++) Call(feel,"StepMotion",frame);
                Check(Get<Vector3>(feel,"m_bump").magnitude<.001f && Mathf.Abs(Get<float>(feel,"m_lift"))<.001f,"Spring settles after impacts at frame interval "+frame);
            }
            camera.fieldOfView=69;Set(feel,"m_lastFov",69f);Set(feel,"m_fovOffset",4f);Set(feel,"m_fovApplied",true);Call(feel,"RemoveFov");
            Check(Mathf.Approximately(camera.fieldOfView,65),"Dynamic FOV restores authored baseline");
            camera.fieldOfView=48;Set(feel,"m_lastFov",69f);Set(feel,"m_fovOffset",4f);Set(feel,"m_fovApplied",true);Call(feel,"RemoveFov");
            Check(camera.fieldOfView==48,"Dispatcher FOV is preserved");
            Call(feel,"ResetMotion"); feel.Damage(1,Vector3.right);
            Check(Get<Vector3>(feel,"m_angleVelocity")==Vector3.zero,"Unowned player rejects damage camera reactions");
            var defaults=GameSettings.Defaults(); Check(defaults[SettingKey.CameraShake]==1 && defaults[SettingKey.DynamicFov]==1,"New comfort preferences default on");
            Check(GameSettings.Clamp(SettingKey.CameraShake,-1)==0 && GameSettings.Clamp(SettingKey.CameraShake,2)==1,"Shake intensity is bounded");
            var view=AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(SettingsPath);
            var rows=view.Tabs.SelectMany(t=>t.Rows).ToArray();
            Check(rows.Select(r=>r.Key).Distinct().Count()==rows.Length && rows.Length==(int)SettingKey.Count-1,"Settings prefab exposes each supported preference exactly once");
        }
        finally { Object.DestroyImmediate(root); }
    }
    static void RenderSettings()
    {
        var view=Object.Instantiate(AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(SettingsPath));
        view.gameObject.SetActive(true); view.PanelOpacity.alpha=1;
        view.Confirmation.SetActive(false);
        for(int i=0;i<view.Tabs.Length;i++)view.Tabs[i].Page.SetActive(i==0);
        view.SectionTitle.text="GAMEPLAY";
        view.DescriptionLabel.text="Camera shake controls impact movement. Dynamic FOV controls speed-based widening.";
        var defaults=GameSettings.Defaults();
        typeof(SharedSettingsMenuView).GetProperty("Draft").SetValue(view,defaults);
        Set(view,"m_openSnapshot",defaults.Copy());
        view.ShowTab(0);
        view.DescriptionLabel.text="Camera shake controls impact movement. Dynamic FOV controls speed-based widening.";
        foreach(var row in view.Tabs.SelectMany(t=>t.Rows))row.Refresh(defaults);
        var camera = new GameObject("Settings render camera",typeof(Camera)).GetComponent<Camera>();
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.075f,.09f);
        // Actual Unity-rendered depot behind the settings scrim, for background contrast review.
        string backdropPath=Path.GetFullPath("../../Artifacts/CameraEffects/Pass02/Camera-rest.png");
        Texture2D backdrop=null;
        if(File.Exists(backdropPath))
        {
            backdrop=new Texture2D(2,2);backdrop.LoadImage(File.ReadAllBytes(backdropPath));
            var background=new GameObject("Rendered depot backdrop",typeof(RectTransform),typeof(RawImage));
            background.transform.SetParent(view.transform,false);background.transform.SetAsFirstSibling();
            var rect=(RectTransform)background.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=background.GetComponent<RawImage>();image.texture=backdrop;image.raycastTarget=false;
        }
        foreach(var canvas in view.GetComponentsInChildren<Canvas>(true))
        { canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1; }
        try
        {
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1440,1080),new Vector2Int(2560,1080)})
                Capture(camera,"Settings-"+size.x+"x"+size.y,size.x,size.y);
            defaults[SettingKey.SettingsTextScale]=1.2f;
            foreach(var row in view.Tabs.SelectMany(t=>t.Rows))row.Refresh(defaults);
            Capture(camera,"Settings-large-text",1280,720);
        }
        finally { Object.DestroyImmediate(view.gameObject);Object.DestroyImmediate(camera.gameObject);if(backdrop!=null)Object.DestroyImmediate(backdrop); }
    }
    static void RenderCamera()
    {
        var settings=Resources.Load<GameFeelSettings>("Feedback/GameFeel");
        var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab"));
        var feel=player.GetComponent<PlayerGameFeel>();
        var camera=Get<Camera>(feel,"m_camera"); var motion=Get<Transform>(feel,"m_cameraMotion");
        Call(feel,"InitialiseActions");
        var depot=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"));
        depot.transform.position=Vector3.zero;
        player.transform.position=new Vector3(-5,0,5);
        foreach(var canvas in depot.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);
        foreach(var lod in depot.GetComponentsInChildren<LODGroup>(true))lod.ForceLOD(0);
        var light=new GameObject("Validation sun",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=2;light.transform.rotation=Quaternion.Euler(40,-30,0);
        Vector3 cameraPosition=new Vector3(-8,2.4f,-5.8f), cameraTarget=new Vector3(-1,2,9.5f);
        camera.transform.parent.parent.SetPositionAndRotation(cameraPosition,Quaternion.LookRotation(cameraTarget-cameraPosition));
        camera.enabled=true;
        try
        {
            Capture(camera,"Camera-rest",1920,1080);
            Set(feel,"m_liftVelocity",-settings.MaximumLandingDip*32);Call(feel,"StepMotion",.05f);Call(feel,"ApplyMotion",1f);
            Capture(camera,"Camera-landing-mid",1920,1080);
            Call(feel,"ResetMotion");Set(feel,"m_bumpVelocity",new Vector3(1,.4f,-1.5f));Set(feel,"m_angleVelocity",new Vector3(-50,12,0));Call(feel,"StepMotion",.04f);Call(feel,"ApplyMotion",1f);
            Capture(camera,"Camera-explosion-mid",1920,1080);
            for(int i=0;i<120;i++)Call(feel,"StepMotion",1f/60);Call(feel,"ApplyMotion",1f);
            Capture(camera,"Camera-recovered",1920,1080);
            Call(feel,"ResetMotion");Set(feel,"m_deliveryAge",settings.DeliveryCameraDuration*.5f);Call(feel,"ApplyMotion",1f);
            Capture(camera,"Camera-delivery-mid",1920,1080);
            Check(motion.localPosition.z<0,"Delivery celebration pulls camera backward");
        }
        finally {Object.DestroyImmediate(player);Object.DestroyImmediate(depot);Object.DestroyImmediate(light.gameObject);}
    }
    static void Capture(Camera camera,string name,int width,int height)
    {
        var rt=new RenderTexture(width,height,24);camera.targetTexture=rt;
        Canvas.ForceUpdateCanvases();camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
        File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        RenderTexture.active=previous;camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        Results.Add("RENDER: "+name);
    }
}
