using System;
using System.Linq;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit, non-interactive authoring of existing saved assets. No automatic callbacks.
public static class AuthorCrewLobbyConcept
{
    const string Folder = "Assets/_Project/Prefabs/UI/DepotMenu/";
    static readonly Color Cream = new Color32(255,243,216,255);
    static readonly Color Navy = new Color32(20,41,54,255);
    static TMP_FontAsset Heading => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
    static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
    public static void Author()
    {
        try
        {
            if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets")) throw new Exception("Isolated batch copy only");
            var crew = PrefabUtility.LoadPrefabContents(Folder+"CrewLobbyScreen.prefab");
            try
            {
                var view = crew.GetComponent<PartyLobbyView>();
                crew.transform.Find("Crew terminal").gameObject.SetActive(false);
                crew.transform.Find("Party subtitle").gameObject.SetActive(false);
                view.Title = Label(crew.transform,"Crew title","YOUR CREW",64,true);
                Top(view.Title.rectTransform,340,0,740,82); view.Title.alignment=TextAlignmentOptions.Left;
                var divider = Image(crew.transform,"Header divider",new Color(.84f,.91f,.93f,.8f));
                Top(divider.rectTransform,292,8,2,112);
                view.LogoPosition = Vector2.zero; view.LogoSize = new Vector2(250,133); view.PromptPosition = Vector2.zero;
                Top(view.Visibility.rectTransform,340,80,172,40); Text(view.Visibility,28,true); view.Visibility.alignment=TextAlignmentOptions.Left;
                var count=crew.transform.Find("Crew count").GetComponent<TMP_Text>();
                Top(count.rectTransform,520,80,500,40); Text(count,28,true); count.alignment=TextAlignmentOptions.Left;
                var footer=Image(crew.transform,"Crew action backing",new Color(0.025f,.095f,.145f,.83f));
                BottomStretch(footer.rectTransform,0,1,-54,258); footer.transform.SetAsFirstSibling();
                var rule=Image(footer.transform,"Top separator",new Color(.66f,.82f,.88f,.5f));
                rule.rectTransform.anchorMin=new Vector2(0,1);rule.rectTransform.anchorMax=Vector2.one;
                rule.rectTransform.pivot=Vector2.up;rule.rectTransform.anchoredPosition=Vector2.zero;rule.rectTransform.sizeDelta=new Vector2(0,1);
                var change=view.ChangeRobot;
                var invite=crew.transform.Find("Invite Friends").GetComponent<Button>();
                var start=crew.transform.Find("Start Game").GetComponent<Button>();
                var leave=crew.transform.Find("Leave Lobby").GetComponent<Button>();
                Style(change,42,false); Style(invite,42,false); Style(start,46,true); Style(leave,32,false);
                BottomStretch(change.GetComponent<RectTransform>(),0,.32f,56,80);
                BottomStretch(invite.GetComponent<RectTransform>(),.335f,.655f,56,80);
                BottomStretch(start.GetComponent<RectTransform>(),.67f,1,56,80);
                var lr=leave.GetComponent<RectTransform>();lr.anchorMin=lr.anchorMax=lr.pivot=Vector2.one;lr.anchoredPosition=Vector2.zero;lr.sizeDelta=new Vector2(278,64);
                var message=crew.transform.Find("Lobby message").GetComponent<TMP_Text>();
                Text(message,28,true);message.alignment=TextAlignmentOptions.Center;message.textWrappingMode=TextWrappingModes.Normal;
                BottomStretch(message.rectTransform,.66f,1,148,56);
                view.PrimaryAction=start;view.InviteAction=invite;view.LeaveAction=leave;view.ActionMessage=message;
                view.PrimarySurface=start.transform.Find("Button face").GetComponent<Graphic>();
                for(int i=0;i<view.Cards.Length;i++)
                {
                    var card=view.Cards[i];var r=(RectTransform)card.Root.transform;
                    r.anchorMin=new Vector2(.075f+i*.23f,0);r.anchorMax=new Vector2(.285f+i*.23f,1);
                    r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=Vector2.zero;
                    var member=(RectTransform)card.Occupied.transform;Stretch(member);
                    var border=card.LocalBorder.rectTransform;border.SetParent(member,false);
                    HeightBand(border,.84f,0,94,.02f,.98f);border.SetAsFirstSibling();
                    var backing=r.Find("Card backing") as RectTransform;
                    if(backing==null)backing=member.Find("Card backing") as RectTransform;
                    backing.SetParent(member,false);HeightBand(backing,.84f,3,88,.03f,.97f);backing.SetSiblingIndex(1);
                    backing.GetComponent<Graphic>().color=new Color32(22,44,56,240);
                    HeightBand(card.Name.rectTransform,.84f,6,48,.08f,.92f);Text(card.Name,36,true);
                    card.Name.richText=false;card.Name.textWrappingMode=TextWrappingModes.NoWrap;card.Name.overflowMode=TextOverflowModes.Ellipsis;
                    HeightBand(card.Role.rectTransform,.84f,56,32,.08f,.92f);Text(card.Role,24,false);card.Role.color=new Color32(180,202,211,255);
                    HeightBand(card.Robot.rectTransform,.30f,0,44,.02f,.98f);Text(card.Robot,32,true);
                    HeightBand(card.Status.rectTransform,.253f,0,40,0,1);Text(card.Status,30,true);card.Status.rectTransform.anchoredPosition+=new Vector2(12,0);
                    var mark=Rect(member,"Ready check");HeightBand(mark,.253f,4,30,.5f,.5f);mark.anchoredPosition=new Vector2(-50,-4);mark.sizeDelta=new Vector2(30,30);
                    if(mark.GetComponent<CanvasRenderer>()==null)mark.gameObject.AddComponent<CanvasRenderer>();
                    card.ReadyMark=mark.GetComponent<SelectionCheckGraphic>()??mark.gameObject.AddComponent<SelectionCheckGraphic>();card.ReadyMark.raycastTarget=false;
                    var preview=Rect(r,"Character preview bounds");preview.anchorMin=new Vector2(.02f,.34f);preview.anchorMax=new Vector2(.98f,.71f);
                    preview.offsetMin=preview.offsetMax=Vector2.zero;card.PreviewBounds=preview;
                    var empty=Label(r,"Open slot","Open slot",30,true);HeightBand(empty.rectTransform,.30f,0,44,0,1);empty.color=new Color32(180,202,211,255);card.EmptyLabel=empty.gameObject;
                    Style(card.Invite,30,false);var ir=card.Invite.GetComponent<RectTransform>();
                    ir.anchorMin=new Vector2(.03f,.54f);ir.anchorMax=new Vector2(.97f,.54f);ir.pivot=new Vector2(.5f,.5f);ir.anchoredPosition=Vector2.zero;ir.sizeDelta=new Vector2(0,80);
                    card.Invite.gameObject.SetActive(false);card.EmptyLabel.SetActive(false);
                }
                crew.GetComponent<DepotMenuPage>().FirstSelected=start;
                Record(crew);PrefabUtility.SaveAsPrefabAsset(crew,Folder+"CrewLobbyScreen.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(crew); }
            BakeStage();
            var root=PrefabUtility.LoadPrefabContents(Folder+"DepotMenuUI.prefab");
            try
            {
                var m=root.GetComponent<DepotMenuController>();m.LobbyPage.FirstSelected=m.StartButton;
                // Automatic geometric navigation skips disabled/full/hidden actions across roster changes.
                foreach(var button in m.LobbyPage.GetComponentsInChildren<Button>(true))button.navigation=new Navigation{mode=Navigation.Mode.Automatic};
                Record(root);PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotMenuUI.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void BakeStage()
    {
        var go=PrefabUtility.LoadPrefabContents(Folder+"PartyLobbyStage.prefab");
        try
        {
            var stage=go.GetComponent<PartyLobbyStage>();
            // Existing saved variants were normalized to 2.7 world units by the original author.
            // Conservative envelope is validated against live renderer bounds in Play mode,
            // including all variants and sampled idle poses, by ReviewCrewLobbyConcept.
            foreach(var slot in stage.Slots)
                slot.PreviewEnvelope=new Bounds(new Vector3(0,1.42f,0),new Vector3(2.9f,3.1f,1.2f));
            Record(go);PrefabUtility.SaveAsPrefabAsset(go,Folder+"PartyLobbyStage.prefab");
        }
        finally{PrefabUtility.UnloadPrefabContents(go);}
    }
    static void IncludeBounds(Bounds b,Transform root,ref Bounds result,ref bool first)
    {
        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
        {var p=root.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z)));if(first){result=new Bounds(p,Vector3.zero);first=false;}else result.Encapsulate(p);}
    }
    static void Style(Button b,float size,bool primary)
    {
        var feedback=b.GetComponent<DepotMenuButton>();Text(feedback.Label,size,true);feedback.Label.color=primary?Navy:Cream;
        var face=b.transform.Find("Button face").GetComponent<TerminalScreenGraphic>();face.color=primary?new Color32(255,174,30,255):new Color32(37,65,81,255);
        var settings=new SerializedObject(face);settings.FindProperty("m_cornerRadius").floatValue=16;settings.ApplyModifiedPropertiesWithoutUndo();
        var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(1.04f,1.04f,1.04f,1);colors.pressedColor=new Color(.83f,.83f,.83f,1);colors.disabledColor=new Color(.65f,.7f,.74f,1);colors.fadeDuration=.1f;b.colors=colors;
        var outline=face.GetComponent<Outline>()??face.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.65f,.82f,.92f,.45f);outline.effectDistance=new Vector2(0,1);
        var shadow=face.GetComponent<Shadow>()??face.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,.025f,.04f,.35f);shadow.effectDistance=new Vector2(0,-3);
        if(feedback.FocusPointer!=null){var p=feedback.FocusPointer.GetComponent<TMP_Text>();p.fontSize=32;p.color=Cream;var r=p.rectTransform;r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.pivot=new Vector2(0,.5f);r.anchoredPosition=new Vector2(14,0);r.sizeDelta=new Vector2(32,42);}
    }
    static void Text(TMP_Text t,float size,bool heading){t.font=heading?Heading:Body;t.fontSize=size;t.color=Cream;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;}
    static TMP_Text Label(Transform p,string name,string text,float size,bool heading){var r=Rect(p,name);var t=r.GetComponent<TMP_Text>()??r.gameObject.AddComponent<TextMeshProUGUI>();Text(t,size,heading);t.text=text;return t;}
    static Image Image(Transform p,string name,Color color){var r=Rect(p,name);var g=r.GetComponent<Image>()??r.gameObject.AddComponent<Image>();g.color=color;g.raycastTarget=false;return g;}
    static RectTransform Rect(Transform p,string name){var r=p.Find(name) as RectTransform;if(r==null){r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);}return r;}
    static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=Vector2.up;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Band(RectTransform r,float y,float h,float left,float right){r.anchorMin=new Vector2(left,1);r.anchorMax=new Vector2(right,1);r.pivot=new Vector2(.5f,1);r.anchoredPosition=new Vector2(0,-y);r.sizeDelta=new Vector2(0,h);}
    static void HeightBand(RectTransform r,float height,float offset,float h,float left,float right){r.anchorMin=new Vector2(left,height);r.anchorMax=new Vector2(right,height);r.pivot=new Vector2(.5f,1);r.anchoredPosition=new Vector2(0,-offset);r.sizeDelta=new Vector2(0,h);}
    static void BottomStretch(RectTransform r,float left,float right,float y,float h){r.anchorMin=new Vector2(left,0);r.anchorMax=new Vector2(right,0);r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(0,h);}
    static void Record(GameObject root){foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
}


