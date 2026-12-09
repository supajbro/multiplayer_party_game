using System;
using System.IO;
using System.Linq;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit batch-only edit of the affected saved prefab. Never runs on import or Play mode.
public static class AuthorDeliveryPurchase
{
    public const string MenuPath="Assets/_Project/Prefabs/UI/DispatcherMenuUI.prefab";
    static readonly Color Navy=new Color32(20,41,54,255), Raised=new Color32(37,65,81,255), Cream=new Color32(255,243,216,255), Cyan=new Color32(89,220,255,255), Amber=new Color32(255,191,71,255);
    static TMP_FontAsset Body,Heading;
    static int Pass;
    public static void Review(){Run();AssetDatabase.Refresh();ReviewDeliveryPurchase.Run();}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/delivery-purchase-unity/Assets")) throw new Exception("Use isolated batch project");
        var args=Environment.GetCommandLineArgs(); Pass=int.Parse(args[Array.IndexOf(args,"--delivery-pass")+1]);
        Body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
        Heading=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
        var root=PrefabUtility.LoadPrefabContents(MenuPath);
        try
        {
            var ui=root.GetComponent<DispatcherMenuUI>(); var so=new SerializedObject(ui);
            if(root.transform.Find("MenuContent/DeliveriesPanel/PurchaseScreen")!=null)
            {
                Refine(root,so);PrefabUtility.SaveAsPrefabAsset(root,MenuPath);return;
            }
            var panel=(GameObject)so.FindProperty("m_deliveriesPanel").objectReferenceValue;
            var content=(RectTransform)so.FindProperty("m_menuContent").objectReferenceValue;
            var layout=panel.GetComponent<VerticalLayoutGroup>(); layout.enabled=false;
            Place(panel.transform as RectTransform,0,0,1100,780);
            var surface=Surface(panel.transform,"PurchaseScreen",0,0,1100,780,Navy,76);surface.transform.SetAsFirstSibling();
            Glyph(panel.transform,"CouchMark",DeliveryPurchaseGraphic.Shape.Couch,40,35,70,48,Cream);
            Line(panel.transform,"HeaderDivider",130,26,2,68,Cream);
            Label(panel.transform,"PurchaseHeading","COUCH DELIVERY",152,26,545,68,46,true);
            var funds=(TMP_Text)so.FindProperty("m_funds").objectReferenceValue;
            funds.transform.SetParent(panel.transform,false);Place(funds.rectTransform,740,32,320,62);Style(funds,34,false);funds.alignment=TextAlignmentOptions.MidlineRight;
            Line(panel.transform,"HeaderRule",40,104,1020,2,Raised);
            Label(panel.transform,"CostHeading","COST",690,110,150,30,26,false).alignment=TextAlignmentOptions.Center;
            Label(panel.transform,"PayoutHeading","PAYOUT",850,110,200,30,26,false).alignment=TextAlignmentOptions.Center;
            var cards=so.FindProperty("m_deliveries");
            string[] summaries={"Nearby · Mostly flat","Longer route · Rolling hills","Far end · Mansion run"};
            var buttons=new Button[3];
            for(int i=0;i<cards.arraySize;i++)
            {
                var card=(DispatcherDeliveryButton)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                var cso=new SerializedObject(card); var r=card.transform as RectTransform;
                Place(r,24,148+i*178,1052,164);
                var oldImage=card.GetComponent<Image>();oldImage.enabled=false;
                var oldHighlight=(Image)cso.FindProperty("m_highlight").objectReferenceValue;oldHighlight.enabled=false;
                var bg=Surface(card.transform,"PurchaseSurface",0,0,1052,164,Raised,22);bg.raycastTarget=true;bg.transform.SetAsFirstSibling();
                var button=card.GetComponent<Button>(); buttons[i]=button;button.targetGraphic=bg;button.transition=Selectable.Transition.None;
                var focus=Glyph(card.transform,"PurchaseFocus",DeliveryPurchaseGraphic.Shape.FocusRing,0,0,1052,164,Cyan);focus.enabled=false;
                var pointer=Glyph(card.transform,"PurchasePointer",DeliveryPurchaseGraphic.Shape.Pointer,-24,66,18,30,Cyan);pointer.gameObject.SetActive(false);
                var art=(Image)cso.FindProperty("m_artwork").objectReferenceValue; Place(art.rectTransform,20,18,224,128);art.preserveAspect=true;
                var divider=card.transform.Find("Divider"); if(divider!=null) {Place(divider as RectTransform,264,22,2,120);divider.GetComponent<Image>().color=Cream;}
                var title=(TMP_Text)cso.FindProperty("m_title").objectReferenceValue;Place(title.rectTransform,288,14,370,58);Style(title,44,true);
                var desc=(TMP_Text)cso.FindProperty("m_description").objectReferenceValue;Place(desc.rectTransform,288,70,370,40);Style(desc,30,false);
                var economy=(TMP_Text)cso.FindProperty("m_economy").objectReferenceValue;economy.gameObject.SetActive(false);
                var reason=(TMP_Text)cso.FindProperty("m_reason").objectReferenceValue;Place(reason.rectTransform,328,112,350,40);Style(reason,30,false);reason.color=Amber;
                var locked=Glyph(card.transform,"PurchaseLock",DeliveryPurchaseGraphic.Shape.Lock,290,120,24,27,Cream);
                Line(card.transform,"CostRule",686,28,2,108,Cream);Line(card.transform,"PayoutRule",844,28,2,108,Cream);
                var cost=Label(card.transform,"PurchaseCost","FREE",698,48,136,66,46,true);cost.alignment=TextAlignmentOptions.Center;
                var payout=Label(card.transform,"PurchasePayout","$1,500",852,48,184,66,46,true);payout.alignment=TextAlignmentOptions.Center;
                Ref(cso,"m_cost",cost);Ref(cso,"m_payout",payout);Ref(cso,"m_purchaseFocus",focus);Ref(cso,"m_focusPointer",pointer.gameObject);Ref(cso,"m_lock",locked.gameObject);
                cso.FindProperty("m_routeSummary").stringValue=summaries[i];cso.ApplyModifiedPropertiesWithoutUndo();
                foreach(var component in card.GetComponentsInChildren<Component>(true)) if(component!=null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            var actionSurface=Surface(panel.transform,"AcceptDelivery",220,700,660,70,Amber,18);actionSurface.raycastTarget=true;
            var accept=actionSurface.gameObject.AddComponent<Button>();accept.targetGraphic=actionSurface;accept.transition=Selectable.Transition.ColorTint;
            var colors=accept.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(.94f,1,1);colors.selectedColor=Color.white;colors.pressedColor=new Color(.78f,.78f,.78f);colors.disabledColor=Color.white;accept.colors=colors;
            var key=Label(accept.transform,"AcceptPrompt","ENTER",16,13,120,44,28,true);key.alignment=TextAlignmentOptions.Center;key.color=Navy;
            Line(accept.transform,"KeyDivider",140,16,2,38,Navy);
            var actionText=Label(accept.transform,"AcceptLabel","ACCEPT FREE DELIVERY",156,9,484,52,38,true);actionText.color=Navy;actionText.alignment=TextAlignmentOptions.Center;
            var feedback=(TMP_Text)so.FindProperty("m_feedback").objectReferenceValue;feedback.transform.SetParent(panel.transform,false);Place(feedback.rectTransform,40,772,1020,34);Style(feedback,24,false);feedback.alignment=TextAlignmentOptions.Center;feedback.text="";
            Ref(so,"m_purchaseAction",accept);Ref(so,"m_purchaseLabel",actionText);Ref(so,"m_purchasePrompt",key);Ref(so,"m_purchaseSurface",actionSurface);so.ApplyModifiedPropertiesWithoutUndo();
            for(int i=0;i<3;i++) {var nav=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=buttons[(i+2)%3],selectOnDown=buttons[(i+1)%3],selectOnRight=accept};buttons[i].navigation=nav;PrefabUtility.RecordPrefabInstancePropertyModifications(buttons[i]);}
            accept.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=buttons[0],selectOnUp=buttons[0]};
            PrefabUtility.SaveAsPrefabAsset(root,MenuPath);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();
        Debug.Log("Delivery purchase saved, pass "+Pass);
    }
    static void Ref(SerializedObject so,string name,Object value){so.FindProperty(name).objectReferenceValue=value;}
    static void Refine(GameObject root,SerializedObject so)
    {
        foreach(var graphic in root.GetComponentsInChildren<Graphic>(true))
            if(graphic.GetComponent<CanvasRenderer>()==null)graphic.gameObject.AddComponent<CanvasRenderer>();
        var action=(Button)so.FindProperty("m_purchaseAction").objectReferenceValue;
        Place(action.transform as RectTransform,220,690,660,68);
        var feedback=(TMP_Text)so.FindProperty("m_feedback").objectReferenceValue;Place(feedback.rectTransform,40,758,1020,26);
        var label=(TMP_Text)so.FindProperty("m_purchaseLabel").objectReferenceValue;
        label.enableAutoSizing=true;label.fontSizeMin=26;label.fontSizeMax=38;
        var key=(TMP_Text)so.FindProperty("m_purchasePrompt").objectReferenceValue;
        var divider=action.transform.Find("KeyDivider");if(divider!=null){divider.SetParent(key.transform,false);Place(divider as RectTransform,124,3,2,38);}
        foreach(var card in root.GetComponentsInChildren<DispatcherDeliveryButton>(true))
        {
            var cso=new SerializedObject(card);var reason=(TMP_Text)cso.FindProperty("m_reason").objectReferenceValue;
            reason.fontSize=26;reason.enableAutoSizing=true;reason.fontSizeMin=22;reason.fontSizeMax=26;
            reason.textWrappingMode=TextWrappingModes.Normal;reason.overflowMode=TextOverflowModes.Truncate;
            Place(reason.rectTransform,328,108,350,52);
            foreach(var component in card.GetComponentsInChildren<Component>(true))if(component!=null && PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
        if(action.GetComponent<DepotMenuButton>()==null)
        {
            var ring=Glyph(action.transform,"AcceptFocus",DeliveryPurchaseGraphic.Shape.FocusRing,-4,-4,668,76,Cyan);ring.enabled=false;
            var feedbackButton=action.gameObject.AddComponent<DepotMenuButton>();feedbackButton.Label=label;feedbackButton.FocusBorder=ring;
            var fso=new SerializedObject(feedbackButton);fso.FindProperty("m_focusScale").floatValue=1;fso.ApplyModifiedPropertiesWithoutUndo();
        }
        if(Pass>=3)
        {
            var panel=((GameObject)so.FindProperty("m_deliveriesPanel").objectReferenceValue).transform;
            var rootRect=(RectTransform)root.transform;rootRect.sizeDelta=new Vector2(1100,920);
            Place(panel as RectTransform,0,0,1100,920);Place(panel.Find("PurchaseScreen") as RectTransform,0,0,1100,920);
            var heading=panel.Find("PurchaseHeading").GetComponent<TMP_Text>();heading.fontSize=54;
            var costHeading=panel.Find("CostHeading").GetComponent<TMP_Text>();Place(costHeading.rectTransform,722,108,136,42);costHeading.fontSize=28;
            var payoutHeading=panel.Find("PayoutHeading").GetComponent<TMP_Text>();Place(payoutHeading.rectTransform,876,108,184,42);payoutHeading.fontSize=28;
            var cards=so.FindProperty("m_deliveries");
            for(int i=0;i<cards.arraySize;i++)
            {
                var card=(DispatcherDeliveryButton)cards.GetArrayElementAtIndex(i).objectReferenceValue;var cso=new SerializedObject(card);
                Place(card.transform as RectTransform,24,154+i*204,1052,184);
                Place(card.transform.Find("PurchaseSurface") as RectTransform,0,0,1052,184);
                Place(card.transform.Find("PurchaseFocus") as RectTransform,0,0,1052,184);
                Place(card.transform.Find("PurchasePointer") as RectTransform,-24,76,18,30);
                var title=(TMP_Text)cso.FindProperty("m_title").objectReferenceValue;Place(title.rectTransform,288,12,370,66);title.fontSize=50;
                var desc=(TMP_Text)cso.FindProperty("m_description").objectReferenceValue;Place(desc.rectTransform,288,76,370,48);desc.fontSize=36;
                if(i==1)cso.FindProperty("m_routeSummary").stringValue="Long route · Hills";
                var reason=(TMP_Text)cso.FindProperty("m_reason").objectReferenceValue;Place(reason.rectTransform,328,122,350,54);reason.fontSize=34;reason.fontSizeMin=26;reason.fontSizeMax=34;
                Place(card.transform.Find("PurchaseLock") as RectTransform,290,134,24,28);
                foreach(var name in new[]{"PurchaseCost","PurchasePayout"}){var t=card.transform.Find(name).GetComponent<TMP_Text>();var r=t.rectTransform;r.anchoredPosition=new Vector2(r.anchoredPosition.x,-56);r.sizeDelta=new Vector2(r.sizeDelta.x,72);t.fontSize=50;}
                var art=(Image)cso.FindProperty("m_artwork").objectReferenceValue;Place(art.rectTransform,16,22,232,140);
                Place(card.transform.Find("Divider") as RectTransform,264,24,2,136);
                Place(card.transform.Find("CostRule") as RectTransform,686,28,2,128);Place(card.transform.Find("PayoutRule") as RectTransform,844,28,2,128);
                cso.ApplyModifiedPropertiesWithoutUndo();
                foreach(var component in card.GetComponentsInChildren<Component>(true))if(component!=null && PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            Place(action.transform as RectTransform,220,782,660,76);
            label.fontSizeMin=34;label.fontSizeMax=42;Place(label.rectTransform,156,10,488,56);
            Place(key.rectTransform,16,14,120,48);key.color=Cream;key.fontSize=32;
            var keyDivider=key.transform.Find("KeyDivider");if(keyDivider!=null)Object.DestroyImmediate(keyDivider.gameObject);
            var keyboardKey=action.transform.Find("KeyboardKeycap");
            if(keyboardKey==null)
            {
                keyboardKey=Surface(action.transform,"KeyboardKeycap",16,14,120,48,Navy,10).transform;
                keyboardKey.SetSiblingIndex(0);
                var padKey=Surface(action.transform,"GamepadKeycap",52,14,48,48,Navy,24);padKey.transform.SetSiblingIndex(1);padKey.gameObject.SetActive(false);
                Ref(so,"m_keyboardKeycap",keyboardKey.gameObject);Ref(so,"m_gamepadKeycap",padKey.gameObject);so.ApplyModifiedPropertiesWithoutUndo();
            }
            Place(action.transform.Find("AcceptFocus") as RectTransform,-4,-4,668,84);
            var actionFeedback=new SerializedObject(action.GetComponent<DepotMenuButton>());actionFeedback.FindProperty("m_pressScale").floatValue=1;actionFeedback.ApplyModifiedPropertiesWithoutUndo();
            Place(feedback.rectTransform,40,868,1020,44);feedback.fontSize=34;
        }
        Debug.Log("Refined saved delivery purchase, pass "+Pass);
    }
    static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<RectTransform>();r.SetParent(parent,false);Place(r,x,y,w,h);return r;}
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static TerminalScreenGraphic Surface(Transform parent,string name,float x,float y,float w,float h,Color color,float radius){var g=Rect(parent,name,x,y,w,h).gameObject.AddComponent<TerminalScreenGraphic>();g.raycastTarget=false;g.color=color;var so=new SerializedObject(g);so.FindProperty("m_cornerRadius").floatValue=radius;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static void Line(Transform parent,string name,float x,float y,float w,float h,Color color){Surface(parent,name,x,y,w,h,color,0);}
    static DeliveryPurchaseGraphic Glyph(Transform parent,string name,DeliveryPurchaseGraphic.Shape shape,float x,float y,float w,float h,Color color){var g=Rect(parent,name,x,y,w,h).gameObject.AddComponent<DeliveryPurchaseGraphic>();g.color=color;g.raycastTarget=false;var so=new SerializedObject(g);so.FindProperty("m_shape").enumValueIndex=(int)shape;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static TMP_Text Label(Transform parent,string name,string text,float x,float y,float w,float h,float size,bool heading){var t=Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();Style(t,size,heading);t.text=text;return t;}
    static void Style(TMP_Text t,float size,bool heading){t.font=heading?Heading:Body;t.fontSize=size;t.color=Cream;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.enableAutoSizing=false;}
}
