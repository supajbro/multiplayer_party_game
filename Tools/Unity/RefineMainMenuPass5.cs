using System;
using System.IO;
using System.Linq;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Explicit batch authoring of existing assets. Never executes on import or Play mode.
public static class RefineMainMenuPass5
{
    const string Folder = "Assets/_Project/Prefabs/UI/DepotMenu/";
    const string RingMaterial = "Assets/_Project/Art/UI/PartyLobby/HomePlayerRing.mat";
    static readonly Color Navy = new Color32(20,41,54,255);
    static readonly Color Cream = new Color32(255,243,216,255);

    static void Guard()
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))
            throw new Exception("Use the isolated batch copy; copy only reviewed assets back.");
    }
    public static void Author()
    {
        Guard();
        var home = PrefabUtility.LoadPrefabContents(Folder + "HomeScreen.prefab");
        try
        {
            // Retain the original saved decoration, but stop drawing its enclosing panel.
            var panel = home.transform.Find("Home terminal");
            if (panel != null) panel.gameObject.SetActive(false);
            var heading = home.transform.Find("Terminal heading").GetComponent<TMP_Text>();
            Place(heading.rectTransform,24,306,620,42);
            heading.fontSize = 26; heading.font = Heading(); heading.raycastTarget = false;
            var names = new[] { "Host Game", "Join Game", "Customise" };
            for (int i=0;i<names.Length;i++)
            {
                var t = home.transform.Find(names[i]);
                if (t == null) throw new Exception("Missing saved home action: " + names[i]);
                Place((RectTransform)t,24,380 + i*124,540,100);
                var button = t.GetComponent<Button>();
                var feedback = t.GetComponent<DepotMenuButton>();
                feedback.Label.fontSize = 48; feedback.Label.color = i == 0 ? Navy : Cream;
                var face = t.Find("Button face").GetComponent<TerminalScreenGraphic>();
                face.color = i == 0 ? new Color32(255,174,30,255) : new Color32(37,65,81,255);
                var settings = new SerializedObject(face); settings.FindProperty("m_cornerRadius").floatValue=16; settings.ApplyModifiedPropertiesWithoutUndo();
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = colors.selectedColor = new Color(1.04f,1.04f,1.04f,1);
                colors.pressedColor = new Color(.83f,.83f,.83f,1); colors.fadeDuration=.1f; button.colors=colors;
                var shadow = face.GetComponent<Shadow>();
                if (shadow == null) shadow = face.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0,.025f,.04f,.35f); shadow.effectDistance = new Vector2(0,-3);
                shadow.useGraphicAlpha = true;
                var rim=face.GetComponent<Outline>();
                if(rim==null)rim=face.gameObject.AddComponent<Outline>();
                rim.effectColor=new Color(.65f,.82f,.92f,.18f);rim.effectDistance=new Vector2(0,1);rim.useGraphicAlpha=true;
                var pointer = feedback.FocusPointer.GetComponent<TMP_Text>();
                if (pointer != null) { pointer.color=Cream; pointer.fontSize=38; }
                Record(t.gameObject);
            }
            var name = home.transform.Find("Selected character").GetComponent<TMP_Text>();
            Anchor(name.rectTransform,new Vector2(.7f,.228f),new Vector2(510,44));
            name.alignment = TextAlignmentOptions.Center; name.fontSize=36; name.raycastTarget=false;
            var marker = home.transform.Find("Player showcase anchor") as RectTransform;
            if (marker == null)
            {
                marker = new GameObject("Player showcase anchor",typeof(RectTransform)).GetComponent<RectTransform>();
                marker.SetParent(home.transform,false);
            }
            Anchor(marker,new Vector2(.7f,.265f),Vector2.zero);
            PrefabUtility.SaveAsPrefabAsset(home,Folder+"HomeScreen.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(home); }

        var root = PrefabUtility.LoadPrefabContents(Folder+"DepotMenuUI.prefab");
        try
        {
            var menu = root.GetComponent<DepotMenuController>();
            menu.HomeLogoPosition = new Vector2(24,0); menu.HomeLogoSize = new Vector2(408,216);
            menu.HomeShowcaseAnchor = menu.HomePage.transform.Find("Player showcase anchor") as RectTransform;
            if (menu.HomeShowcaseAnchor == null) throw new Exception("Missing saved showcase anchor");
            menu.HomeShowcaseScale=1.95f; menu.HomeShowcaseDepth=16;
            menu.HomeShowcaseEulerOffset=new Vector3(0,8,0); menu.HomeRingScale=.52f;
            menu.UseRichInputPrompts=true;
            menu.InputPrompts.fontSize=26; menu.InputPrompts.richText=true;
            Bottom(menu.InputPrompts.rectTransform,new Vector2(24,42),new Vector2(1100,44),new Vector2(0,0));
            menu.InputPrompts.text=string.Empty;
            menu.NavigateKeyLabel=Keycap(menu.InputPrompts.transform,"Navigate key",0,126,"\u2191 \u2193 \u2190 \u2192");
            Hint(menu.InputPrompts.transform,"Navigate label",140,112,"Navigate");
            menu.ConfirmKeyLabel=Keycap(menu.InputPrompts.transform,"Confirm key",268,78,"Enter");
            Hint(menu.InputPrompts.transform,"Confirm label",360,104,"Confirm");
            menu.BackKeyLabel=Keycap(menu.InputPrompts.transform,"Back key",478,68,"Esc");
            Hint(menu.InputPrompts.transform,"Back label",560,90,"Back");
            Bottom(menu.HintLabel.rectTransform,new Vector2(24,10),new Vector2(1120,38),new Vector2(0,0));
            menu.HintLabel.fontSize=26;
            Bottom(menu.ConnectionLabel.rectTransform,new Vector2(-8,20),new Vector2(650,38),new Vector2(1,0));
            menu.ConnectionLabel.fontSize=26;
            foreach (var t in new[]{menu.InputPrompts,menu.HintLabel,menu.ConnectionLabel}) t.raycastTarget=false;
            Record(root); PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotMenuUI.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var stage = PrefabUtility.LoadPrefabContents(Folder+"PartyLobbyStage.prefab");
        try
        {
            var view=stage.GetComponent<PartyLobbyStage>();
            view.SoloSelectionRing=view.SoloRing.transform.Find("Player ring");
            if (view.SoloSelectionRing == null) throw new Exception("Missing authored solo ring");
            view.SoloSelectionRing.localPosition=new Vector3(0,.12f,0);
            var ring=AssetDatabase.LoadAssetAtPath<Material>(RingMaterial);
            if (ring == null)
            {
                ring=new Material(view.SoloSelectionRing.GetComponent<Renderer>().sharedMaterial);
                ring.name="Home Player Ring"; AssetDatabase.CreateAsset(ring,RingMaterial);
            }
            ring.SetColor("_BaseColor",new Color(.16f,.60f,.70f,1));
            ring.SetColor("_Color",new Color(.16f,.60f,.70f,1));
            EditorUtility.SetDirty(ring);
            view.SoloSelectionRing.GetComponent<Renderer>().sharedMaterial=ring;
            PrefabUtility.SaveAsPrefabAsset(stage,Folder+"PartyLobbyStage.prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(stage); }
        AssetDatabase.SaveAssets();
        Debug.Log("PASS5_AUTHOR complete: existing HomeScreen, DepotMenuUI and solo showcase ring. Background unchanged.");
        EditorApplication.Exit(0);
    }
    static TMP_FontAsset Heading() => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
    static RectTransform SavedRect(Transform parent,string name,float x,float width)
    {
        var r=parent.Find(name) as RectTransform;
        if(r==null) { r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false); }
        if(r.GetComponent<CanvasRenderer>()==null)r.gameObject.AddComponent<CanvasRenderer>();
        r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.pivot=new Vector2(0,.5f);
        r.anchoredPosition=new Vector2(x,0);r.sizeDelta=new Vector2(width,38);return r;
    }
    static TMP_Text Keycap(Transform parent,string name,float x,float width,string text)
    {
        var r=SavedRect(parent,name,x,width);
        var border=r.GetComponent<TerminalScreenGraphic>();if(border==null)border=r.gameObject.AddComponent<TerminalScreenGraphic>();
        border.color=new Color(.7f,.82f,.86f,.8f);border.raycastTarget=false;Radius(border,7);
        var face=SavedRect(r,"Inset",2,width-4);face.sizeDelta=new Vector2(width-4,34);
        var surface=face.GetComponent<TerminalScreenGraphic>();if(surface==null)surface=face.gameObject.AddComponent<TerminalScreenGraphic>();
        surface.color=new Color32(20,41,54,240);surface.raycastTarget=false;Radius(surface,5);
        var label=Hint(r,"Key",0,width,text);label.alignment=TextAlignmentOptions.Center;return label;
    }
    static TMP_Text Hint(Transform parent,string name,float x,float width,string text)
    {
        var r=SavedRect(parent,name,x,width);var label=r.GetComponent<TMP_Text>();
        if(label==null)label=r.gameObject.AddComponent<TextMeshProUGUI>();
        label.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
        label.fontSize=26;label.text=text;label.color=Cream;label.raycastTarget=false;label.alignment=TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode=TextWrappingModes.NoWrap;return label;
    }
    static void Radius(TerminalScreenGraphic graphic,float radius)
    { var s=new SerializedObject(graphic);s.FindProperty("m_cornerRadius").floatValue=radius;s.ApplyModifiedPropertiesWithoutUndo(); }
    static void Place(RectTransform r,float x,float y,float w,float h)
    { r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1); r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(w,h); }
    static void Anchor(RectTransform r,Vector2 a,Vector2 size)
    { r.anchorMin=r.anchorMax=a; r.pivot=new Vector2(.5f,.5f); r.anchoredPosition=Vector2.zero; r.sizeDelta=size; }
    static void Bottom(RectTransform r,Vector2 position,Vector2 size,Vector2 anchor)
    { r.anchorMin=r.anchorMax=r.pivot=anchor; r.anchoredPosition=position; r.sizeDelta=size; }
    static void Record(GameObject root)
    {
        foreach(var component in root.GetComponentsInChildren<Component>(true))
            if(component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
    }
}
