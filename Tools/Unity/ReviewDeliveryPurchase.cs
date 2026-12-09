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
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

public static class ReviewDeliveryPurchase
{
    static DispatcherMenuUI Ui;
    static Camera Camera;
    static string Output;
    static int Step, Purchases;
    static double Next;
    static readonly List<string> Results=new();
    static DispatcherDeliveryButton[] Cards;
    static Gamepad Pad;
    static T Field<T>(Object obj,string name) where T:Object => (T)new SerializedObject(obj).FindProperty(name).objectReferenceValue;
    public static void Run()
    {
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var npc=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DeliveryNPC.prefab"));
        PrefabUtility.UnpackPrefabInstance(npc,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        var controller=npc.GetComponent<DispatcherMenuController>();
        var anchor=Field<Transform>(controller,"m_screenCanvasAnchor");var focus=Field<Transform>(controller,"m_cameraFocusPoint");
        Camera=new GameObject("Capture camera",typeof(Camera)).GetComponent<Camera>();Camera.transform.SetPositionAndRotation(focus.position,focus.rotation);Camera.fieldOfView=48;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=new Color(.08f,.12f,.19f);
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
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.6;
        try
        {
            switch(Step++)
            {
                case 0:
                    Ui.Bind(Options(),0,"");Ui.ShowCategory(0);Ui.SetInteractive(true);
                    Cards=Ui.GetComponentsInChildren<DispatcherDeliveryButton>().ToArray();
                    if(Output.Contains("DeliveryJobs"))
                    {
                        Check(Cards.All(c=>!Field<Image>(c,"m_artwork").gameObject.activeInHierarchy),"No house thumbnails are active after runtime binding");
                        Check(Cards.Select(c=>Field<TMP_Text>(c,"m_title").text).SequenceEqual(new[]{"Doorstep Dash","Hill Hustle","Mansion Marathon"}),"Job names bind from renamed gameplay tier assets");
                        Check(Field<TMP_Text>(Ui,"m_purchaseLabel").text=="ACCEPT JOB · FREE","Free action states the charge");
                    }
                    Check(EventSystem.current.currentSelectedGameObject==Cards[0].gameObject,"First delivery receives initial focus");
                    Check(Ui.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"No missing saved components");
                    Check(Ui.GetComponentsInChildren<Graphic>(true).All(c=>c.GetComponent<CanvasRenderer>()!=null),"Every saved graphic has a CanvasRenderer");
                    Check(!Ui.GetComponentsInChildren<TMP_Text>(true).Any(t=>t.text=="SELECT"||t.text=="BACK"),"Excluded footer labels absent");
                    ExecuteEvents.Execute(Cards[0].gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Cards[1].gameObject,"Navigation reaches Medium");
                    ExecuteEvents.Execute(Cards[1].gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);
                    Check(EventSystem.current.currentSelectedGameObject==Cards[2].gameObject,"Navigation reaches Hard");
                    EventSystem.current.SetSelectedGameObject(Cards[0].gameObject);
                    Cards[1].OnPointerEnter(null);Check(EventSystem.current.currentSelectedGameObject==Cards[1].gameObject,"Hover and keyboard submit refer to the same delivery");
                    Cards[1].OnPointerExit(null);EventSystem.current.SetSelectedGameObject(Cards[0].gameObject);
                    Capture("Available-1920x1080",1920,1080);break;
                case 1:
                    EventSystem.current.SetSelectedGameObject(Cards[1].gameObject);
                    Check(!Field<Button>(Ui,"m_purchaseAction").interactable,"Insufficient funds disables accept");
                    Cards[1].Button.onClick.Invoke();Check(Purchases==0,"Unavailable option cannot purchase");Ui.ShowNotice("");Capture("Blocked-1920x1080",1920,1080);break;
                case 2:
                    Ui.Bind(Options(500),500,"");Check(Field<Button>(Ui,"m_purchaseAction").interactable,"Funds update enables selected option");
                    if(Output.Contains("DeliveryJobs"))Check(Field<TMP_Text>(Ui,"m_purchaseLabel").text=="ACCEPT JOB · $500","Paid action states the current upfront fee");
                    Field<Button>(Ui,"m_purchaseAction").onClick.Invoke();Check(Purchases==1,"Accept invokes exactly one existing purchase callback");
                    EventSystem.current.SetSelectedGameObject(Field<Button>(Ui,"m_purchaseAction").gameObject);Capture("Paid-1920x1080",1920,1080);break;
                case 3:
                    Ui.Bind(Options(),0,"");Check(EventSystem.current.currentSelectedGameObject==Cards[1].gameObject,"Funds loss moves focus off the disabled accept button");Capture("FundsLoss-1920x1080",1920,1080);EventSystem.current.SetSelectedGameObject(Cards[0].gameObject);Ui.ShowNotice("");
                    Capture("Available-1280x720",1280,720);Capture("Available-2560x1080",2560,1080);Capture("Available-1440x1080",1440,1080);
                    Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.North));break;
                case 4:
                    Results.Add("INFO Gamepad north="+Pad.buttonNorth.isPressed+"; UI enabled="+Ui.isActiveAndEnabled+"; prompt="+Field<TMP_Text>(Ui,"m_purchasePrompt").text);
                    Check(Field<TMP_Text>(Ui,"m_purchasePrompt").text=="A","Controller activity changes the accept prompt to A");
                    Capture("Controller-1920x1080",1920,1080);InputSystem.RemoveDevice(Pad);
                    var keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F12));break;
                case 5:
                    Check(Field<TMP_Text>(Ui,"m_purchasePrompt").text=="ENTER","Keyboard activity restores the Enter prompt");
                    Ui.Bind(Options(0,"No delivery destinations available"),0,"");Capture("UnavailableReason-1920x1080",1920,1080);break;
                case 6:
                    if(Output.Contains("DeliveryJobs"))
                    {
                        Ui.Bind(Options(1500000),1500000,"");EventSystem.current.SetSelectedGameObject(Cards[2].gameObject);
                        Check(Cards.All(c=>c.Available),"All jobs unlock with sufficient funds");
                        Check(Field<TMP_Text>(Ui,"m_purchaseLabel").text=="ACCEPT JOB · $2,000","Hard job charge remains explicit");
                        Capture("AllAffordable-1920x1080",1920,1080);
                        var wallet=Field<TMP_Text>(Ui,"m_funds");
                        if(int.Parse(Environment.GetCommandLineArgs()[Array.IndexOf(Environment.GetCommandLineArgs(),"--delivery-pass")+1])>=3)
                            Check(!wallet.isTextTruncated && wallet.text.Contains("$1,500,000"),"Large team balance remains fully visible");
                        Ui.Bind(Array.Empty<DialogueShopCategory>(),0,"");
                        Check(!Field<Button>(Ui,"m_purchaseAction").interactable && Cards.All(c=>!c.gameObject.activeSelf),"Empty list has a disabled action and no stale job rows");
                        Capture("Empty-1920x1080",1920,1080);
                        Ui.Bind(Options(),0,"");Ui.SetInteractive(true);
                        Check(EventSystem.current.currentSelectedGameObject==Cards[0].gameObject,"Returning jobs restore initial focus after the empty state");
                    }
                    Ui.Bind(Options(),0,"");Time.timeScale=0;Ui.ShowPurchaseConfirmation("DELIVERY PURCHASED");Capture("Confirmation-Start-1920x1080",1920,1080);Next=EditorApplication.timeSinceStartup+.08;break;
                case 7:Capture("Confirmation-Mid-1920x1080",1920,1080);Next=EditorApplication.timeSinceStartup+.3;break;
                case 8:
                    Capture("Confirmation-1920x1080",1920,1080);Next=EditorApplication.timeSinceStartup+2.4;break;
                case 9:
                    Check(!Ui.IsConfirmingPurchase,"Confirmation finishes at paused time scale");
                    Ui.ShowPurchaseConfirmation("FIRST");Ui.ShowPurchaseConfirmation("SECOND");Ui.gameObject.SetActive(false);
                    Check(!Ui.IsConfirmingPurchase,"Repeated confirmation can be canceled by closing the UI");
                    Ui.gameObject.SetActive(true);Ui.ShowCategory(0);Ui.SetInteractive(true);Time.timeScale=1;Capture("Restored-1920x1080",1920,1080);Finish(0);break;
            }
        }
        catch(Exception e){Results.Add(e.ToString());Finish(1);}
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
