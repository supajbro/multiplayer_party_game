using System;
using System.IO;
using System.Reflection;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public sealed class CaptureTruckUI : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static string Output => Path.GetFullPath("../../Artifacts/TruckUICurrent/TruckUI.png");
    static CaptureTruckUI() { EditorApplication.playModeStateChanged += Changed; }
    public static void Run()
    {
        SessionState.SetBool("CaptureTruckUI", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CaptureTruckUI", false)) return;
        SessionState.SetBool("CaptureTruckUI", false);
        try { new GameObject("Read-only truck UI capture").AddComponent<CaptureTruckUI>().Setup(); }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    VehicleHud telemetry;
    TruckController truck;
    PlayerWeaponHudView view;
    int frame;
    Camera captureCamera;
    RenderTexture target;
    void Setup()
    {
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f,.65f,.72f);
        var light = new GameObject("Light").AddComponent<Light>(); light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(45,-30,0);
        var model = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Truck.prefab"));
        truck = model.GetComponent<TruckController>();
        foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled=false;
        foreach(var rb in model.GetComponentsInChildren<Rigidbody>()) rb.isKinematic=true;
        foreach(string name in new[]{"m_health","m_fuel"})
        {
            var sync=typeof(TruckController).GetField(name,Private | BindingFlags.Public).GetValue(truck);
            sync.GetType().GetProperty("Value").SetValue(sync,name=="m_health"?truck.Settings.MaxHealth:truck.Settings.MaxFuel);
        }
        var camera = new GameObject("Truck camera").AddComponent<Camera>(); camera.tag="MainCamera";
        captureCamera=camera;
        target=new RenderTexture(1920,1080,24);
        camera.targetTexture=target;
        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.12f,.16f,.22f);
        camera.fieldOfView=truck.Settings.CameraFieldOfView;
        var focus=truck.CameraTarget.position;
        camera.transform.position=focus + new Vector3(0,truck.Settings.CameraHeight,-truck.Settings.CameraDistance);
        camera.transform.LookAt(focus);
        var hud=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab"));
        var canvas=hud.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera; canvas.planeDistance=.5f;
        view=hud.GetComponent<PlayerWeaponHudView>(); view.PresentVehicleMode(true); view.PresentCurrency(0,0);
        if(view.m_deliveryEmptyState) view.m_deliveryEmptyState.SetActive(true);
        if(view.m_deliveryCount) view.m_deliveryCount.text="0";
        if(view.m_timerPanel) view.m_timerPanel.SetActive(false);
        // Call the existing telemetry renderer directly to avoid requiring network ownership in this isolated preview.
        var dummy=new GameObject("Telemetry renderer"); dummy.SetActive(false);
        telemetry=dummy.AddComponent<VehicleHud>();
        ShaderUtil.allowAsyncCompilation=false;
    }
    void Update()
    {
        if(!view) return;
        view.m_interactionPrompt?.Present("Hold E to Exit",0,truck.Settings.ExitHoldDuration);
        frame++;
        // Batch mode does not dispatch a Game View IMGUI repaint. Capture the
        // saved UGUI HUD even when the legacy telemetry pass is unavailable.
        if(frame==90 && !captured)
        {
            Canvas.ForceUpdateCanvases(); captureCamera.Render(); RenderTexture.active=target; Capture();
            File.WriteAllText(Path.ChangeExtension(Output,"txt"),"1920x1080 batch-rendered current truck prefab and vehicle-mode player HUD. Neutral background, stationary truck, no active deliveries. Legacy IMGUI speed/health telemetry cannot be captured by Camera.Render and is omitted. This is an isolated preview, not a live network session.");
        }
        if(frame>100 && captured) EditorApplication.Exit(0);
        if(frame>600) { Debug.LogError("Screenshot capture timed out"); EditorApplication.Exit(1); }
    }
    bool captured;
    void Capture()
    {
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1920,1080),0,0); image.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllBytes(Output,image.EncodeToPNG());
        RenderTexture.active=null; Destroy(image); captured=true;
    }
    void OnGUI()
    {
        if(!telemetry || !truck) return;
        bool save=frame>=90 && !captured && Event.current.type==EventType.Repaint;
        if(save) { Canvas.ForceUpdateCanvases(); captureCamera.Render(); RenderTexture.active=target; GL.PushMatrix(); GL.LoadPixelMatrix(0,1920,1080,0); }
        typeof(VehicleHud).GetMethod("EnsureStyles",Private).Invoke(telemetry,null);
        typeof(VehicleHud).GetMethod("DrawVehicleHud",Private).Invoke(telemetry,new object[]{truck});
        if(save) { GL.PopMatrix(); Capture(); }
    }
}
