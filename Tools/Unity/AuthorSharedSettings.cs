using System;
using System.IO;
using System.Linq;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit isolated batch authoring only. Saved assets are editable without this tool.
public static class AuthorSharedSettings
{
    public const string PrefabPath="Assets/_Project/Prefabs/UI/Settings/SharedSettingsMenu.prefab";
    static Color Navy=new Color32(20,41,54,255), Slate=new Color32(37,65,81,255), Cream=new Color32(255,243,216,255), Cyan=new Color32(89,220,255,255), Amber=new Color32(255,191,71,255);
    static TMP_FontAsset Heading,Body;
    static GameObject ButtonPrefab;
    static SharedSettingsMenuView View;
    static string[][] Names={new[]{"Reticle","Hit markers","Interaction prompts"},new[]{"Display mode","Resolution","Graphics quality","VSync","Frame limit"},new[]{"Master volume","Music volume","UI volume","Mute when unfocused"},new[]{"Mouse sensitivity","Invert Y axis","Reverse hotbar scroll"},new[]{"Reduced motion","Reticle size","Settings text size"}};
    static SettingKey[][] Keys={new[]{SettingKey.Reticle,SettingKey.HitMarkers,SettingKey.InteractionPrompts},new[]{SettingKey.DisplayMode,SettingKey.Resolution,SettingKey.Quality,SettingKey.VSync,SettingKey.FrameLimit},new[]{SettingKey.MasterVolume,SettingKey.MusicVolume,SettingKey.UiVolume,SettingKey.MuteUnfocused},new[]{SettingKey.MouseSensitivity,SettingKey.InvertY,SettingKey.ReverseScroll},new[]{SettingKey.ReducedMotion,SettingKey.ReticleScale,SettingKey.SettingsTextScale}};
    static string[][] Hints={new[]{"Show the weapon aiming reticle.","Show hit and elimination feedback on the reticle.","Show nearby interaction prompts. Interactions still work when hidden."},new[]{"Windowed, borderless or exclusive fullscreen. Apply to preview with a timed revert.","Choose from resolutions supported by this display. Apply to preview.","Use the project's saved graphics quality presets.","Synchronize rendering with the display refresh rate. Overrides the frame cap.","Limit rendered frames per second when VSync is off."},new[]{"Overall volume, including music, UI and gameplay effects.","Main-menu, neighbourhood and Rogue Car music volume.","Menu clicks, interaction sounds and delivery-result feedback.","Silence audio while the application is not focused."},new[]{"Scale mouse look in both on-foot and vehicle cameras.","Reverse vertical camera look for mouse and controller.","Reverse the mouse-wheel direction for cycling hotbar slots."},new[]{"Reduce menu movement and interaction/reticle animation.","Adjust reticle geometry without moving the aiming point.","Enlarge text in settings rows and values. Other screens keep their authored sizes."}};
        public static void Run()
    {
        Guard();Directory.CreateDirectory("Assets/_Project/Prefabs/UI/Settings");AssetDatabase.Refresh();
        Heading=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
        Body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
        ButtonPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/DepotMenu/DepotActionButton.prefab");
        var root=new GameObject("Shared Settings Menu",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.SetActive(false);
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
        Stretch((RectTransform)root.transform);canvas.overrideSorting=true;
        var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        View=root.AddComponent<SharedSettingsMenuView>();
        var dim=Rect("Background dim",root.transform,0,0,0,0);Stretch(dim);var dimImage=dim.gameObject.AddComponent<Image>();dimImage.color=new Color(0,.02f,.035f,.6f);
        var panel=Rect("Settings panel",root.transform,0,0,1728,928);panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);panel.pivot=new Vector2(.5f,.5f);
        Surface(panel,Navy,28);View.PanelOpacity=panel.gameObject.AddComponent<CanvasGroup>();
        var main=Rect("Main controls",panel,0,0,0,0);Stretch(main);View.MainControls=main.gameObject.AddComponent<CanvasGroup>();
        Text(main,"Title","SETTINGS",64,36,1400,100,70,true);
        Line(main,"Tab divider",496,156,2,590);Line(main,"Content divider",536,228,1136,2);Line(main,"Footer divider",56,780,1616,2);
        View.SectionTitle=Text(main,"Section heading","GAMEPLAY",536,152,760,72,52,true);
        View.DescriptionLabel=Text(main,"Setting description","",536,714,1136,60,26,false);
        View.DescriptionLabel.color=new Color32(180,202,211,255);View.DescriptionLabel.enableWordWrapping=true;
        View.Tabs=new SharedSettingsMenuView.Tab[5];
        string[] tabs={"Gameplay","Video","Audio","Controls","Accessibility"};
        for(int i=0;i<5;i++)
        {
            var tab=View.Tabs[i]=new SharedSettingsMenuView.Tab{Title=tabs[i]};
            tab.Button=Button(main,tabs[i],56,176+i*112,408,88,false,40);
            var feedback=tab.Button.GetComponent<DepotMenuButton>();
            tab.SelectedSurface=tab.Button.transform.Find("Button face").GetComponent<Graphic>();
            // Selected category stays visible when focus moves into a setting row.
            tab.SelectedMark=Rect("Selected tab marker",tab.Button.transform,0,0,0,0).gameObject;
            var markerRect=(RectTransform)tab.SelectedMark.transform;Stretch(markerRect);markerRect.SetAsFirstSibling();Surface(markerRect,Cyan,20).raycastTarget=false;
            feedback.FocusPointer.SetActive(false); // Focus border remains separate from active-tab marker.
            tab.Page=Rect(tabs[i]+" settings",main,536,256,1136,452).gameObject;
            tab.Rows=new SettingsRow[Keys[i].Length];
            for(int j=0;j<Keys[i].Length;j++)tab.Rows[j]=Row(tab.Page.transform,Keys[i][j],Names[i][j],Hints[i][j],j*90);
            tab.Page.SetActive(i==0);
        }
        View.BackButton=Button(main,"Back",56,824,280,80,false,40);
        View.ResetButton=Button(main,"Reset Tab",1056,824,280,80,false,38);
        View.ApplyButton=Button(main,"Apply Changes",1360,824,312,80,true,38);
        View.TestAudioButton=Button(main,"Test Audio",1408,156,264,64,false,32);View.TestAudioButton.gameObject.SetActive(false);
        View.StatusLabel=Text(main,"Save status","",368,834,640,64,28,false);
        for(int i=0;i<5;i++)View.Tabs[i].Button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=i>0?View.Tabs[i-1].Button:View.BackButton,selectOnDown=i<4?View.Tabs[i+1].Button:View.BackButton};
        View.BackButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=View.Tabs[4].Button,selectOnRight=View.ResetButton,selectOnLeft=View.ApplyButton};
        View.ResetButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=View.Tabs[4].Button,selectOnLeft=View.BackButton,selectOnRight=View.ApplyButton};
        View.ApplyButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=View.Tabs[4].Button,selectOnLeft=View.ResetButton,selectOnRight=View.BackButton};
        Confirmation(panel);
        var events=new GameObject("Settings Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(root.transform,false);
        View.MenuEvents=events.GetComponent<EventSystem>();View.MenuEvents.firstSelectedGameObject=View.Tabs[0].Button.gameObject;
        var module=events.GetComponent<InputSystemUIInputModule>();module.AssignDefaultActions();module.deselectOnBackgroundClick=false;
        foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
        PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);Object.DestroyImmediate(root);BindEntryPoints();AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
    static SettingsRow Row(Transform parent,SettingKey key,string name,string hint,float y)
    {
        var rect=Rect(name,parent,0,y,1136,80);var row=rect.gameObject.AddComponent<SettingsRow>();row.Key=key;row.Description=hint;
        var focus=Rect("Focus border",rect,-8,-4,1152,88);row.FocusBorder=Surface(focus,Cyan,12);row.FocusBorder.raycastTarget=false;row.FocusBorder.enabled=false;
        var backing=Rect("Row backing",rect,-6,-2,1148,84);Surface(backing,Navy,10).raycastTarget=false;
        row.Label=Text(rect,"Setting label",name,0,0,520,80,36,false);
        bool slider=key==SettingKey.MasterVolume||key==SettingKey.MusicVolume||key==SettingKey.UiVolume||key==SettingKey.MouseSensitivity||key==SettingKey.ControllerSensitivity||key==SettingKey.ReticleScale||key==SettingKey.SettingsTextScale;
        bool selector=key==SettingKey.DisplayMode||key==SettingKey.Resolution||key==SettingKey.Quality||key==SettingKey.FrameLimit;
        if(slider)
        {
            var s=Rect("Slider",rect,560,8,432,64);row.Slider=s.gameObject.AddComponent<Slider>();row.Slider.minValue=0;row.Slider.maxValue=1;
            if(key==SettingKey.MouseSensitivity||key==SettingKey.ControllerSensitivity){row.Slider.minValue=.25f;row.Slider.maxValue=3;}
            if(key==SettingKey.ReticleScale){row.Slider.minValue=.75f;row.Slider.maxValue=1.5f;}
            if(key==SettingKey.SettingsTextScale){row.Slider.minValue=1;row.Slider.maxValue=1.2f;}
            var track=Rect("Track",s,0,20,432,24);Surface(track,Slate,12).raycastTarget=true;
            var fillArea=Rect("Fill area",s,16,20,400,24);var fill=Rect("Fill",fillArea,0,0,0,0);Stretch(fill);Surface(fill,Cyan,12).raycastTarget=false;
            var handleArea=Rect("Handle area",s,16,13,400,38);var handle=Rect("Handle",handleArea,0,0,38,0);handle.anchorMin=handle.anchorMax=new Vector2(.5f,.5f);handle.pivot=new Vector2(.5f,.5f);
            var handleGraphic=Surface(handle,Cream,19);row.Slider.fillRect=fill;row.Slider.handleRect=handle;row.Slider.targetGraphic=handleGraphic;row.Slider.direction=Slider.Direction.LeftToRight;
            var value=Rect("Value backing",rect,1016,8,120,64);Surface(value,Slate,12).raycastTarget=false;
            row.ValueLabel=Text(value,"Value","100%",0,0,120,64,32,true,TextAlignmentOptions.Center);
        }
        else if(selector)
        {
            var selectorRect=Rect("Selector",rect,560,8,576,64);Surface(selectorRect,Slate,12).raycastTarget=false;
            row.Decrease=Button(selectorRect,"<",0,0,64,64,false,34);row.Increase=Button(selectorRect,">",512,0,64,64,false,34);
            row.ValueLabel=Text(selectorRect,"Selected value","",72,0,432,64,32,true,TextAlignmentOptions.Center);
        }
        else
        {
            row.Increase=Button(rect,"Toggle",560,8,240,64,false,32);
            row.ValueLabel=row.Increase.GetComponent<DepotMenuButton>().Label;
            var labelRect=row.ValueLabel.rectTransform;labelRect.offsetMin=new Vector2(64,0);labelRect.offsetMax=new Vector2(-12,0);
            var box=Rect("Toggle box",row.Increase.transform,22,18,28,28);Surface(box,new Color32(180,202,211,255),6).raycastTarget=false;
            Surface(Rect("Inset",box,2,2,24,24),Navy,4).raycastTarget=false;
            var mark=Rect("Checked",box,0,0,28,28);row.CheckMark=mark.gameObject;Stroke(mark,8.5f,17.5f,10,-45);Stroke(mark,17,14,18,45);
        }
        return row;
    }
    static void Confirmation(Transform parent)
    {
        var root=Rect("Confirmation overlay",parent,0,0,0,0);Stretch(root);View.Confirmation=root.gameObject;
        var shade=root.gameObject.AddComponent<Image>();shade.color=new Color(0,0,0,.7f);
        var panel=Rect("Confirmation panel",root,0,0,1000,392);panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);panel.pivot=new Vector2(.5f,.5f);Surface(panel,Navy,24);
        View.ConfirmationTitle=Text(panel,"Modal heading","UNSAVED CHANGES",48,28,904,72,48,true);
        View.ConfirmationDescription=Text(panel,"Modal explanation","Apply your changes before leaving?",48,116,904,108,34,false);View.ConfirmationDescription.enableWordWrapping=true;
        View.ConfirmPrimary=Button(panel,"Apply",48,280,280,80,true,36);View.ConfirmSecondary=Button(panel,"Discard",360,280,280,80,false,36);View.ConfirmCancel=Button(panel,"Cancel",672,280,280,80,false,36);
        View.ConfirmPrimaryLabel=View.ConfirmPrimary.GetComponent<DepotMenuButton>().Label;View.ConfirmSecondaryLabel=View.ConfirmSecondary.GetComponent<DepotMenuButton>().Label;View.ConfirmCancelLabel=View.ConfirmCancel.GetComponent<DepotMenuButton>().Label;
        root.gameObject.SetActive(false);
    }
    static void BindEntryPoints()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<SharedSettingsMenuView>(PrefabPath);
        var pause=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/UI/PauseMenu.prefab");pause.GetComponent<PauseMenuPresentation>().SettingsPrefab=prefab;
        PrefabUtility.SaveAsPrefabAsset(pause,"Assets/_Project/Prefabs/UI/PauseMenu.prefab");PrefabUtility.UnloadPrefabContents(pause);
        var menu=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab");menu.GetComponent<DepotMenuController>().SharedSettingsPrefab=prefab;
        PrefabUtility.SaveAsPrefabAsset(menu,"Assets/_Project/Prefabs/UI/DepotMenu/DepotMenuUI.prefab");PrefabUtility.UnloadPrefabContents(menu);
    }
    static Button Button(Transform parent,string label,float x,float y,float w,float h,bool primary,float size)
    {
        var go=(GameObject)PrefabUtility.InstantiatePrefab(ButtonPrefab);PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);go.transform.SetParent(parent,false);go.name=label;
        Place((RectTransform)go.transform,x,y,w,h);
        var feedback=go.GetComponent<DepotMenuButton>();feedback.Label.text=label;feedback.Label.fontSize=size;feedback.Label.color=primary?Navy:Cream;
        Stretch(feedback.Label.rectTransform);feedback.Label.rectTransform.offsetMin=new Vector2(28,0);feedback.Label.rectTransform.offsetMax=new Vector2(-28,0);
        go.transform.Find("Button face").GetComponent<Graphic>().color=primary?Amber:Slate;
        var pointer=(RectTransform)feedback.FocusPointer.transform;pointer.anchorMin=pointer.anchorMax=new Vector2(0,.5f);pointer.pivot=new Vector2(0,.5f);pointer.anchoredPosition=new Vector2(10,0);pointer.sizeDelta=new Vector2(24,48);feedback.FocusPointer.GetComponent<TMP_Text>().alignment=TextAlignmentOptions.Center;
        var button=go.GetComponent<Button>();button.transition=Selectable.Transition.None;button.onClick=new Button.ButtonClickedEvent();return button;
    }
    static TMP_Text Text(Transform parent,string name,string content,float x,float y,float w,float h,float size,bool heading,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
    {
        var rect=Rect(name,parent,x,y,w,h);var text=rect.gameObject.AddComponent<TextMeshProUGUI>();text.font=heading?Heading:Body;text.text=content;text.fontSize=size;text.color=Cream;text.alignment=align;text.raycastTarget=false;text.enableWordWrapping=false;return text;
    }
    static void Stroke(Transform parent,float x,float y,float width,float angle){var r=Rect("Check stroke",parent,x,y,width,4);r.pivot=new Vector2(.5f,.5f);r.localRotation=Quaternion.Euler(0,0,angle);Surface(r,Cyan,2).raycastTarget=false;}
    static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);Place(r,x,y,w,h);return r;}
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    static TerminalScreenGraphic Surface(RectTransform r,Color color,float radius){r.gameObject.AddComponent<CanvasRenderer>();var graphic=r.gameObject.AddComponent<TerminalScreenGraphic>();graphic.color=color;var s=new SerializedObject(graphic);s.FindProperty("m_cornerRadius").floatValue=radius;s.ApplyModifiedPropertiesWithoutUndo();return graphic;}
    static void Line(Transform parent,string name,float x,float y,float w,float h){Surface(Rect(name,parent,x,y,w,h),new Color32(75,110,126,255),0).raycastTarget=false;}
    public static void Guard(){if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Isolated authoring project only");}
}
