using System;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit batch authoring only. Existing GUIDs/references are retained; no import callbacks.
public static class AuthorJoinGameConcept
{
    const string Folder="Assets/_Project/Prefabs/UI/DepotMenu/";
    static readonly Color Cream=new Color32(255,243,216,255), Navy=new Color32(37,65,81,255);
    static TMP_FontAsset Heading=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
    static TMP_FontAsset Body=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
    public static void Author()
    {
        try
        {
            if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Use isolated batch project.");
            EditRow();EditPage();EditBindings();AssetDatabase.SaveAssets();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--join-capture-after-author")>=0)ReviewJoinGameConcept.Run();
            else EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void EditRow()
    {
        var root=PrefabUtility.LoadPrefabContents(Folder+"DepotLobbyRow.prefab");
        try
        {
            var row=root.GetComponent<DepotLobbyRow>();var rect=root.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1120,104);
            root.GetComponent<LayoutElement>().preferredHeight=104;
            var backing=root.transform.Find("Row backing").GetComponent<RectTransform>();Stretch(backing);
            var graphic=backing.GetComponent<TerminalScreenGraphic>();graphic.color=new Color32(29,57,72,255);Radius(graphic,16);
            Rim(graphic,.3f);
            Text(row.HostName,46,true);Columns(row.HostName.rectTransform,0,.45f,28,-8,18);row.HostName.alignment=TextAlignmentOptions.Left;
            row.HostName.richText=false;row.HostName.overflowMode=TextOverflowModes.Ellipsis;
            Text(row.PlayerCount,46,true);Columns(row.PlayerCount.rectTransform,.50f,.66f,0,0,18);
            Style(row.JoinButton,46);Columns(row.JoinButton.GetComponent<RectTransform>(),.71f,.98f,0,0,16);
            var feedback=row.JoinButton.GetComponent<DepotMenuButton>();feedback.FocusSurface=row.JoinButton.transform.Find("Button face").GetComponent<Graphic>();
            feedback.Label.rectTransform.anchorMin=Vector2.zero;feedback.Label.rectTransform.anchorMax=Vector2.one;
            feedback.Label.rectTransform.offsetMin=new Vector2(42,0);feedback.Label.rectTransform.offsetMax=new Vector2(-14,0);
            feedback.NormalSurfaceColor=Navy;feedback.NormalLabelColor=Cream;
            var settings=new SerializedObject(feedback);settings.FindProperty("m_focusScale").floatValue=1.015f;settings.ApplyModifiedPropertiesWithoutUndo();
            row.ActionLabel.text="Join";row.ActionLabel.richText=false;
            Record(root);PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotLobbyRow.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void EditPage()
    {
        var page=PrefabUtility.LoadPrefabContents(Folder+"JoinScreen.prefab");
        try
        {
            page.transform.Find("Browser terminal").gameObject.SetActive(false);
            var title=Label(page.transform,"Join title","JOIN GAME",72,true);Top(title.rectTransform,234,0,900,76);title.alignment=TextAlignmentOptions.Left;
            var subtitle=Label(page.transform,"Join subtitle","Find a public crew, or join friends through Steam.",28,false);Top(subtitle.rectTransform,234,76,1140,44);subtitle.alignment=TextAlignmentOptions.Left;
            var divider=Rect(page.transform,"Header divider");var line=divider.GetComponent<Image>()??divider.gameObject.AddComponent<Image>();line.color=new Color(.84f,.91f,.93f,.8f);line.raycastTarget=false;Top(divider,204,0,2,100);
            var heading=Label(page.transform,"Public games heading","PUBLIC GAMES",42,true);Top(heading.rectTransform,0,128,330,60);heading.alignment=TextAlignmentOptions.Left;
            var count=Label(page.transform,"Public games count","0 games found",28,false);Top(count.rectTransform,266,138,400,44);count.alignment=TextAlignmentOptions.Left;
            var columns=Rect(page.transform,"Browser column headings");Band(columns,206,44,0,.66f);
            var host=(page.transform.Find("Host column")??columns.Find("Host column")).GetComponent<TMP_Text>();host.transform.SetParent(columns,false);Text(host,32,true);Columns(host.rectTransform,0,.45f,28,-8,0);host.alignment=TextAlignmentOptions.Left;
            var players=(page.transform.Find("Players column")??columns.Find("Players column")).GetComponent<TMP_Text>();players.transform.SetParent(columns,false);players.text="CREW";Text(players,32,true);Columns(players.rectTransform,.5f,.66f,0,0,0);
            var action=Label(columns,"Action column","ACTION",32,true);Columns(action.rectTransform,.71f,.98f,0,0,0);
            var viewport=page.transform.Find("Lobby viewport").GetComponent<RectTransform>();
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=new Vector2(.66f,1);viewport.pivot=Vector2.up;viewport.offsetMin=new Vector2(-4,240);viewport.offsetMax=new Vector2(4,-252);
            var scroll=viewport.GetComponent<ScrollRect>();scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=64;
            var group=scroll.content.GetComponent<VerticalLayoutGroup>();group.spacing=16;group.padding=new RectOffset(4,4,8,8);group.childForceExpandHeight=false;
            var refresh=page.transform.Find("Refresh").GetComponent<Button>();var hostButton=page.transform.Find("Host Game").GetComponent<Button>();var back=page.transform.Find("Back").GetComponent<Button>();
            Style(refresh,42);Style(hostButton,42);Style(back,32);
            Bottom(refresh.GetComponent<RectTransform>(),0,.28f,104,88);Bottom(hostButton.GetComponent<RectTransform>(),.305f,.66f,104,88);
            var br=back.GetComponent<RectTransform>();br.anchorMin=br.anchorMax=br.pivot=Vector2.one;br.anchoredPosition=Vector2.zero;br.sizeDelta=new Vector2(220,60);
            var empty=Rect(page.transform,"Empty browser panel");
            empty.anchorMin=new Vector2(.06f,.44f);empty.anchorMax=new Vector2(.60f,.68f);empty.offsetMin=empty.offsetMax=Vector2.zero;
            if(empty.GetComponent<CanvasRenderer>()==null)empty.gameObject.AddComponent<CanvasRenderer>();
            var surface=empty.GetComponent<TerminalScreenGraphic>()??empty.gameObject.AddComponent<TerminalScreenGraphic>();surface.color=new Color32(22,44,56,245);surface.raycastTarget=false;Radius(surface,16);Rim(surface,.3f);
            var emptyTitle=Label(empty,"Empty browser title","No public games found.",44,true);emptyTitle.textWrappingMode=TextWrappingModes.Normal;
            emptyTitle.rectTransform.anchorMin=new Vector2(.04f,.54f);emptyTitle.rectTransform.anchorMax=new Vector2(.96f,.91f);emptyTitle.rectTransform.offsetMin=emptyTitle.rectTransform.offsetMax=Vector2.zero;
            var message=page.transform.Find("Browser state");if(message==null)message=empty.Find("Browser state");message.SetParent(empty,false);
            var mt=message.GetComponent<TMP_Text>();Text(mt,30,false);mt.textWrappingMode=TextWrappingModes.Normal;
            mt.rectTransform.anchorMin=new Vector2(.06f,.12f);mt.rectTransform.anchorMax=new Vector2(.94f,.51f);mt.rectTransform.offsetMin=mt.rectTransform.offsetMax=Vector2.zero;
            var marker=Rect(page.transform,"Join showcase anchor");Anchor(marker,new Vector2(.84f,.29f),Vector2.zero);
            var identity=Label(page.transform,"Your robot label","YOUR ROBOT",30,true);Anchor(identity.rectTransform,new Vector2(.84f,.23f),new Vector2(460,44));
            var name=Label(page.transform,"Join character name","Wheelie",48,true);Anchor(name.rectTransform,new Vector2(.84f,.18f),new Vector2(490,64));
            foreach(var button in page.GetComponentsInChildren<Button>(true))button.navigation=new Navigation{mode=Navigation.Mode.Automatic};
            page.GetComponent<DepotMenuPage>().FirstSelected=refresh;
            Record(page);PrefabUtility.SaveAsPrefabAsset(page,Folder+"JoinScreen.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(page);}
    }
    static void EditBindings()
    {
        var root=PrefabUtility.LoadPrefabContents(Folder+"DepotMenuUI.prefab");
        try
        {
            var menu=root.GetComponent<DepotMenuController>();var page=menu.JoinPage.transform;
            menu.JoinTitle=page.Find("Join title").GetComponent<TMP_Text>();menu.JoinCharacterName=page.Find("Join character name").GetComponent<TMP_Text>();
            menu.BrowserCount=page.Find("Public games count").GetComponent<TMP_Text>();menu.BrowserColumnHeadings=page.Find("Browser column headings").gameObject;
            menu.BrowserEmptyPanel=page.Find("Empty browser panel").gameObject;menu.BrowserEmptyTitle=menu.BrowserEmptyPanel.transform.Find("Empty browser title").GetComponent<TMP_Text>();
            menu.JoinShowcaseAnchor=page.Find("Join showcase anchor") as RectTransform;
            menu.JoinLogoPosition=Vector2.zero;menu.JoinLogoSize=new Vector2(180,96);menu.JoinShowcaseScale=1.95f;menu.JoinShowcaseDepth=16;
            menu.JoinShowcaseEulerOffset=new Vector3(0,8,0);menu.JoinRingScale=.65f;
            menu.JoinRingMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/UI/PartyLobby/PlayerRing.mat");
            menu.JoinCharacterScales=new float[menu.Characters.Count];
            for(int i=0;i<menu.Characters.Count;i++)menu.JoinCharacterScales[i]=menu.Characters[i].Id=="couch-guy"?.70f:menu.Characters[i].Id=="hover-delivery"?.75f:1f;
            Record(root);PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotMenuUI.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    static void Style(Button button,float size)
    {
        var feedback=button.GetComponent<DepotMenuButton>();Text(feedback.Label,size,true);
        var surface=button.transform.Find("Button face").GetComponent<TerminalScreenGraphic>();surface.color=Navy;Radius(surface,16);Rim(surface,.45f);
        var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(1.04f,1.04f,1.04f,1);colors.pressedColor=new Color(.83f,.83f,.83f,1);colors.disabledColor=new Color(.65f,.7f,.74f,1);colors.fadeDuration=.1f;button.colors=colors;
        if(feedback.FocusPointer!=null){var pointer=feedback.FocusPointer.GetComponent<TMP_Text>();pointer.color=Cream;pointer.fontSize=32;var pr=pointer.rectTransform;pr.anchorMin=pr.anchorMax=new Vector2(0,.5f);pr.pivot=new Vector2(0,.5f);pr.anchoredPosition=new Vector2(14,0);pr.sizeDelta=new Vector2(32,42);}
    }
    static void Rim(Graphic surface,float alpha)
    {
        Shadow shadow=null;foreach(var candidate in surface.GetComponents<Shadow>())if(candidate.GetType()==typeof(Shadow))shadow=candidate;
        if(shadow==null)shadow=surface.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,.025f,.04f,.35f);shadow.effectDistance=new Vector2(0,-3);
        var rim=surface.GetComponent<Outline>()??surface.gameObject.AddComponent<Outline>();rim.effectColor=new Color(.65f,.82f,.92f,alpha);rim.effectDistance=new Vector2(0,1);
    }
    static void Text(TMP_Text text,float size,bool heading){text.font=heading?Heading:Body;text.fontSize=size;text.color=Cream;text.raycastTarget=false;text.alignment=TextAlignmentOptions.Center;text.textWrappingMode=TextWrappingModes.NoWrap;text.enableAutoSizing=false;}
    static TMP_Text Label(Transform p,string name,string value,float size,bool heading){var r=Rect(p,name);var t=r.GetComponent<TMP_Text>()??r.gameObject.AddComponent<TextMeshProUGUI>();Text(t,size,heading);t.text=value;return t;}
    static RectTransform Rect(Transform p,string name){var r=p.Find(name) as RectTransform;if(r==null){r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);}return r;}
    static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=Vector2.up;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Band(RectTransform r,float y,float h,float left,float right){r.anchorMin=new Vector2(left,1);r.anchorMax=new Vector2(right,1);r.pivot=new Vector2(.5f,1);r.anchoredPosition=new Vector2(0,-y);r.sizeDelta=new Vector2(0,h);}
    static void Bottom(RectTransform r,float left,float right,float y,float h){r.anchorMin=new Vector2(left,0);r.anchorMax=new Vector2(right,0);r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(0,h);}
    static void Anchor(RectTransform r,Vector2 anchor,Vector2 size){r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=size;}
    static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    static void Columns(RectTransform r,float left,float right,float insetLeft,float insetRight,float vertical){r.anchorMin=new Vector2(left,0);r.anchorMax=new Vector2(right,1);r.offsetMin=new Vector2(insetLeft,vertical);r.offsetMax=new Vector2(insetRight,-vertical);}
    static void Radius(TerminalScreenGraphic g,float radius){var s=new SerializedObject(g);s.FindProperty("m_cornerRadius").floatValue=radius;s.ApplyModifiedPropertiesWithoutUndo();}
    static void Record(GameObject root){foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
}
