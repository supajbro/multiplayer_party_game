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
public sealed class CaptureHoverboardHealthGameplay : MonoBehaviour
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static bool AlignmentReview => true;
    static string Output => Path.GetFullPath("../../Artifacts/UIReview/HoverboardHealth/Pass03/Hoverboard-Critical.png");
    static CaptureHoverboardHealthGameplay() { EditorApplication.playModeStateChanged += Changed; }
    public static void Run()
    {
        SessionState.SetBool("CaptureHoverboardHealthGameplay", true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CaptureHoverboardHealthGameplay", false)) return;
        SessionState.SetBool("CaptureHoverboardHealthGameplay", false);
        try { new GameObject("Read-only truck UI capture").AddComponent<CaptureHoverboardHealthGameplay>().Setup(); }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    MagneticHoverboardController truck;
    PlayerWeaponHudView view;
    int frame;
    Camera captureCamera;
    RenderTexture target;
    void Setup()
    {
        if (AlignmentReview) Time.captureDeltaTime = .05f;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f,.65f,.72f);
        var light = new GameObject("Light").AddComponent<Light>(); light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(45,-30,0);
        var model = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab"));
        truck = model.GetComponent<MagneticHoverboardController>();
        foreach(var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled=false;
        foreach(var rb in model.GetComponentsInChildren<Rigidbody>()) rb.isKinematic=true;
        var camera = new GameObject("Truck camera").AddComponent<Camera>(); camera.tag="MainCamera";
        captureCamera=camera;
        target=new RenderTexture(1920,1080,24);
        camera.targetTexture=target;
        camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.55f,.73f,.88f);
        var ground=GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name="Preview ground"; ground.transform.position=new Vector3(0,-1.4f,0); ground.transform.localScale=new Vector3(60,.1f,60);
        var groundMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")); groundMaterial.color=new Color(.32f,.43f,.14f); ground.GetComponent<Renderer>().sharedMaterial=groundMaterial;
        var road=GameObject.CreatePrimitive(PrimitiveType.Cube); road.name="Preview road"; road.transform.position=new Vector3(0,-1.3f,0); road.transform.localScale=new Vector3(12,.1f,60);
        var roadMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")); roadMaterial.color=new Color(.14f,.16f,.18f); road.GetComponent<Renderer>().sharedMaterial=roadMaterial;
        camera.fieldOfView=55;
        var focus=truck.transform.position+Vector3.up*.8f;
        camera.transform.position=focus + new Vector3(0,3,-6);
        camera.transform.LookAt(focus);
        var hud=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab"));
        var canvas=hud.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera; canvas.planeDistance=.5f;
        view=hud.GetComponent<PlayerWeaponHudView>(); view.PresentVehicleMode(true,false); view.PresentHoverboardHealth(true,.18f,.2f); view.PresentCurrency(0,0);
        view.m_healthText.text="100 / 100"; view.m_healthBar.SetValue(1);
        view.m_ammoPanel.SetActive(false);
        if(view.m_deliveryEmptyState) view.m_deliveryEmptyState.SetActive(true);
        if(view.m_deliveryCount) view.m_deliveryCount.text="0";
        if(view.m_timerPanel) view.m_timerPanel.SetActive(false);
        ShaderUtil.allowAsyncCompilation=false;
    }
    void Update()
    {
        if(!view) return;
        view.m_interactionPrompt?.Present("Press E to Dismount Hoverboard",0,0);
        frame++;
        // Let normal UI lifecycle and layout settle before rendering the saved HUD.
        if(frame==90 && !captured)
        {
            Canvas.ForceUpdateCanvases(); captureCamera.Render(); RenderTexture.active=target; Capture();
            File.WriteAllText(Path.ChangeExtension(Output,"txt"),"1920x1080 Unity batch play-mode render of the saved hoverboard and PlayerWeaponHud prefabs. Synthetic ground/road, bright lighting, critical health fixture, ammo off. This is an isolated preview, not a live network session or a representative busy neighbourhood.");
        }
        if (AlignmentReview && frame == 100) view.PresentHoverboardHealth(true,1f,.2f);
        if (AlignmentReview && (frame == 120 || frame == 150))
        {
            Canvas.ForceUpdateCanvases(); captureCamera.Render(); RenderTexture.active=target;
            Capture(frame == 120 ? "Hoverboard-Healthy.png" : "Hoverboard-Healthy-WaveLater.png");
        }
        if(frame>(AlignmentReview ? 160 : 100) && captured) EditorApplication.Exit(0);
        if(frame>600) { Debug.LogError("Screenshot capture timed out"); EditorApplication.Exit(1); }
    }
    bool captured;
    void Capture(string filename = null)
    {
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1920,1080),0,0); image.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        File.WriteAllBytes(filename == null ? Output : Path.Combine(Path.GetDirectoryName(Output),filename),image.EncodeToPNG());
        RenderTexture.active=null; Destroy(image); captured=true;
    }
}
