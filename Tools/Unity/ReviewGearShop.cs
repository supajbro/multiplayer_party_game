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

public static class ReviewGearShop
{
    static DispatcherMenuUI Ui;static GearShopView Gear;static Camera Camera;static ShopCatalogue Catalogue;
    static string Output;static int Step,Purchases;static double Next;static Gamepad Pad;
    static readonly List<string> Results=new();
    static T Field<T>(Object obj,string name)where T:Object=>(T)new SerializedObject(obj).FindProperty(name).objectReferenceValue;
    static void Check(bool ok,string text){Results.Add((ok?"PASS ":"FAIL ")+text);if(!ok)throw new Exception(text);}
    public static void Run()
    {
        var args=Environment.GetCommandLineArgs();Output=args[Array.IndexOf(args,"--review-output")+1];Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var terminal=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGearShop.TerminalPath));
        PrefabUtility.UnpackPrefabInstance(terminal,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        var controller=terminal.GetComponent<DispatcherMenuController>();var anchor=Field<Transform>(controller,"m_screenCanvasAnchor");var focus=Field<Transform>(controller,"m_cameraFocusPoint");
        Field<GameObject>(controller,"m_idleScreen").SetActive(false);
        Camera=new GameObject("Shop review camera",typeof(Camera)).GetComponent<Camera>();Camera.transform.SetPositionAndRotation(focus.position,focus.rotation);Camera.fieldOfView=48;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.backgroundColor=new Color(.08f,.12f,.19f);
        foreach(var c in terminal.GetComponentsInChildren<MonoBehaviour>(true))Object.DestroyImmediate(c);
        Ui=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorGearShop.MenuPath),anchor)).GetComponent<DispatcherMenuUI>();Ui.ConfigureCamera(Camera);
        Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        var light=new GameObject("Review light",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(35,145,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.55f,.6f,.7f);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorApplication.playModeStateChanged+=State;EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        Ui=Object.FindFirstObjectByType<DispatcherMenuUI>();Gear=Ui.GetComponent<GearShopView>();Camera=Object.FindFirstObjectByType<Camera>();
        Ui.ConfigureCamera(Camera);Ui.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(true);
        Application.runInBackground=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        Catalogue=AssetDatabase.LoadAssetAtPath<ShopCatalogue>("Assets/_Project/Resources/Shop/DeliveryManagerShop.asset");
        Step=0;Next=EditorApplication.timeSinceStartup+.8;EditorApplication.update+=Tick;
    }
    static DialogueShopCategory[] Options(int funds,string reason=null)
    {
        var options=Catalogue.Items.Where(item=>DeliveryManager.IsShopItemAllowed(item,true)).Select(item=>new DialogueShopOption(
            item.DisplayName,item.ShopSummary,item.Price==0?"FREE":$"${item.Price:N0}","",Color.white,reason==null&&funds>=item.Price,
            reason??$"Need ${Math.Max(0,item.Price-funds):N0} more",()=>Purchases++,item.Icon,item.Category==ShopItemCategory.Weapon?"Weapons":"Upgrades",priceValue:item.Price)).ToArray();
        return new[]{new DialogueShopCategory("Deliveries",Array.Empty<DialogueShopOption>()),new DialogueShopCategory("Shop",options)};
    }
    static DispatcherDeliveryButton[] ActiveRows()=>Gear.Rows.Where(row=>row.gameObject.activeSelf).ToArray();
    static void CheckIcons()
    {
        foreach(var row in ActiveRows())
        {
            var name=Field<TMP_Text>(row,"m_title").text;var item=Catalogue.Items.First(item=>item.DisplayName==name);
            var image=Field<Image>(row,"m_artwork");
            Check(image.sprite==item.Icon && image.sprite!=null && image.color==Color.white,"Original catalogue icon retained: "+name);
        }
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<Next)return;Next=EditorApplication.timeSinceStartup+.6;
        try
        {
            switch(Step++)
            {
                case 0:
                    Ui.Bind(Options(1500),1500,"");Ui.ShowCategory(1);Ui.SetInteractive(true);break;
                case 1:
                    Check(ActiveRows().Length==3,"Weapons tab contains only the three current catalogue weapons");
                    Check(EventSystem.current.currentSelectedGameObject==ActiveRows()[0].gameObject,"First weapon receives initial focus");
                    Check(Ui.GetComponentsInChildren<MonoBehaviour>(true).All(c=>c!=null),"No missing UI components");
                    Check(Ui.GetComponentsInChildren<Graphic>(true).All(c=>c.GetComponent<CanvasRenderer>()!=null),"All saved graphics have CanvasRenderers");
                    Check(!Field<Scrollbar>(Gear,"m_scrollbar").gameObject.activeSelf,"Current weapons fit without scrolling");
                    Check(!Field<GameObject>(Gear,"m_bottomArrow").activeSelf,"Short lists hide the scroll cue");
                    Check(Field<TMP_Text>(Ui,"m_funds").text=="$1,500","Team cash appears in its own readout");
                    Check(Field<Button>(Gear,"m_buy")==null,"No second purchase button");
                    CheckIcons();
                    Capture("Weapons-Top-1920x1080",1920,1080);
                    Capture("Weapons-1280x720",1280,720);Capture("Weapons-1440x1080",1440,1080);Capture("Weapons-2560x1080",2560,1080);
                    var rows=ActiveRows();EventSystem.current.SetSelectedGameObject(rows[1].gameObject);
                    ExecuteEvents.Execute(rows[1].gameObject,new AxisEventData(EventSystem.current){moveDir=MoveDirection.Down},ExecuteEvents.moveHandler);break;
                case 2:
                    var last=ActiveRows()[2];Check(EventSystem.current.currentSelectedGameObject==last.gameObject,"Controller navigation reaches the final weapon");
                    float top=-((RectTransform)last.transform).anchoredPosition.y-Gear.Scroll.content.anchoredPosition.y;
                    Check(top>=-.1f && top+((RectTransform)last.transform).rect.height<=Gear.Scroll.viewport.rect.height+.1f,"Focused final row is fully scrolled into view");
                    Check(!Field<GameObject>(Gear,"m_bottomArrow").activeSelf,"More-below cue disappears at list end");
                    Check(!last.Available,"Unavailable weapon disables the buy action");
                    last.Button.onClick.Invoke();Check(Purchases==0,"Unaffordable row does not purchase");Ui.ShowNotice("");Capture("Weapons-Bottom-1920x1080",1920,1080);
                    Ui.Bind(Options(3000),3000,"");Ui.SetInteractive(true);
                    Check(last.Available,"Funds updates enable the existing selected purchase");
                    ExecuteEvents.Execute(last.gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);Check(Purchases==1,"Buy invokes exactly one original callback");
                    Field<Button>(Gear,"m_itemsTab").onClick.Invoke();Ui.Bind(Options(150),150,"");Ui.SetInteractive(true);
                    EventSystem.current.SetSelectedGameObject(ActiveRows()[1].gameObject);break;
                case 3:
                    Check(Gear.ActiveTab==1 && ActiveRows().Length==3,"Items tab filters healing supplies and excludes weapons/vehicles");
                    CheckIcons();
                    Check(Field<TMP_Text>(Gear,"m_previewTitle").text==Field<TMP_Text>(ActiveRows()[1],"m_title").text,"Preview follows focused item");
                    Check(Field<TMP_Text>(ActiveRows()[1],"m_description").text==Catalogue.Items.First(item=>item.DisplayName==Field<TMP_Text>(ActiveRows()[1],"m_title").text).ShopSummary,"Healing effect comes from actual item settings");
                    var longTitle=Field<TMP_Text>(ActiveRows()[1],"m_title");longTitle.ForceMeshUpdate();
                    Results.Add($"INFO long title: wrapping={longTitle.textWrappingMode}, size={longTitle.rectTransform.rect.size}, preferred={longTitle.preferredHeight}, truncated={longTitle.isTextTruncated}");
                    Check(!longTitle.isTextTruncated,"Long item name is fully visible");
                    Capture("Items-Top-1920x1080",1920,1080);Capture("Items-1280x720",1280,720);Capture("Items-1440x1080",1440,1080);Capture("Items-2560x1080",2560,1080);
                    Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.North));break;
                case 4:
                    Check(EventSystem.current.currentSelectedGameObject==ActiveRows()[1].gameObject,"Gamepad retains row focus");Capture("Items-Gamepad-1920x1080",1920,1080);InputSystem.RemoveDevice(Pad);
                    var keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.F12));break;
                case 5:
                    Check(EventSystem.current.currentSelectedGameObject==ActiveRows()[1].gameObject,"Keyboard retains row focus");
                    var stock = Options(150);
                    stock[1] = new DialogueShopCategory("Shop", Enumerable.Repeat(stock[1].Options, 6).SelectMany(group => group).ToArray());
                    Ui.Bind(stock,150,"");Ui.SetInteractive(true);
                    Canvas.ForceUpdateCanvases();
                    Gear.Scroll.verticalNormalizedPosition=1;
                    Check(Field<Scrollbar>(Gear,"m_scrollbar").gameObject.activeSelf,"Expanded catalogue shows scrollbar");
                    float before=Gear.Scroll.content.anchoredPosition.y;
                    Gear.Scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-1)});
                    Check(Gear.Scroll.content.anchoredPosition.y>before,"Mouse wheel scrolls the list");
                    Gear.Scroll.verticalNormalizedPosition=0;Capture("Items-Bottom-1920x1080",1920,1080);
                    Ui.Bind(Options(150,"Cannot carry this item (inventory full or player unavailable)"),150,"");Ui.SetInteractive(true);break;
                case 6:
                    Check(ActiveRows().All(row=>!row.Available),"Inventory or eligibility failure disables buying");Capture("Items-Unavailable-1920x1080",1920,1080);
                    Ui.Bind(new[]{new DialogueShopCategory("Deliveries",Array.Empty<DialogueShopOption>()),new DialogueShopCategory("Shop",Array.Empty<DialogueShopOption>())},0,"");Ui.SetInteractive(true);break;
                case 7:
                    Check(!Field<GameObject>(Gear,"m_bottomArrow").activeSelf && !Field<Scrollbar>(Gear,"m_scrollbar").gameObject.activeSelf,"Empty list hides scrollbar and misleading continuation cue");
                    Check(ActiveRows().Length==0,"Empty tab has no purchasable stale row");Capture("Items-Empty-1920x1080",1920,1080);
                    Ui.Bind(Options(1500),1500,"");Ui.SetInteractive(true);
                    EventSystem.current.SetSelectedGameObject(Field<Button>(Gear,"m_weaponsTab").gameObject);
                    ExecuteEvents.Execute(Field<Button>(Gear,"m_weaponsTab").gameObject,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);break;
                case 8:
                    Check(Gear.ActiveTab==0 && EventSystem.current.currentSelectedGameObject==ActiveRows()[2].gameObject,"Tab submit restores that category's selected row");
                    Check(Purchases==1,"Tab changes never trigger a purchase");
                    var vehicle=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/VehicleShopTerminal.prefab").GetComponent<DispatcherMenuController>();
                    Check(AssetDatabase.GetAssetPath(Field<DispatcherMenuUI>(vehicle,"m_menuPrefab"))!="Assets/_Project/Prefabs/UI/GearShop/GearShopUI.prefab","Vehicle shop does not use the weapon/item UI asset");
                    EventSystem.current.SetSelectedGameObject(ActiveRows()[1].gameObject);Gear.Scroll.verticalNormalizedPosition=1;Ui.ShowNotice("");
                    Pad=InputSystem.AddDevice<Gamepad>();InputSystem.QueueStateEvent(Pad,new GamepadState().WithButton(GamepadButton.North));break;
                case 9:
                    Capture("Weapons-Gamepad-1920x1080",1920,1080);InputSystem.RemoveDevice(Pad);
                    Time.timeScale=0;
                    Ui.Bind(Options(0),0,"");
                    Ui.ShowGearResult("Shotgun",true,1500,true,"");
                    Check(!Ui.IsConfirmingPurchase && Field<CanvasGroup>(Ui,"m_group").interactable,"Purchase leaves browsing enabled");
                    Check(EventSystem.current.currentSelectedGameObject==ActiveRows()[1].gameObject,"Purchase preserves focus");
                    Capture("Equipped-1920x1080",1920,1080);
                    Next+=.6;break;
                case 10:
                    Check(Field<TMP_Text>(Gear,"m_receipt").text=="","Receipt clears while paused");Time.timeScale=1;
                    Capture("Restored-1920x1080",1920,1080);Finish(0);break;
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
