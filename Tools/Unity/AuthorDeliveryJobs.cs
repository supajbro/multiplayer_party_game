using System;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit saved-asset refinement. Nothing runs on import, reload or entering Play mode.
public static class AuthorDeliveryJobs
{
    static readonly Color Navy=new Color32(20,41,54,255), Cream=new Color32(255,243,216,255), Muted=new Color32(180,202,211,255);
    static TMP_FontAsset Body,Heading;
    public static void Review(){Run();AssetDatabase.Refresh();ReviewDeliveryPurchase.Run();}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/delivery-purchase-unity/Assets"))throw new Exception("Isolated batch project only");
        var args=Environment.GetCommandLineArgs();int pass=int.Parse(args[Array.IndexOf(args,"--delivery-pass")+1]);
        const string fonts="Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/";
        Body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fonts+"BarlowSemiCondensed-Regular SDF.asset");
        Heading=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fonts+"BarlowSemiCondensed-BoldItalic SDF.asset");
        var root=PrefabUtility.LoadPrefabContents(AuthorDeliveryPurchase.MenuPath);
        try
        {
            var ui=root.GetComponent<DispatcherMenuUI>();var so=new SerializedObject(ui);
            var panel=((GameObject)so.FindProperty("m_deliveriesPanel").objectReferenceValue).transform;
            var heading=panel.Find("PurchaseHeading").GetComponent<TMP_Text>();heading.text="DELIVERY JOBS";Place(heading.rectTransform,180,26,540,68);heading.fontSize=54;
            panel.Find("HeaderDivider").gameObject.SetActive(false);
            if(panel.Find("DeliveryArrow")==null)
            {
                var arrow=Glyph(panel,"DeliveryArrow",DeliveryPurchaseGraphic.Shape.Pointer,132,42,24,30,Cream);
                Surface(panel,"DeliveryArrowTail",112,53,24,8,Cream,0);
            }
            var costHeading=panel.Find("CostHeading").GetComponent<TMP_Text>();costHeading.text="UPFRONT FEE";Place(costHeading.rectTransform,608,108,184,42);costHeading.fontSize=28;
            var payoutHeading=panel.Find("PayoutHeading").GetComponent<TMP_Text>();payoutHeading.text="COMPLETION PAYOUT";Place(payoutHeading.rectTransform,834,108,220,42);payoutHeading.fontSize=28;
            if(pass>=2)
            {
                costHeading.fontSize=32;
                Place(payoutHeading.rectTransform,794,108,300,42);payoutHeading.fontSize=32;
            }
            if(pass>=3)
            {
                Place(heading.rectTransform,180,26,440,68);
                var funds=(TMP_Text)so.FindProperty("m_funds").objectReferenceValue;
                Place(funds.rectTransform,650,32,410,62);
            }
            so.FindProperty("m_freeActionText").stringValue="ACCEPT JOB";so.FindProperty("m_paidActionText").stringValue="ACCEPT JOB";
            so.FindProperty("m_includeActionFee").boolValue=true;
            string[] difficulty={"EASY","MEDIUM","HARD"},routes={"Mostly flat","Rolling hills","Long route"};
            var cards=so.FindProperty("m_deliveries");
            for(int i=0;i<cards.arraySize;i++)
            {
                var card=(DispatcherDeliveryButton)cards.GetArrayElementAtIndex(i).objectReferenceValue;var cso=new SerializedObject(card);
                var artwork=(Image)cso.FindProperty("m_artwork").objectReferenceValue;artwork.gameObject.SetActive(false);
                card.transform.Find("Divider").gameObject.SetActive(false);
                var title=(TMP_Text)cso.FindProperty("m_title").objectReferenceValue;Place(title.rectTransform,40,12,500,66);title.fontSize=50;title.fontStyle|=FontStyles.UpperCase;
                var desc=(TMP_Text)cso.FindProperty("m_description").objectReferenceValue;Place(desc.rectTransform,208,76,332,48);desc.fontSize=36;
                cso.FindProperty("m_routeSummary").stringValue=routes[i];
                var badge=card.transform.Find("DifficultyBadge");
                if(badge==null)
                {
                    badge=Surface(card.transform,"DifficultyBadge",40,78,144,44,Navy,9).transform;
                    var ring=Glyph(badge,"BadgeOutline",DeliveryPurchaseGraphic.Shape.FocusRing,0,0,144,44,Muted);
                    var rso=new SerializedObject(ring);rso.FindProperty("m_radius").floatValue=9;rso.FindProperty("m_thickness").floatValue=2;rso.ApplyModifiedPropertiesWithoutUndo();
                    var text=Label(badge,"Difficulty",difficulty[i],8,0,128,44,34,true);text.alignment=TextAlignmentOptions.Center;
                    Label(card.transform,"RouteSeparator","·",190,76,18,48,36,false);
                }
                var reason=(TMP_Text)cso.FindProperty("m_reason").objectReferenceValue;Place(reason.rectTransform,82,128,458,48);reason.fontSize=34;reason.fontSizeMin=26;reason.fontSizeMax=34;
                Place(card.transform.Find("PurchaseLock") as RectTransform,42,140,24,28);
                Place(card.transform.Find("CostRule") as RectTransform,560,28,2,128);Place(card.transform.Find("PayoutRule") as RectTransform,782,28,2,128);
                var cost=(TMP_Text)cso.FindProperty("m_cost").objectReferenceValue;Place(cost.rectTransform,584,56,184,72);cost.fontSize=50;
                var payout=(TMP_Text)cso.FindProperty("m_payout").objectReferenceValue;Place(payout.rectTransform,810,56,220,72);payout.fontSize=50;
                cso.ApplyModifiedPropertiesWithoutUndo();
                foreach(var t in card.GetComponentsInChildren<Transform>(true))
                {
                    if(PrefabUtility.IsPartOfPrefabInstance(t.gameObject))PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                    foreach(var c in t.GetComponents<Component>())if(c!=null && PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,AuthorDeliveryPurchase.MenuPath);
            Debug.Log("Delivery Jobs saved, pass "+pass);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static RectTransform Rect(Transform p,string name,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer)).GetComponent<RectTransform>();r.SetParent(p,false);Place(r,x,y,w,h);return r;}
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static TerminalScreenGraphic Surface(Transform p,string name,float x,float y,float w,float h,Color color,float radius){var g=Rect(p,name,x,y,w,h).gameObject.AddComponent<TerminalScreenGraphic>();g.color=color;g.raycastTarget=false;var so=new SerializedObject(g);so.FindProperty("m_cornerRadius").floatValue=radius;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static DeliveryPurchaseGraphic Glyph(Transform p,string name,DeliveryPurchaseGraphic.Shape shape,float x,float y,float w,float h,Color color){var g=Rect(p,name,x,y,w,h).gameObject.AddComponent<DeliveryPurchaseGraphic>();g.color=color;g.raycastTarget=false;var so=new SerializedObject(g);so.FindProperty("m_shape").enumValueIndex=(int)shape;so.ApplyModifiedPropertiesWithoutUndo();return g;}
    static TMP_Text Label(Transform p,string name,string value,float x,float y,float w,float h,float size,bool heading){var t=Rect(p,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();t.font=heading?Heading:Body;t.fontSize=size;t.color=Cream;t.text=value;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
}
