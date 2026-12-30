using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Object=UnityEngine.Object;

public static class ReviewDeliveryPurchase
{
    static DispatcherMenuUI Ui;
    static Camera Camera;
    static string Output;
    static int Step, Purchases;
    static double Next;
    static readonly List<string> Results=new();
    static DispatcherDeliveryButton[] Rows=>Ui.GetComponentsInChildren<DispatcherDeliveryButton>();
    static T Field<T>(Object obj,string name) where T:Object => (T)new SerializedObject(obj).FindProperty(name).objectReferenceValue;
    public static void Run()
    {
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var npc=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DeliveryNPC.prefab"));
        PrefabUtility.UnpackPrefabInstance(npc,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        var controller=npc.GetComponent<DispatcherMenuController>();
        var anchor=Field<Transform>(controller,"m_screenCanvasAnchor");var focus=Field<Transform>(controller,"m_cameraFocusPoint");
        Camera=new GameObject("Capture camera",typeof(Camera)).GetComponent<Camera>();Camera.transform.SetPositionAndRotation(focus.position,focus.rotation);Camera.fieldOfView=new SerializedObject(controller).FindProperty("m_focusFieldOfView").floatValue;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=new Color(.08f,.12f,.19f);
        foreach(var behaviour in npc.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(behaviour);
        foreach(var lod in npc.GetComponentsInChildren<LODGroup>())lod.ForceLOD(0);
        var block=new MaterialPropertyBlock();foreach(var renderer in npc.GetComponentsInChildren<Renderer>())if(renderer.name.EndsWith("_Screen")){renderer.GetPropertyBlock(block);block.SetColor("_WaveColor",Color.black);renderer.SetPropertyBlock(block);}
        var light=new GameObject("Review light",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.4f;light.transform.rotation=Quaternion.Euler(35,145,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.45f,.5f,.6f);
        Ui=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorDeliveryPurchase.MenuPath),anchor)).GetComponent<DispatcherMenuUI>();
        Ui.ConfigureCamera(Camera);
        Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Ui=Object.FindFirstObjectByType<DispatcherMenuUI>();Camera=Object.FindFirstObjectByType<Camera>();
        Application.runInBackground=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        Ui.ConfigureCamera(Camera);Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        var block=new MaterialPropertyBlock();foreach(var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))if(renderer.name.EndsWith("_Screen")){renderer.GetPropertyBlock(block);block.SetColor("_WaveColor",Color.black);renderer.SetPropertyBlock(block);}
        Step=0;Next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;
    }
    static DialogueShopCategory[] Options(int funds=0,string reason=null)
    {
        var tiers=new[]{"EasyDelivery","MediumDelivery","HardDelivery"}.Select(name=>new SerializedObject(AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Settings/Delivery/"+name+".asset"))).ToArray();
        string[] names=tiers.Select(t=>t.FindProperty("m_displayName").stringValue).ToArray();string[] descriptions=tiers.Select(t=>t.FindProperty("m_description").stringValue).ToArray();int[] prices=tiers.Select(t=>t.FindProperty("m_purchasePrice").intValue).ToArray(),payouts=tiers.Select(t=>t.FindProperty("m_reward").intValue).ToArray();
        return new[]{new DialogueShopCategory("Deliveries",Enumerable.Range(0,3).Select(i=>new DialogueShopOption(names[i],descriptions[i],prices[i]==0?"FREE":$"${prices[i]:N0}",$"${payouts[i]:N0}",Color.white,reason==null && funds>=prices[i],reason??$"Need ${prices[i]-funds:N0} more",()=>Purchases++)).ToArray())};
    }
    static void Check(bool ok,string message){Results.Add((ok?"PASS ":"FAIL ")+message);if(!ok)throw new Exception(message);}
    static void Bind(int cash,bool unavailable=false)
    {
        Ui.Bind(Options(cash,unavailable?"No routes available":null),cash,"");
        Ui.SetInteractive(true);
    }
    static void Shot(string name){
        Capture(name,1280,720);
        Capture(name+"-HD",1920,1080);Capture(name+"-Classic",1440,1080);Capture(name+"-Wide",2560,1080);
    }
    static void Tick(){
      if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.45;
      try{
       var es=EventSystem.current;
       switch(Step++){
        case 0: Bind(1500);Ui.ShowCategory(0);Ui.SetInteractive(true);break;
        case 1: Shot("Open");Check(es.currentSelectedGameObject==Rows[0].gameObject,"First job has focus");Check(Ui.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"UI scripts resolve");
         for(int i=0;i<3;i++)Check(Field<Image>(Rows[i],"m_artwork").sprite.name==new[]{"Coral","Harbour","Pearl"}[i],"Correct couch "+i);
         ExecuteEvents.Execute(Rows[0].gameObject,new AxisEventData(es){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);break;
        case 2: Shot("Board");Check(es.currentSelectedGameObject==Rows[1].gameObject,"Down selects Hill Hustle");
         ExecuteEvents.Execute(Rows[1].gameObject,new BaseEventData(es),ExecuteEvents.submitHandler);Check(Purchases==1,"Submit buys once");
         Time.timeScale=0;Bind(1000);Ui.ShowDeliveryResult(1,true,"Started Hill Hustle");Check(!Ui.IsConfirmingPurchase && Field<CanvasGroup>(Ui,"m_group").interactable,"Input remains live");Check(Field<TMP_Text>(Ui,"m_feeDelta").text=="-$500","Correct fee debit");Capture("Started",1280,720);
         Check(es.currentSelectedGameObject==Rows[1].gameObject,"Selection preserved");Next=EditorApplication.timeSinceStartup+1.3;break;
        case 3: Check(Field<TMP_Text>(Ui,"m_deliveryHeading").text=="DELIVERY","Heading restored at pause");Time.timeScale=1;Bind(0);es.SetSelectedGameObject(Rows[2].gameObject);Rows[2].Button.onClick.Invoke();Check(Purchases==1,"Locked job cannot buy");Capture("Denied",1280,720);Next+=1;break;
        case 4: Shot("Low");Bind(9999999);break;
        case 5: Shot("Rich");Bind(1500,true);break;
        case 6: Shot("NoRoutes");Bind(0);es.SetSelectedGameObject(Rows[0].gameObject);Rows[0].Button.onClick.Invoke();Check(Purchases==2,"Free job clicks once");
         Ui.ShowDeliveryResult(0,true,"Started Doorstep Dash");Check(Field<TMP_Text>(Ui,"m_feeDelta").text=="","Free job has no debit");Capture("Free",1280,720);Next+=1;break;
        case 7: Ui.Bind(new[]{new DialogueShopCategory("Deliveries",System.Array.Empty<DialogueShopOption>())},0,"");Check(Rows.Length==0,"No stale rows when empty");Capture("Empty",1280,720);Bind(1500);Check(es.currentSelectedGameObject==Rows[0].gameObject,"Restored focus");Finish(0);break;
       }
      }catch(Exception e){Results.Add(e.ToString());Finish(1);}
    }
    static void Capture(string name,int width,int height)
    {
        var rt=new RenderTexture(width,height,24);Camera.targetTexture=rt;Canvas.ForceUpdateCanvases();
        foreach(var button in Ui.GetComponentsInChildren<DepotMenuButton>())typeof(DepotMenuButton).GetMethod("Update",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(button,null);
        foreach(var text in Ui.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
        Camera.Render();Camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());RenderTexture.active=previous;Camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
    static void Finish(int code){File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
