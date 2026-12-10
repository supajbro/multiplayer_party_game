using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// Explicit isolated batch authoring. Saved assets remain editable; no automatic callbacks.
public static class AuthorCharacterSelection
{
    const string Folder="Assets/_Project/Prefabs/UI/DepotMenu/", Art="Assets/_Project/Art/UI/CharacterSelection/";
    static readonly Color Cream=new Color32(255,243,216,255), Navy=new Color32(37,65,81,255);
    static TMP_FontAsset Heading=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
    static TMP_FontAsset Body=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");
    public static void Author()
    {
        try
        {
            if(!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets"))throw new Exception("Isolated batch copy only.");
            CapturePortraits();
            var page=PrefabUtility.LoadPrefabContents(Folder+"CustomiseScreen.prefab");
            try
            {
                var view=page.GetComponent<CharacterSelectionView>()??page.AddComponent<CharacterSelectionView>();
                var panel=page.transform.Find("Character terminal")??page.transform.Find("Character card");if(panel!=null)panel.gameObject.SetActive(false);
                view.Title=Label(page.transform,"Customise title","CUSTOMISE",72,true);Top(view.Title.rectTransform,282,0,900,80);
                var subtitle=Label(page.transform,"Customise subtitle","Choose your robot for the next shift.",28,true);Top(subtitle.rectTransform,282,80,1100,44);
                var divider=Rect(page.transform,"Header divider");var image=divider.GetComponent<Image>()??divider.gameObject.AddComponent<Image>();image.color=new Color(.84f,.91f,.93f,.8f);image.raycastTarget=false;Top(divider,248,0,2,116);
                var heading=page.transform.Find("Character heading").GetComponent<TMP_Text>();Text(heading,30,false);Top(heading.rectTransform,24,138,720,44);
                var name=page.transform.Find("Character name").GetComponent<TMP_Text>();Text(name,82,true);Top(name.rectTransform,24,180,760,100);
                var description=page.transform.Find("Character description").GetComponent<TMP_Text>();Text(description,32,false);description.textWrappingMode=TextWrappingModes.Normal;Top(description.rectTransform,24,270,760,104);
                var index=page.transform.Find("Character index").GetComponent<TMP_Text>();Text(index,36,true);HeightBand(index.rectTransform,.31f,44,.015f,.455f);
                var autosave=page.transform.Find("Autosave message").GetComponent<TMP_Text>();Text(autosave,30,false);HeightBand(autosave.rectTransform,.253f,44,.015f,.455f);
                var buttons=page.GetComponentsInChildren<Button>(true);
                var done=buttons.First(b=>b.GetComponent<DepotMenuButton>().Label.text=="Done");
                var previous=buttons.First(b=>b.GetComponent<DepotMenuButton>().Hint.Contains("previous"));
                var next=buttons.First(b=>b.GetComponent<DepotMenuButton>().Hint.Contains("next"));
                Style(done,52,true);Bottom(done.GetComponent<RectTransform>(),.015f,.455f,88,96);
                Style(previous,36,false);previous.GetComponent<DepotMenuButton>().Label.text="< Previous";Bottom(previous.GetComponent<RectTransform>(),.56f,.73f,98,76);
                Style(next,36,false);next.GetComponent<DepotMenuButton>().Label.text="Next >";Bottom(next.GetComponent<RectTransform>(),.755f,.925f,98,76);
                var back=Action(page.transform,"Customise Back","Back");Style(back,32,false);var br=back.GetComponent<RectTransform>();br.anchorMin=br.anchorMax=br.pivot=Vector2.one;br.anchoredPosition=Vector2.zero;br.sizeDelta=new Vector2(220,64);view.BackButton=back;
                var roster=Rect(page.transform,"Robot portrait choices");roster.anchorMin=new Vector2(.015f,.34f);roster.anchorMax=new Vector2(.455f,.60f);roster.offsetMin=roster.offsetMax=Vector2.zero;
                var catalog=AssetDatabase.LoadAssetAtPath<CouchGuys.Player.PlayerCharacterCatalog>("Assets/_Project/Resources/PlayerCharacters.asset");
                view.Choices=new CharacterSelectionView.Choice[catalog.Count];
                for(int i=0;i<catalog.Count;i++)
                {
                    var button=Action(roster,"Choose "+catalog[i].DisplayName,catalog[i].DisplayName);Style(button,32,false);
                    var r=button.GetComponent<RectTransform>();r.anchorMin=new Vector2(i/3f,0);r.anchorMax=new Vector2((i+1)/3f,1);r.offsetMin=new Vector2(i==0?0:12,0);r.offsetMax=new Vector2(i==2?0:-12,0);
                    var feedback=button.GetComponent<DepotMenuButton>();feedback.Hint="Choose "+catalog[i].DisplayName+". Changes save automatically.";
                    feedback.FocusBorder.color=Cream;feedback.FocusBorder.rectTransform.sizeDelta=new Vector2(8,8);
                    feedback.FocusPointer=null;
                    var pointer=button.transform.Find("Focus pointer");if(pointer!=null)pointer.gameObject.SetActive(false);
                    var face=button.transform.Find("Button face").GetComponent<RectTransform>();face.offsetMin=new Vector2(4,4);face.offsetMax=new Vector2(-4,-4);
                    var chosen=Rect(button.transform,"Saved selection border");Stretch(chosen);chosen.SetSiblingIndex(1);EnsureCanvas(chosen);
                    var border=chosen.GetComponent<TerminalScreenGraphic>()??chosen.gameObject.AddComponent<TerminalScreenGraphic>();border.color=new Color32(89,220,255,255);border.raycastTarget=false;Radius(border,18);
                    var portrait=Rect(button.transform,"Robot portrait");portrait.anchorMin=new Vector2(.07f,.26f);portrait.anchorMax=new Vector2(.93f,.91f);portrait.offsetMin=portrait.offsetMax=Vector2.zero;
                    var art=portrait.GetComponent<Image>()??portrait.gameObject.AddComponent<Image>();art.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Art+catalog[i].Id+"-Portrait.png");art.preserveAspect=true;art.raycastTarget=false;
                    var label=feedback.Label.rectTransform;label.anchorMin=new Vector2(.035f,.04f);label.anchorMax=new Vector2(.965f,.25f);label.offsetMin=label.offsetMax=Vector2.zero;feedback.Label.alignment=TextAlignmentOptions.Center;
                    var mark=feedback.ChosenMark;var old=mark.GetComponent<TMP_Text>();if(old!=null)Object.DestroyImmediate(old);EnsureCanvas(mark.transform as RectTransform);
                    var check=mark.GetComponent<SelectionCheckGraphic>()??mark.AddComponent<SelectionCheckGraphic>();check.color=new Color32(89,220,255,255);check.raycastTarget=false;
                    var mr=mark.GetComponent<RectTransform>();mr.anchorMin=mr.anchorMax=mr.pivot=Vector2.up;mr.anchoredPosition=new Vector2(14,-14);mr.sizeDelta=new Vector2(30,30);mark.transform.SetAsLastSibling();
                    view.Choices[i]=new CharacterSelectionView.Choice{CharacterId=catalog[i].Id,Button=button,Portrait=art,Name=feedback.Label,SelectedBorder=border};
                }
                view.PreviewAnchor=Rect(page.transform,"Character preview anchor");Anchor(view.PreviewAnchor,new Vector2(.76f,.26f),Vector2.zero);
                view.PreviewRegion=Rect(page.transform,"Character preview region");view.PreviewRegion.anchorMin=new Vector2(.53f,.23f);view.PreviewRegion.anchorMax=new Vector2(.97f,.88f);view.PreviewRegion.offsetMin=view.PreviewRegion.offsetMax=Vector2.zero;
                view.PreviewScale=2f;view.CharacterScales=new[]{.86f,1f,.9f};view.RingMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/UI/PartyLobby/PlayerRing.mat");
                view.Present(catalog);page.GetComponent<DepotMenuPage>().FirstSelected=done;
                foreach(var b in page.GetComponentsInChildren<Button>(true))b.navigation=new Navigation{mode=Navigation.Mode.Automatic};
                Record(page);PrefabUtility.SaveAsPrefabAsset(page,Folder+"CustomiseScreen.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(page);}
            var root=PrefabUtility.LoadPrefabContents(Folder+"DepotMenuUI.prefab");
            try{var menu=root.GetComponent<DepotMenuController>();menu.SelectionView=menu.CustomisePage.GetComponent<CharacterSelectionView>();menu.CustomisePage.FirstSelected=menu.CustomiseDone;Record(root);PrefabUtility.SaveAsPrefabAsset(root,Folder+"DepotMenuUI.prefab");}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--character-capture-after-author")>=0)ReviewCharacterSelection.Run();else EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void CapturePortraits()
    {
        Directory.CreateDirectory(Art);AssetDatabase.Refresh();
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");var menu=Object.FindFirstObjectByType<DepotMenuController>();
        var camera=menu.MenuCamera;var oldMask=camera.cullingMask;var oldFlags=camera.clearFlags;var oldBackground=camera.backgroundColor;
        var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;bool oldOrtho=camera.orthographic;float oldSize=camera.orthographicSize;
        try
        {
            for(int i=0;i<menu.Characters.Count;i++)
            {
                string path=Art+menu.Characters[i].Id+"-Portrait.png";if(File.Exists(path)&&Array.IndexOf(Environment.GetCommandLineArgs(),"--refresh-character-portraits")<0)continue;
                var original=menu.CrewStage.SoloRobots[i];var robot=Object.Instantiate(original);robot.transform.SetParent(null);robot.transform.SetPositionAndRotation(original.transform.localPosition,original.transform.localRotation);robot.transform.localScale=original.transform.localScale;robot.SetActive(true);
                foreach(var t in robot.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                foreach(var a in robot.GetComponentsInChildren<Animator>()){a.Rebind();a.Update(0);}
                // Explicitly initialize the saved CRT presentation for this authoring-only still.
                foreach(var display in robot.GetComponentsInChildren<CouchGuys.Player.RobotFaceDisplay>(true))
                {
                    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    typeof(CouchGuys.Player.RobotFaceDisplay).GetMethod("Awake",flags).Invoke(display,null);
                    typeof(CouchGuys.Player.RobotFaceDisplay).GetMethod("OnEnable",flags).Invoke(display,null);
                    display.SetExpression(CouchGuys.Player.RobotFaceExpression.Happy);
                    typeof(CouchGuys.Player.RobotFaceDisplay).GetMethod("LateUpdate",flags).Invoke(display,null);
                }
                var renderers=robot.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                var visor=renderers.FirstOrDefault(r=>r.name=="FaceDisplay"||r.name=="DeliveryFace");
                var head=visor!=null?visor.bounds:bounds;
                var focus=head.center+Vector3.up*head.size.x*.12f;
                camera.cullingMask=1<<31;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.orthographic=true;camera.orthographicSize=head.size.x*.64f;
                camera.transform.SetPositionAndRotation(focus+Vector3.back*12,Quaternion.identity);
                var rt=new RenderTexture(512,384,24,RenderTextureFormat.ARGB32);camera.targetTexture=rt;for(int frame=0;frame<3;frame++)camera.Render();
                var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(512,384,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,512,384),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
                RenderTexture.active=previous;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);Object.DestroyImmediate(robot);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            }
        }
        finally{camera.cullingMask=oldMask;camera.clearFlags=oldFlags;camera.backgroundColor=oldBackground;camera.orthographic=oldOrtho;camera.orthographicSize=oldSize;camera.transform.SetPositionAndRotation(oldPosition,oldRotation);}
    }
    static Button Action(Transform parent,string name,string text){var found=parent.Find(name);GameObject go=found!=null?found.gameObject:(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"DepotActionButton.prefab"),parent);go.name=name;var b=go.GetComponent<Button>();b.GetComponent<DepotMenuButton>().Label.text=text;return b;}
    static void Style(Button b,float size,bool primary){var f=b.GetComponent<DepotMenuButton>();Text(f.Label,size,true);f.Label.alignment=TextAlignmentOptions.Center;f.Label.color=primary?new Color32(20,41,54,255):Cream;var g=b.transform.Find("Button face").GetComponent<TerminalScreenGraphic>();g.color=primary?new Color32(255,174,30,255):Navy;Radius(g,16);var outline=g.GetComponent<Outline>()??g.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.65f,.82f,.92f,.35f);outline.effectDistance=new Vector2(0,1);var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(1.04f,1.04f,1.04f,1);colors.pressedColor=new Color(.83f,.83f,.83f,1);b.colors=colors;if(f.FocusPointer!=null){var p=f.FocusPointer.GetComponent<TMP_Text>();p.color=Cream;p.fontSize=32;var r=p.rectTransform;r.anchorMin=r.anchorMax=new Vector2(0,.5f);r.pivot=new Vector2(0,.5f);r.anchoredPosition=new Vector2(14,0);r.sizeDelta=new Vector2(30,42);}}
    static void Text(TMP_Text t,float size,bool bold){t.font=bold?Heading:Body;t.fontSize=size;t.color=Cream;t.alignment=TextAlignmentOptions.Left;t.textWrappingMode=TextWrappingModes.NoWrap;t.raycastTarget=false;t.enableAutoSizing=false;}
    static TMP_Text Label(Transform p,string n,string value,float size,bool bold){var r=Rect(p,n);var t=r.GetComponent<TMP_Text>()??r.gameObject.AddComponent<TextMeshProUGUI>();Text(t,size,bold);t.text=value;return t;}
    static RectTransform Rect(Transform p,string n){var r=p.Find(n) as RectTransform;if(r==null){r=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(p,false);}return r;}
    static void EnsureCanvas(RectTransform r){if(r.GetComponent<CanvasRenderer>()==null)r.gameObject.AddComponent<CanvasRenderer>();}
    static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=Vector2.up;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    static void HeightBand(RectTransform r,float y,float h,float left,float right){r.anchorMin=new Vector2(left,y);r.anchorMax=new Vector2(right,y);r.pivot=new Vector2(0,1);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(0,h);}
    static void Bottom(RectTransform r,float left,float right,float y,float h){r.anchorMin=new Vector2(left,0);r.anchorMax=new Vector2(right,0);r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(0,h);}
    static void Anchor(RectTransform r,Vector2 a,Vector2 size){r.anchorMin=r.anchorMax=a;r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;r.sizeDelta=size;}
    static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    static void Radius(TerminalScreenGraphic g,float radius){var so=new SerializedObject(g);so.FindProperty("m_cornerRadius").floatValue=radius;so.ApplyModifiedPropertiesWithoutUndo();}
    static void Record(GameObject root){foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
}
