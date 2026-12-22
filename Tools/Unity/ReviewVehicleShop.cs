using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Gameplay.Shop;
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

public static class ReviewVehicleShop
{
    static DispatcherMenuUI Ui;static GearShopView View;static Camera Camera;static ShopCatalogue Catalogue;
    static string Output;static int Step,Purchases;static double Next;static Gamepad Pad;
    static readonly List<string> Results=new();
    static T Field<T>(Object obj,string name)where T:Object=>(T)new SerializedObject(obj).FindProperty(name).objectReferenceValue;
    static void Check(bool ok,string text){Results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    public static void Run()
    {
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var terminal=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorVehicleShop.TerminalPath));
        PrefabUtility.UnpackPrefabInstance(terminal,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        var controller=terminal.GetComponent<DispatcherMenuController>();var anchor=Field<Transform>(controller,"m_screenCanvasAnchor");var focus=Field<Transform>(controller,"m_cameraFocusPoint");
        Field<GameObject>(controller,"m_idleScreen").SetActive(false);
        Camera=new GameObject("Vehicle shop review camera",typeof(Camera)).GetComponent<Camera>();Camera.transform.SetPositionAndRotation(focus.position,focus.rotation);Camera.fieldOfView=48;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=new Color(.08f,.12f,.19f);
        foreach(var c in terminal.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(c);
        Ui=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorVehicleShop.MenuPath),anchor)).GetComponent<DispatcherMenuUI>();Ui.ConfigureCamera(Camera);
        Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        var light=new GameObject("Review light",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(35,145,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.55f,.6f,.7f);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Ui=Object.FindFirstObjectByType<DispatcherMenuUI>();View=Ui.GetComponent<GearShopView>();Camera=Object.FindFirstObjectByType<Camera>();
        Ui.ConfigureCamera(Camera);Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        Application.runInBackground=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        Catalogue=AssetDatabase.LoadAssetAtPath<ShopCatalogue>("Assets/_Project/Resources/Shop/DeliveryManagerShop.asset");
        Step=0;Next=EditorApplication.timeSinceStartup+.8;EditorApplication.update+=Tick;
    }
    static DialogueShopCategory[] Options(int funds,string reason=null)
    {
        var options=Catalogue.Items.Where(item=>DeliveryManager.IsShopItemAllowed(item,true,ShopItemCategory.Vehicle)).Select(item=>new DialogueShopOption(
            item.DisplayName,item.ShopSummary,$"${item.Price:N0}","",Color.white,reason==null&&funds>=item.Price,
            reason??$"Need ${Math.Max(0,item.Price-funds):N0} more",()=>Purchases++,item.Icon,"Vehicles",priceValue:item.Price)).ToArray();
        return new[]{new DialogueShopCategory("Deliveries",Array.Empty<DialogueShopOption>()),new DialogueShopCategory("Shop",options)};
    }
    static DispatcherDeliveryButton[] Rows()=>View.Rows.Where(row=>row.gameObject.activeSelf).ToArray();
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.6;
        try
        {
            switch(Step++)
            {
                case 0:Ui.Bind(Options(10000),10000,"");Ui.ShowCategory(1);Ui.SetInteractive(true);break;
                case 1:
                    Check(Rows().Length==3 && !Options(150000)[1].Options.Any(o=>o.Title=="Flame Couch"),"Vehicle shop excludes the Flame Couch");
                    Check(EventSystem.current.currentSelectedGameObject==Rows()[0].gameObject,"Initial focus selects Sled");
                    Check(Ui.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"Saved UI has no missing components");
                    Check(Ui.GetComponentsInChildren<Graphic>(true).All(c=>c.GetComponent<CanvasRenderer>()!=null),"Saved graphics all have CanvasRenderers");
                    Check(!Field<Button>(View,"m_weaponsTab").gameObject.activeSelf && !Field<Button>(View,"m_itemsTab").gameObject.activeSelf,"Vehicle catalogue has no artificial category tabs");
                    Check(Field<TMP_Text>(View,"m_catalogueCount").text=="3 VEHICLES","Catalogue count is bound to current options");
                    Check(!Field<Scrollbar>(View,"m_scrollbar").gameObject.activeSelf && !Field<GameObject>(View,"m_moreBelow").activeSelf,"Three vehicles fit without scroll cues");
                    Check(View.Scroll.content.rect.height<=View.Scroll.viewport.rect.height,"All regular vehicles fit");
                    if(Output.Replace('\\','/').Contains("/Compact/"))
                    {
                        Check(!Field<TMP_Text>(View,"m_note").gameObject.activeSelf,"Spawn note is removed from the vehicle UI");
                        Check(Rows().Count(row=>{var rect=(RectTransform)row.transform;return -rect.anchoredPosition.y+rect.rect.height<=View.Scroll.viewport.rect.height+.1f;})>=3,"Compact layout shows three complete vehicles at once");
                    }
                    for(int i=0;i<Rows().Length;i++)
                    {
                        var item=Catalogue.Items.First(x=>x.DisplayName==Field<TMP_Text>(Rows()[i],"m_title").text);var image=Field<Image>(Rows()[i],"m_artwork");
                        Check(image.sprite!=null && image.color==Color.white,item.DisplayName+" has an untinted saved preview");
                        if(item.Icon!=null)Check(image.sprite==item.Icon,"Existing vehicle art is used directly");
                    }
                    Check(Field<TMP_Text>(Rows()[0],"m_title").text=="Sled" && Field<TMP_Text>(Rows()[2],"m_title").text=="Hover Truck","Vehicles are ordered by actual numeric price");
                    Capture("Top-1920x1080",1920,1080);
                    ExecuteEvents.Execute(Rows()[0].gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);break;
                case 2:
                    Check(EventSystem.current.currentSelectedGameObject==Rows()[1].gameObject,"Controller navigation reaches Magnetic Hoverboard");
                    Check(Field<TMP_Text>(View,"m_buyLabel").text=="BUY VEHICLE · $8,000","Fixed action shows selected vehicle price");
                    foreach(var row in Rows())
                    {
                        var title=Field<TMP_Text>(row,"m_title");title.ForceMeshUpdate();var desc=Field<TMP_Text>(row,"m_description");desc.ForceMeshUpdate();
                        Results.Add($"INFO {title.text}: title {title.preferredHeight}/{title.rectTransform.rect.height}, summary {desc.preferredHeight}/{desc.rectTransform.rect.height}");
                        Check(!title.isTextTruncated,"Complete vehicle name: "+title.text);
                        Check(!desc.isTextTruncated,"Complete vehicle summary: "+title.text);
                    }
                    Capture("Hoverboard-1920x1080",1920,1080);Capture("Hoverboard-1280x720",1280,720);Capture("Hoverboard-1440x1080",1440,1080);Capture("Hoverboard-2560x1080",2560,1080);
                    Field<Button>(View,"m_buy").onClick.Invoke();Check(Purchases==1,"Buy invokes exactly one original purchase callback");
                    EventSystem.current.SetSelectedGameObject(Rows()[2].gameObject);break;
                case 3:
                    var last=Rows()[2];float top=-((RectTransform)last.transform).anchoredPosition.y-View.Scroll.content.anchoredPosition.y;
                    Check(top>=-.1f && top+((RectTransform)last.transform).rect.height<=View.Scroll.viewport.rect.height+.1f,"Final focused vehicle is fully scrolled into view");
                    Check(!Field<GameObject>(View,"m_moreBelow").activeSelf,"More-below cue disappears at bottom");
                    Check(!Field<Button>(View,"m_buy").interactable,"Unaffordable vehicle disables fixed buy control");
                    Check(Field<TMP_Text>(View,"m_buyLabel").text=="Need $20,000 more","Disabled action explains exact shortage");
                    last.Button.onClick.Invoke();Check(Purchases==1,"Unaffordable row cannot purchase");Ui.ShowNotice("");Capture("Insufficient-Funds-1920x1080",1920,1080);
                    Ui.Bind(Options(150000),150000,"");Ui.SetInteractive(true);break;
                case 4:
                    Check(Field<Button>(View,"m_buy").interactable && Field<TMP_Text>(View,"m_buyLabel").text=="BUY VEHICLE · $30,000","Funds update preserves selection and enables HoverTruck");
                    Capture("HoverTruck-1920x1080",1920,1080);
                    Ui.Bind(Options(150000,"No clear vehicle spawn location nearby"),150000,"");Ui.SetInteractive(true);break;
                case 5:
                    Check(!Field<Button>(View,"m_buy").interactable,"Blocked spawn disables buying despite sufficient funds");
                    Check(Field<TMP_Text>(View,"m_buyLabel").text=="No clear vehicle spawn location nearby","Blocked spawn reason remains specific");
                    Capture("Spawn-Blocked-1920x1080",1920,1080);
                    Ui.Bind(new[]{new DialogueShopCategory("Deliveries",Array.Empty<DialogueShopOption>()),new DialogueShopCategory("Shop",Array.Empty<DialogueShopOption>())},0,"");Ui.SetInteractive(true);break;
                case 6:
                    Check(Rows().Length==0 && !Field<Button>(View,"m_buy").interactable,"Empty catalogue has no stale purchasable rows");
                    Check(!Field<GameObject>(View,"m_moreBelow").activeSelf && !Field<Scrollbar>(View,"m_scrollbar").gameObject.activeSelf,"Empty catalogue hides scroll cues");Capture("Empty-1920x1080",1920,1080);
                    Check(Field<GameObject>(View,"m_empty").GetComponent<TMP_Text>().text=="NO VEHICLES AVAILABLE","Empty state uses vehicle-specific wording");
                    Ui.Bind(Options(10000),10000,"");Ui.SetInteractive(true);EventSystem.current.SetSelectedGameObject(Rows()[1].gameObject);View.Scroll.verticalNormalizedPosition=1;
                    float before=View.Scroll.content.anchoredPosition.y;View.Scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-1)});
                    Check(View.Scroll.content.anchoredPosition.y==before,"Short catalogue remains in place");View.Scroll.verticalNormalizedPosition=1;
                    Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.North));break;
                case 7:
                    Check(Field<TMP_Text>(View,"m_keyLabel").text=="A","Gamepad input changes purchase prompt to A");Capture("Gamepad-1920x1080",1920,1080);InputSystem.RemoveDevice(Pad);
                    var keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F12));break;
                case 8:
                    Check(Field<TMP_Text>(View,"m_keyLabel").text=="ENTER","Keyboard input restores Enter prompt");
                    Time.timeScale=0;Ui.ShowPurchaseConfirmation("PURCHASED MAGNETIC HOVERBOARD");
                    Check(!Field<CanvasGroup>(Ui,"m_group").interactable,"Confirmation contains purchase input");Next+=2.8;break;
                case 9:
                    Check(!Ui.IsConfirmingPurchase,"Confirmation completes while gameplay time is paused");Time.timeScale=1;
                    var weapon=AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGearShop.TerminalPath).GetComponent<DispatcherMenuController>();
                    Check(AssetDatabase.GetAssetPath(Field<DispatcherMenuUI>(weapon,"m_menuPrefab"))==AuthorGearShop.MenuPath,"Weapon terminal retains its separate GearShop prefab");
                    Check(!new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGearShop.MenuPath).GetComponent<GearShopView>()).FindProperty("m_singleCategory").boolValue,"Gear shop retains its existing two-tab configuration");
                    Capture("Final-1920x1080",1920,1080);Finish(0);break;
            }
        }catch(Exception e){Results.Add(e.ToString());Finish(1);}
    }
    static void Capture(string name,int width,int height)
    {
        var rt=new RenderTexture(width,height,24);Camera.targetTexture=rt;Canvas.ForceUpdateCanvases();
        foreach(var b in Ui.GetComponentsInChildren<DepotMenuButton>())typeof(DepotMenuButton).GetMethod("Update",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(b,null);
        foreach(var t in Ui.GetComponentsInChildren<TMP_Text>())t.ForceMeshUpdate(true,true);
        Camera.Render();Camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());RenderTexture.active=previous;Camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
    static void Finish(int code){File.WriteAllLines(Path.Combine(Output,"Validation.txt"),Results);EditorApplication.update-=Tick;EditorApplication.Exit(code);}
}
