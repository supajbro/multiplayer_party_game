using System;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit, batch-only authoring of saved assets. Never runs on import/reload/Play mode.
public static class AuthorGearShop
{
    public const string Folder="Assets/_Project/Prefabs/UI/GearShop";
    public const string MenuPath=Folder+"/GearShopUI.prefab", RowPath=Folder+"/GearShopRow.prefab";
    public const string TerminalPath="Assets/_Project/Prefabs/UI/WeaponShopTerminal.prefab";
    static readonly Color Navy=new Color32(20,41,54,255), Raised=new Color32(37,65,81,255), Cream=new Color32(255,243,216,255), Cyan=new Color32(89,220,255,255), Amber=new Color32(255,191,71,255), Muted=new Color32(180,202,211,255);
    static TMP_FontAsset Body,Heading;
    public static void Review(){Run();AssetDatabase.Refresh();ReviewGearShop.Run();}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/delivery-purchase-unity/Assets"))throw new Exception("Isolated batch project only");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/_Project/Prefabs/UI","GearShop");
        const string fonts="Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/";
        Body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fonts+"BarlowSemiCondensed-Regular SDF.asset");Heading=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fonts+"BarlowSemiCondensed-BoldItalic SDF.asset");
        if(AssetDatabase.LoadAssetAtPath<GameObject>(RowPath)==null)
        {
            AssetDatabase.CopyAsset("Assets/_Project/Prefabs/UI/DispatcherDeliveryButton.prefab",RowPath);AuthorRow();
        }
        if(AssetDatabase.LoadAssetAtPath<GameObject>(MenuPath)==null)
        {
            AssetDatabase.CopyAsset("Assets/_Project/Prefabs/UI/WeaponShopTerminalUI.prefab",MenuPath);AuthorMenu();
        }
        var args=Environment.GetCommandLineArgs();int pass=int.Parse(args[Array.IndexOf(args,"--gear-pass")+1]);
        if(pass>=2)Refine(pass);
        var terminal=PrefabUtility.LoadPrefabContents(TerminalPath);
        try
        {
            var so=new SerializedObject(terminal.GetComponent<DispatcherMenuController>());Ref(so,"m_menuPrefab",AssetDatabase.LoadAssetAtPath<DispatcherMenuUI>(MenuPath));so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(terminal,TerminalPath);
        }finally{PrefabUtility.UnloadPrefabContents(terminal);}
        AssetDatabase.SaveAssets();
    }
    static void Refine(int pass)
    {
        var row=PrefabUtility.LoadPrefabContents(RowPath);
        try
        {
            Place(row.transform as RectTransform,0,0,976,240);
            var card=new SerializedObject(row.GetComponent<DispatcherDeliveryButton>());
            card.FindProperty("m_weaponTitlePosition").vector2Value=new Vector2(260,-70);
            card.FindProperty("m_itemTitlePosition").vector2Value=new Vector2(260,-6);
            card.FindProperty("m_itemTitleSize").vector2Value=new Vector2(500,136);
            var title=(TMP_Text)card.FindProperty("m_title").objectReferenceValue;title.textWrappingMode=TextWrappingModes.Normal;
            var desc=(TMP_Text)card.FindProperty("m_description").objectReferenceValue;Place(desc.rectTransform,260,144,500,40);
            var reason=(TMP_Text)card.FindProperty("m_reason").objectReferenceValue;Place(reason.rectTransform,298,184,470,54);
            Place(row.transform.Find("GearLock") as RectTransform,262,194,24,28);
            Place(row.transform.Find("GearSurface") as RectTransform,0,0,976,240);Place(row.transform.Find("GearFocus") as RectTransform,0,0,976,240);Place(row.transform.Find("GearPointer") as RectTransform,-20,104,16,32);
            var artwork=(Image)card.FindProperty("m_artwork").objectReferenceValue;Place(artwork.rectTransform,16,30,220,180);
            var price=(TMP_Text)card.FindProperty("m_cost").objectReferenceValue;Place(price.rectTransform,788,84,166,76);
            Place(row.transform.Find("Divider") as RectTransform,776,40,2,160);
            card.ApplyModifiedPropertiesWithoutUndo();row.GetComponent<LayoutElement>().preferredHeight=240;row.GetComponent<LayoutElement>().minHeight=240;
            PrefabUtility.SaveAsPrefabAsset(row,RowPath);
        }finally{PrefabUtility.UnloadPrefabContents(row);}
        var root=PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            var gear=new SerializedObject(root.GetComponent<GearShopView>());var scroll=(ScrollRect)gear.FindProperty("m_scroll").objectReferenceValue;
            scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            Place(scroll.transform as RectTransform,24,244,1052,592);Place(scroll.viewport,0,0,1008,592);Place(scroll.transform.Find("ListBorder") as RectTransform,0,0,1052,592);
            Place(scroll.transform.Find("ScrollRail") as RectTransform,1020,8,20,540);Place(scroll.transform.Find("MoreArrow") as RectTransform,1018,564,24,20);
            var cue=(GameObject)gear.FindProperty("m_moreBelow").objectReferenceValue;Place(cue.transform as RectTransform,300,840,500,40);
            var note=(TMP_Text)gear.FindProperty("m_note").objectReferenceValue;Place(note.rectTransform,40,884,1020,50);
            if(pass>=3)
            {
                Place(scroll.transform as RectTransform,24,244,1052,644);Place(scroll.viewport,0,0,1008,644);Place(scroll.transform.Find("ListBorder") as RectTransform,0,0,1052,644);
                Place(scroll.transform.Find("ScrollRail") as RectTransform,1012,8,32,592);Place(scroll.transform.Find("MoreArrow") as RectTransform,1014,616,28,20);
                Place(cue.transform as RectTransform,300,892,500,32);
                var hint=cue.transform.Find("Hint").GetComponent<TMP_Text>();Place(hint.rectTransform,44,0,456,32);hint.fontSize=26;
                Place(cue.transform.Find("Chevron") as RectTransform,4,6,24,20);
                Place(note.rectTransform,40,924,1020,36);note.fontSize=28;
                var buy=(Button)gear.FindProperty("m_buy").objectReferenceValue;Place(buy.transform as RectTransform,180,968,740,80);
                var label=(TMP_Text)gear.FindProperty("m_buyLabel").objectReferenceValue;Place(label.rectTransform,156,8,568,64);
                Place(buy.transform.Find("Focus") as RectTransform,-3,-3,746,86);
                Place(buy.transform.Find("KeyboardKey") as RectTransform,16,16,120,48);Place(buy.transform.Find("GamepadKey") as RectTransform,52,16,48,48);Place(buy.transform.Find("Key") as RectTransform,16,16,120,48);
            }
            PrefabUtility.SaveAsPrefabAsset(root,MenuPath);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void AuthorRow()
    {
        var root=PrefabUtility.LoadPrefabContents(RowPath);
        try
        {
            root.name="GearShopRow";Place(root.transform as RectTransform,0,0,976,224);
            root.GetComponent<Image>().enabled=false;
            var card=root.GetComponent<DispatcherDeliveryButton>();var so=new SerializedObject(card);
            ((Image)so.FindProperty("m_highlight").objectReferenceValue).enabled=false;
            var surface=Surface(root.transform,"GearSurface",0,0,976,224,Raised,20);surface.transform.SetAsFirstSibling();surface.raycastTarget=true;
            var button=root.GetComponent<Button>();button.targetGraphic=surface;button.transition=Selectable.Transition.None;
            var focus=Glyph(root.transform,"GearFocus",DeliveryPurchaseGraphic.Shape.FocusRing,0,0,976,224,Cyan);focus.enabled=false;
            var pointer=Glyph(root.transform,"GearPointer",DeliveryPurchaseGraphic.Shape.Pointer,-20,96,16,32,Cyan);pointer.gameObject.SetActive(false);
            var artwork=(Image)so.FindProperty("m_artwork").objectReferenceValue;Place(artwork.rectTransform,16,22,220,180);artwork.preserveAspect=true;artwork.color=Color.white;artwork.raycastTarget=false;
            var title=(TMP_Text)so.FindProperty("m_title").objectReferenceValue;Style(title,48,true);title.textWrappingMode=TextWrappingModes.Normal;title.fontStyle|=FontStyles.UpperCase;Place(title.rectTransform,260,10,500,112);
            var desc=(TMP_Text)so.FindProperty("m_description").objectReferenceValue;Style(desc,32,false);Place(desc.rectTransform,260,126,500,40);
            var reason=(TMP_Text)so.FindProperty("m_reason").objectReferenceValue;Style(reason,30,false);reason.color=Amber;reason.textWrappingMode=TextWrappingModes.Normal;reason.enableAutoSizing=true;reason.fontSizeMin=24;reason.fontSizeMax=30;Place(reason.rectTransform,298,166,470,56);
            Place(root.transform.Find("Divider") as RectTransform,776,36,2,152);root.transform.Find("Divider").GetComponent<Image>().color=Muted;
            ((TMP_Text)so.FindProperty("m_economy").objectReferenceValue).gameObject.SetActive(false);
            var cost=Label(root.transform,"GearPrice","",788,76,166,76,52,true);cost.alignment=TextAlignmentOptions.Center;cost.enableAutoSizing=true;cost.fontSizeMin=42;cost.fontSizeMax=52;
            var locked=Glyph(root.transform,"GearLock",DeliveryPurchaseGraphic.Shape.Lock,262,178,24,28,Amber);locked.gameObject.SetActive(false);
            Ref(so,"m_cost",cost);Ref(so,"m_payout",null);Ref(so,"m_purchaseFocus",focus);Ref(so,"m_focusPointer",pointer.gameObject);Ref(so,"m_lock",locked.gameObject);Ref(so,"m_placeholder",null);
            so.FindProperty("m_routeSummary").stringValue="";so.FindProperty("m_gearShopLayout").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();
            var le=root.GetComponent<LayoutElement>()??root.AddComponent<LayoutElement>();le.preferredHeight=224;le.minHeight=224;le.flexibleHeight=0;
            PrefabUtility.SaveAsPrefabAsset(root,RowPath);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void AuthorMenu()
    {
        var root=PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            root.name="GearShopUI";var ui=root.GetComponent<DispatcherMenuUI>();var so=new SerializedObject(ui);
            var shop=(GameObject)so.FindProperty("m_shopPanel").objectReferenceValue;Place(shop.transform as RectTransform,0,0,1100,1100);
            ((GameObject)so.FindProperty("m_deliveriesPanel").objectReferenceValue).SetActive(false);shop.SetActive(true);
            var oldScroll=(ScrollRect)so.FindProperty("m_shopScroll").objectReferenceValue;oldScroll.enabled=false;
            var content=(RectTransform)so.FindProperty("m_shopContent").objectReferenceValue;var viewport=oldScroll.viewport;
            var bg=Surface(shop.transform,"GearScreen",0,0,1100,1100,Navy,66);bg.transform.SetAsFirstSibling();
            Glyph(shop.transform,"Toolbox",DeliveryPurchaseGraphic.Shape.Toolbox,40,32,70,66,Cream);
            Label(shop.transform,"Heading","GEAR SHOP",132,26,420,76,60,true);
            var funds=(TMP_Text)so.FindProperty("m_funds").objectReferenceValue;funds.transform.SetParent(shop.transform,false);Style(funds,34,false);Place(funds.rectTransform,580,32,480,66);funds.alignment=TextAlignmentOptions.MidlineRight;
            Surface(shop.transform,"HeaderRule",32,112,1036,2,Muted,0);
            var weapons=Action(shop.transform,"WeaponsTab","WEAPONS",220,128,300,64,40,Navy);
            var items=Action(shop.transform,"ItemsTab","ITEMS",580,128,300,64,40,Navy);
            var weaponsLine=Surface(shop.transform,"WeaponsActive",256,192,228,4,Cream,2);
            var itemsLine=Surface(shop.transform,"ItemsActive",616,192,228,4,Cream,2);itemsLine.gameObject.SetActive(false);
            var price=Label(shop.transform,"PriceHeading","PRICE",836,204,166,40,32,false);price.alignment=TextAlignmentOptions.Center;
            var list=Surface(shop.transform,"ScrollingList",24,244,1052,576,Navy,24);list.raycastTarget=true;
            var border=Glyph(list.transform,"ListBorder",DeliveryPurchaseGraphic.Shape.FocusRing,0,0,1052,576,new Color(Muted.r,Muted.g,Muted.b,.5f));var bso=new SerializedObject(border);bso.FindProperty("m_thickness").floatValue=2;bso.ApplyModifiedPropertiesWithoutUndo();
            viewport.SetParent(list.transform,false);Place(viewport,0,0,1008,576);viewport.GetComponent<RectMask2D>().softness=new Vector2Int(0,8);
            content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(0,1);content.anchoredPosition=Vector2.zero;content.sizeDelta=Vector2.zero;
            var group=content.GetComponent<VerticalLayoutGroup>();group.padding=new RectOffset(24,8,12,12);group.spacing=16;group.childControlWidth=group.childControlHeight=true;group.childForceExpandHeight=false;group.childForceExpandWidth=true;
            var fitter=content.GetComponent<ContentSizeFitter>();fitter.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=list.gameObject.AddComponent<ScrollRect>();scroll.content=content;scroll.viewport=viewport;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.inertia=false;scroll.scrollSensitivity=80;
            var track=Surface(list.transform,"ScrollRail",1020,8,20,524,Raised,10);track.raycastTarget=true;
            var scrollbar=track.gameObject.AddComponent<Scrollbar>();scrollbar.direction=Scrollbar.Direction.BottomToTop;
            var handle=Surface(track.transform,"Thumb",0,0,20,524,Cream,10);handle.raycastTarget=true;var hr=handle.rectTransform;hr.anchorMin=Vector2.zero;hr.anchorMax=Vector2.one;hr.offsetMin=hr.offsetMax=Vector2.zero;
            scrollbar.handleRect=hr;scrollbar.targetGraphic=handle;var colors=scrollbar.colors;colors.normalColor=colors.highlightedColor=colors.selectedColor=Color.white;scrollbar.colors=colors;
            scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            var arrow=Glyph(list.transform,"MoreArrow",DeliveryPurchaseGraphic.Shape.DownChevron,1018,548,24,20,Cream);
            var cue=Rect(shop.transform,"ScrollCue",300,828,500,40);Glyph(cue,"Chevron",DeliveryPurchaseGraphic.Shape.DownChevron,0,8,28,24,Cream);Label(cue,"Hint","SCROLL FOR MORE",44,0,456,40,32,true);
            var empty=Label(viewport,"Empty","NO ITEMS IN THIS TAB",40,224,900,90,42,true);empty.alignment=TextAlignmentOptions.Center;empty.gameObject.SetActive(false);
            var note=Label(shop.transform,"PurchaseNote","",40,878,1020,50,32,false);note.alignment=TextAlignmentOptions.Center;
            var buy=Action(shop.transform,"Purchase","BUY & EQUIP",180,956,740,88,42,Amber);
            var label=buy.GetComponent<DepotMenuButton>().Label;Place(label.rectTransform,156,10,568,68);label.alignment=TextAlignmentOptions.Center;label.color=Navy;label.textWrappingMode=TextWrappingModes.Normal;label.enableAutoSizing=true;label.fontSizeMin=26;label.fontSizeMax=42;
            var keyboard=Surface(buy.transform,"KeyboardKey",16,20,120,48,Navy,10);
            var pad=Surface(buy.transform,"GamepadKey",52,20,48,48,Navy,24);pad.gameObject.SetActive(false);
            var key=Label(buy.transform,"Key","ENTER",16,20,120,48,32,true);key.alignment=TextAlignmentOptions.Center;
            var feedback=(TMP_Text)so.FindProperty("m_feedback").objectReferenceValue;feedback.transform.SetParent(shop.transform,false);Style(feedback,28,false);Place(feedback.rectTransform,32,1054,1036,40);feedback.alignment=TextAlignmentOptions.Center;feedback.text="";
            var gear=root.AddComponent<GearShopView>();var gso=new SerializedObject(gear);
            Ref(gso,"m_owner",ui);Ref(gso,"m_rowPrefab",AssetDatabase.LoadAssetAtPath<DispatcherDeliveryButton>(RowPath));Ref(gso,"m_content",content);Ref(gso,"m_scroll",scroll);Ref(gso,"m_scrollbar",scrollbar);
            Ref(gso,"m_weaponsTab",weapons);Ref(gso,"m_itemsTab",items);Ref(gso,"m_buy",buy);Ref(gso,"m_weaponsUnderline",weaponsLine.gameObject);Ref(gso,"m_itemsUnderline",itemsLine.gameObject);Ref(gso,"m_moreBelow",cue.gameObject);Ref(gso,"m_bottomArrow",arrow.gameObject);Ref(gso,"m_empty",empty.gameObject);
            Ref(gso,"m_keyboardKeycap",keyboard.gameObject);Ref(gso,"m_gamepadKeycap",pad.gameObject);Ref(gso,"m_buyLabel",label);Ref(gso,"m_keyLabel",key);Ref(gso,"m_note",note);Ref(gso,"m_buySurface",buy.targetGraphic);gso.ApplyModifiedPropertiesWithoutUndo();
            Ref(so,"m_gearShop",gear);Ref(so,"m_shopScroll",scroll);Ref(so,"m_shopCardPrefab",AssetDatabase.LoadAssetAtPath<DispatcherDeliveryButton>(RowPath));so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,MenuPath);
        }finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static Button Action(Transform p,string name,string value,float x,float y,float w,float h,float size,Color color)
    {
        var surface=Surface(p,name,x,y,w,h,color,16);surface.raycastTarget=true;var button=surface.gameObject.AddComponent<Button>();button.targetGraphic=surface;var colors=button.colors;colors.normalColor=colors.selectedColor=Color.white;colors.highlightedColor=new Color(.94f,1,1);colors.pressedColor=new Color(.8f,.8f,.8f);colors.disabledColor=Color.white;button.colors=colors;
        var label=Label(surface.transform,"Label",value,12,4,w-24,h-8,size,true);label.alignment=TextAlignmentOptions.Center;
        var ring=Glyph(surface.transform,"Focus",DeliveryPurchaseGraphic.Shape.FocusRing,-3,-3,w+6,h+6,Cyan);ring.enabled=false;
        var response=surface.gameObject.AddComponent<DepotMenuButton>();response.Label=label;response.FocusBorder=ring;var so=new SerializedObject(response);so.FindProperty("m_focusScale").floatValue=1;so.FindProperty("m_pressScale").floatValue=1;so.ApplyModifiedPropertiesWithoutUndo();return button;
    }
    static void Ref(SerializedObject so,string name,Object obj)=>so.FindProperty(name).objectReferenceValue=obj;
    static RectTransform Rect(Transform p,string name,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<RectTransform>();r.SetParent(p,false);Place(r,x,y,w,h);return r;}
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static TerminalScreenGraphic Surface(Transform p,string name,float x,float y,float w,float h,Color color,float radius){var g=Rect(p,name,x,y,w,h).gameObject.AddComponent<TerminalScreenGraphic>();g.color=color;g.raycastTarget=false;var so=new SerializedObject(g);so.FindProperty("m_cornerRadius").floatValue=radius;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static DeliveryPurchaseGraphic Glyph(Transform p,string name,DeliveryPurchaseGraphic.Shape shape,float x,float y,float w,float h,Color color){var g=Rect(p,name,x,y,w,h).gameObject.AddComponent<DeliveryPurchaseGraphic>();g.color=color;g.raycastTarget=false;var so=new SerializedObject(g);so.FindProperty("m_shape").enumValueIndex=(int)shape;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static TMP_Text Label(Transform p,string name,string value,float x,float y,float w,float h,float size,bool heading){var t=Rect(p,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();Style(t,size,heading);t.text=value;return t;}
    static void Style(TMP_Text t,float size,bool heading){t.font=heading?Heading:Body;t.fontSize=size;t.color=Cream;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.enableAutoSizing=false;}
}
