#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.ProceduralGeneration;
using CouchGuys.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public sealed class DeliveryArrowValidation : MonoBehaviour
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string Output = Path.GetFullPath("../../Artifacts/UIReview/DeliveryBeacons");
    static string Pass => Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--arrow-pass="))?.Split('=')[1] ?? "01";
    static DeliveryArrowValidation() => EditorApplication.playModeStateChanged += Changed;
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("DeliveryArrowValidation", true);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("DeliveryArrowValidation", false)) return;
        SessionState.SetBool("DeliveryArrowValidation", false);
        new GameObject("Arrow validation").AddComponent<DeliveryArrowValidation>();
    }
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        File.AppendAllText(Output + "/Pass" + Pass + "/checks.txt", "PASS: " + message + "\n");
    }
    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);
    static T Get<T>(object obj, string field) => (T)obj.GetType().GetField(field, Flags).GetValue(obj);
    static void Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, Flags).Invoke(obj, args);
    IEnumerator Start()
    {
        Directory.CreateDirectory(Output + "/Pass" + Pass);
        File.WriteAllText(Output + "/Pass" + Pass + "/checks.txt", "Saved prefab and production reconciliation checks\n");
        IEnumerator work = Validate();
        while (true)
        {
            object current;
            try { if (!work.MoveNext()) break; current = work.Current; }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); yield break; }
            yield return current;
        }
        EditorApplication.Exit(0);
    }
    IEnumerator Validate()
    {
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.65f, .7f, .75f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1f;
        sun.transform.rotation = Quaternion.Euler(50, -25, 0);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(0,-.25f,15);
        ground.transform.localScale = new Vector3(160,.5f,130);
        ground.GetComponent<Renderer>().material = Material(new Color(.23f,.42f,.15f));
        var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
        road.transform.position = new Vector3(0,.01f,-8);
        road.transform.localScale = new Vector3(160,.04f,10);
        road.GetComponent<Renderer>().material = Material(new Color(.16f,.19f,.21f));
        var camera = new GameObject("Capture camera").AddComponent<Camera>();
        camera.backgroundColor = new Color(.42f,.65f,.83f);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.fieldOfView = 60;
        camera.transform.position = new Vector3(0,9,-55);
        camera.transform.LookAt(new Vector3(0,6,15));
        var host = new GameObject("Test delivery manager");
        host.SetActive(false);
        var manager = host.AddComponent<DeliveryManager>();
        var generator = host.GetComponent<NeighbourhoodGenerator>();
        Set(manager, "m_generator", generator);
        var destinations = Get<List<DeliveryDestination>>(generator, "m_deliveryDestinations");
        for (int i = 0; i < 4; i++)
        {
            string path = i == 1 ? "medium_house_02" : "House_01";
            var house = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Houses/" + path + ".prefab"));
            house.transform.position = new Vector3(-30 + i * 20, 0, i == 2 ? 32 : 12);
            var destination = house.GetComponent<DeliveryDestination>() ?? house.AddComponent<DeliveryDestination>();
            destinations.Add(destination);
        }
        var tiers = new[] {"Easy", "Medium", "Hard"}.Select(t => AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>("Assets/_Project/Settings/Delivery/" + t + "Delivery.asset")).ToArray();
        manager.SetDeliveryTiers(tiers);
        var settings = Resources.Load<DeliveryPingSettings>("UI/DeliveryPings");
        Check(settings != null && settings.ArrowPrefab != null, "Resources configuration references the saved arrow prefab");
        var jobs = Enumerable.Range(0,3).Select(i => new DeliveryInstance { Id=i+1, DestinationIndex=i, TierIndex=i, Status=DeliveryState.Accepted }).ToArray();
        Call(manager,"ReconcileHousePings",jobs,settings.ArrowPrefab);
        var pings = Get<Dictionary<int, DeliveryHouseArrow>>(manager,"m_housePings");
        Check(pings.Count == 3 && !pings.ContainsKey(3), "Only active destination houses have arrows; simultaneous tiers supported");
        foreach (var arrow in pings.Values) { arrow.gameObject.SetActive(true); arrow.transform.SetParent(null); }
        for (int i=0;i<3;i++)
        {
            Check(pings[i].GetComponentInChildren<DeliveryArrowGraphic>().color == tiers[i].Colour, "Arrow " + i + " uses its serialized delivery tier colour");
            Check(pings[i].GetComponentsInChildren<TMPro.TMP_Text>().Length == 0, "Arrow " + i + " contains no labels or distance text");
        }
        foreach (var arrow in pings.Values) arrow.enabled = false;
        Capture(camera,pings.Values,1440,1080,"Active-1440x1080.png",0);
        Capture(camera,pings.Values,1920,1080,"Active-1920x1080.png",0);
        Capture(camera,pings.Values,1280,720,"Active-1280x720.png",.7f);
        Capture(camera,pings.Values,2560,1080,"Active-2560x1080.png",0);
        foreach (var arrow in pings.Values) Set(arrow,"m_phase",0f);
        Capture(camera,pings.Values,1920,1080,"Bob-High.png",.7f);
        Capture(camera,pings.Values,1920,1080,"Bob-Low.png",1.4f);
        Color sky = camera.backgroundColor;
        camera.backgroundColor = new Color(.035f,.06f,.1f); sun.intensity = .25f;
        Capture(camera,pings.Values,1920,1080,"Dark-1920x1080.png",0);
        camera.backgroundColor = sky; sun.intensity = 1f;
        Vector3 cameraPosition = camera.transform.position;
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = new Vector3(0,10,-25);
        blocker.transform.localScale = new Vector3(36,22,1);
        blocker.GetComponent<Renderer>().material = Material(new Color(.09f,.2f,.12f));
        Capture(camera,pings.Values,1920,1080,"Occluded-1920x1080.png",0);
        blocker.SetActive(false);
        camera.transform.position = new Vector3(-10,6,-15);
        Capture(camera,pings.Values,1920,1080,"Near-1920x1080.png",0);
        camera.transform.position = cameraPosition + Vector3.back * 100;
        Capture(camera,pings.Values,1920,1080,"Distant-1920x1080.png",0);
        camera.transform.position = cameraPosition;
        Quaternion rotation = camera.transform.rotation;
        camera.transform.Rotate(0,180,0);
        foreach(var arrow in pings.Values) arrow.Present(camera,0);
        Check(pings.Values.All(a=>!a.GetComponent<Canvas>().enabled),"Arrows behind the camera are hidden");
        camera.transform.rotation = rotation;
        var sample=pings[0]; Set(sample,"m_phase",0f); sample.Present(camera,0); float y=camera.WorldToViewportPoint(sample.transform.position).y;
        sample.Present(camera,.7f);
        Check(camera.WorldToViewportPoint(sample.transform.position).y > y, "Arrow slowly bobs by its configured amplitude at quarter period");
        sample.Present(camera,2.1f);
        Check(Mathf.Abs(camera.WorldToViewportPoint(sample.transform.position).y-y)<.001f,"Bob returns smoothly after a full period");
        Call(manager,"ReconcileHousePings",jobs,settings.ArrowPrefab);
        Check(pings.Count==3 && pings[0]==sample,"Repeated state snapshot reuses existing arrow instances");
        sample.Present(camera,.7f); float bobY = sample.transform.position.y;
        Call(manager,"ReconcileHousePings",jobs,settings.ArrowPrefab); sample.Present(camera,0);
        Check(Mathf.Abs(sample.transform.position.y-bobY)<.001f,"Delivery state changes preserve the bob phase without a visual jump");
        var duplicate=jobs.Concat(new[]{jobs[0]}).ToArray();
        Call(manager,"ReconcileHousePings",duplicate,settings.ArrowPrefab);
        Check(pings.Count==3,"Duplicate destinations never create stacked arrows");
        var beforeResolution = pings.Values.ToArray();
        jobs[0].Status=DeliveryState.Completed; jobs[1].Status=DeliveryState.Failed;
        Call(manager,"ReconcileHousePings",jobs,settings.ArrowPrefab);
        Check(pings.Count==1 && pings.ContainsKey(2),"Completion and failure remove only the corresponding arrows");
        foreach (var arrow in beforeResolution) if (!pings.ContainsValue(arrow)) arrow.gameObject.SetActive(false);
        Capture(camera,pings.Values,1920,1080,"Resolved-1920x1080.png",0);
        Call(manager,"ClearHousePings");
        Check(pings.Count==0,"Region/client cleanup removes all delivery arrows");
        Call(manager,"ReconcileHousePings",new[]{jobs[2]},settings.ArrowPrefab);
        Check(pings.Count==1,"Existing active delivery snapshot initializes an arrow for a joining viewer");
        Call(manager,"ClearHousePings");
        Check(typeof(CouchGuys.Input.PlayerInputReader).GetProperty("PingPressedThisFrame")==null,"Middle mouse ping input removed");
        Check(typeof(CouchGuys.Networking.NetworkPlayerOwnership).GetMethod("PlacePingServerRpc",Flags)==null,"Manual ping placement RPC removed");
        File.AppendAllText(Output + "/Pass" + Pass + "/checks.txt","All checks completed.\n");
        yield break;
    }
    static UnityEngine.Material Material(Color color)
    {
        var mat=new UnityEngine.Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor",color); return mat;
    }
    static void Capture(Camera camera,IEnumerable<DeliveryHouseArrow> arrows,int width,int height,string name,float dt)
    {
        var target=new RenderTexture(width,height,24);
        camera.targetTexture=target;
        foreach(var arrow in arrows)
        {
            arrow.Present(camera,dt);
            float depth=Vector3.Dot(arrow.transform.position-camera.transform.position,camera.transform.forward);
            float viewHeight=2f*depth*Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad);
            float pixels=((RectTransform)arrow.transform).rect.height*arrow.transform.localScale.y*height/viewHeight;
            if(pixels < 81.9f * Mathf.Max(.75f,height/1080f) || pixels > 102.1f * Mathf.Max(.75f,height/1080f)) throw new Exception("Arrow screen size outside saved bounds: "+pixels);
        }
        Canvas.ForceUpdateCanvases(); camera.Render();
        RenderTexture.active=target;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
        File.WriteAllBytes(Output+"/Pass"+Pass+"/"+name,image.EncodeToPNG());
        camera.targetTexture=null;RenderTexture.active=null;
        Object.Destroy(image);Object.Destroy(target);
    }
}
#endif
