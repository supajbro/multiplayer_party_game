using System;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Explicit authoring only; no import, reload or Play-mode callbacks.
public static class RefineHostGamePass5
{
    const string Folder="Assets/_Project/Prefabs/UI/DepotMenu/";
    static readonly Color Cream=new Color32(255,243,216,255);
    static TMP_FontAsset Heading=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
    public static void Author()
    {
        if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Use isolated menu batch copy");
        var host=PrefabUtility.LoadPrefabContents(Folder+"HostScreen.prefab");
        try
        {
            var panel=host.transform.Find("Host terminal");if(panel!=null)panel.gameObject.SetActive(false);
            Label(host.transform,"Host title","HOST GAME",24,198,700,70,64);
            var visibility=host.transform.Find("Visibility heading").GetComponent<TMP_Text>();
            Place(visibility.rectTransform,24,286,688,44);visibility.font=Heading;visibility.fontSize=32;
            var capacity=host.transform.Find("Capacity heading").GetComponent<TMP_Text>();
            Place(capacity.rectTransform,24,506,688,44);capacity.font=Heading;capacity.fontSize=32;
            var description=host.transform.Find("Visibility description").GetComponent<TMP_Text>();
            Place(description.rectTransform,24,428,688,76);description.fontSize=28;
            description.textWrappingMode=TextWrappingModes.Normal;description.alignment=TextAlignmentOptions.TopLeft;
            description.raycastTarget=false;
            Style(host.transform.Find("Public").GetComponent<Button>(),24,340,334,80,38,false,true);
            Style(host.transform.Find("Friends Only").GetComponent<Button>(),378,340,334,80,38,false,true);
            for(int i=0;i<3;i++)Style(host.transform.Find((i+2).ToString()).GetComponent<Button>(),24+i*236,562,216,84,42,false,true);
            Style(host.transform.Find("Create Lobby").GetComponent<Button>(),24,704,688,100,50,true,false);
            var back=host.transform.Find("Back").GetComponent<Button>();Style(back,0,0,220,64,32,false,false);
            var br=back.GetComponent<RectTransform>();br.anchorMin=br.anchorMax=br.pivot=Vector2.one;br.anchoredPosition=Vector2.zero;
            var marker=Rect(host.transform,"Host showcase anchor");Anchor(marker,new Vector2(.7f,.205f),Vector2.zero);
            var name=Label(host.transform,"Host character name","Wheelie",0,0,510,44,36);
            Anchor(name.rectTransform,new Vector2(.7f,.15f),new Vector2(510,44));name.alignment=TextAlignmentOptions.Center;
            Record(host);PrefabUtility.SaveAsPrefabAsset(host,Folder+"HostScreen.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(host);}
        var root=PrefabUtility.LoadPrefabContents(Folder+"DepotMenuUI.prefab");
        try
        {
            var menu=root.GetComponent<DepotMenuController>();
            menu.HostTitle=menu.HostPage.transform.Find("Host title").GetComponent<TMP_Text>();
            menu.HostCharacterName=menu.HostPage.transform.Find("Host character name").GetComponent<TMP_Text>();
            menu.HostShowcaseAnchor=menu.HostPage.transform.Find("Host showcase anchor") as RectTransform;
            menu.HostShowcaseScale=2.05f;menu.HostShowcaseDepth=16;menu.HostShowcaseEulerOffset=new Vector3(0,8,0);menu.HostRingScale=.65f;
            menu.HostLogoPosition=new Vector2(24,0);menu.HostLogoSize=new Vector2(396,210);menu.HostHint="Set up your next delivery shift.";
            menu.HostPage.FirstSelected=menu.PublicButton;
            Nav(menu.PublicButton,menu.HostBack,menu.PlayerLimitButtons[0],null,menu.FriendsButton);
            Nav(menu.FriendsButton,menu.HostBack,menu.PlayerLimitButtons[2],menu.PublicButton,null);
            for(int i=0;i<3;i++)Nav(menu.PlayerLimitButtons[i],i==2?menu.FriendsButton:menu.PublicButton,menu.CreateButton,
                i>0?menu.PlayerLimitButtons[i-1]:null,i<2?menu.PlayerLimitButtons[i+1]:null);
            Nav(menu.CreateButton,menu.PlayerLimitButtons[2],null,null,menu.HostBack);
            Nav(menu.HostBack,null,menu.PublicButton,menu.FriendsButton,null);
            Record(root);PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotMenuUI.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();Debug.Log("HOST_PASS5_AUTHOR saved existing HostScreen and DepotMenuUI; background/main-menu assets retained.");
        EditorApplication.Exit(0);
    }
    static void Style(Button button,float x,float y,float w,float h,float size,bool primary,bool choice)
    {
        Place(button.GetComponent<RectTransform>(),x,y,w,h);
        var feedback=button.GetComponent<DepotMenuButton>();var face=button.transform.Find("Button face").GetComponent<TerminalScreenGraphic>();
        feedback.Label.font=Heading;feedback.Label.fontSize=size;feedback.Label.alignment=TextAlignmentOptions.Center;
        feedback.Label.textWrappingMode=TextWrappingModes.NoWrap;feedback.Label.color=primary?new Color32(20,41,54,255):Cream;
        face.color=primary?new Color32(255,174,30,255):new Color32(37,65,81,255);
        Radius(face,16);
        var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(1.04f,1.04f,1.04f,1);
        colors.pressedColor=new Color(.83f,.83f,.83f,1);colors.fadeDuration=.1f;button.colors=colors;
        var shadow=face.GetComponent<Shadow>();if(shadow==null)shadow=face.gameObject.AddComponent<Shadow>();
        shadow.effectColor=new Color(0,.025f,.04f,.35f);shadow.effectDistance=new Vector2(0,-3);
        var rim=face.GetComponent<Outline>();if(rim==null)rim=face.gameObject.AddComponent<Outline>();
        rim.effectColor=new Color(.65f,.82f,.92f,.18f);rim.effectDistance=new Vector2(0,1);
        if(feedback.FocusPointer!=null)
        {
            var pointer=feedback.FocusPointer.GetComponent<TMP_Text>();pointer.fontSize=32;pointer.color=Cream;
            Place(pointer.rectTransform,12,(h-42)/2,30,42);
        }
        if(choice)
        {
            feedback.ChosenSurface=face;feedback.ChosenColor=new Color32(53,84,102,255);feedback.UnchosenColor=new Color32(37,65,81,255);
            var markObject=feedback.ChosenMark;
            var oldText=markObject.GetComponent<TMP_Text>();if(oldText!=null)UnityEngine.Object.DestroyImmediate(oldText);
            if(markObject.GetComponent<CanvasRenderer>()==null)markObject.AddComponent<CanvasRenderer>();
            var mark=markObject.GetComponent<SelectionCheckGraphic>();if(mark==null)mark=markObject.AddComponent<SelectionCheckGraphic>();
            mark.color=Cream;mark.raycastTarget=false;
            var mr=mark.rectTransform;mr.anchorMin=mr.anchorMax=mr.pivot=Vector2.one;mr.anchoredPosition=new Vector2(-10,-7);mr.sizeDelta=new Vector2(26,26);
        }
        Record(button.gameObject);
    }
    static void Nav(Selectable target,Selectable up,Selectable down,Selectable left,Selectable right)
    {target.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=up,selectOnDown=down,selectOnLeft=left,selectOnRight=right};}
    static RectTransform Rect(Transform parent,string name)
    {var r=parent.Find(name) as RectTransform;if(r==null){r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);}return r;}
    static TMP_Text Label(Transform parent,string name,string value,float x,float y,float w,float h,float size)
    {
        var r=Rect(parent,name);Place(r,x,y,w,h);var t=r.GetComponent<TMP_Text>();if(t==null)t=r.gameObject.AddComponent<TextMeshProUGUI>();
        t.font=Heading;t.text=value;t.fontSize=size;t.color=Cream;t.raycastTarget=false;return t;
    }
    static void Place(RectTransform r,float x,float y,float w,float h)
    {r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Anchor(RectTransform r,Vector2 a,Vector2 size)
    {r.anchorMin=r.anchorMax=a;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=size;}
    static void Radius(TerminalScreenGraphic g,float radius)
    {var s=new SerializedObject(g);s.FindProperty("m_cornerRadius").floatValue=radius;s.ApplyModifiedPropertiesWithoutUndo();}
    static void Record(GameObject root)
    {foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
}
