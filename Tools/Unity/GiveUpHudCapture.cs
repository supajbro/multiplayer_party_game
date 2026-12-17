#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CouchGuys.Gameplay.Weapons;
using Object=UnityEngine.Object;
public static class GiveUpHudCapture
{
 static int Pass=>int.Parse(Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--giveup-pass="))?.Split('=')[1]??"1");
 static readonly string Prefab="Assets/InstalledDownedHud.prefab";
 static Transform Find(Transform root,string name)=>root.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
 static void Set(SerializedObject so,string field,Object value)=>so.FindProperty(field).objectReferenceValue=value;
 static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 pos){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;return r;}
 static TMP_Text Label(string name,Transform parent,Vector2 size,Vector2 pos,string text,int fontSize,TMP_FontAsset font){var t=Rect(name,parent,size,pos).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=fontSize;t.text=text;t.color=new Color(.98f,.96f,.90f);t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;return t;}
 public static void Author(){try{
 var root=PrefabUtility.LoadPrefabContents(Prefab);var view=root.GetComponentInChildren<DownedHudView>(true);var motion=(RectTransform)Find(root.transform,"PulseMotion");
 if(!motion.Find("GiveUpKey")){
  // Keep all existing icon/text references and move them as a group within the taller panel.
  ((RectTransform)view.transform).sizeDelta=new Vector2(560,300);motion.sizeDelta=new Vector2(560,300);
  foreach(RectTransform r in motion){if(r.name=="SoftShadow")r.sizeDelta=new Vector2(568,308);else if(r.name=="PulseBorder")r.sizeDelta=new Vector2(560,300);else if(r.name=="PanelBackground")r.sizeDelta=new Vector2(557,297);else r.anchoredPosition+=Vector2.up*48;}
  var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-Regular SDF.asset");if(!font)throw new Exception("Missing project TMP font");
  var line=Rect("GiveUpDivider",motion,new Vector2(496,1),new Vector2(0,-49)).gameObject.AddComponent<Image>();line.color=new Color(.3f,.38f,.4f,.6f);line.raycastTarget=false;
  var key=Rect("GiveUpKey",motion,new Vector2(104,38),new Vector2(-178,-83)).gameObject.AddComponent<Image>();key.sprite=Find(root.transform,"PanelBackground").GetComponent<Image>().sprite;key.type=Image.Type.Sliced;key.raycastTarget=false;
  var keyText=Label("KeyLabel",key.transform,new Vector2(96,34),Vector2.zero,"SPACE",23,font);
  var prompt=Label("GiveUpPrompt",motion,new Vector2(344,40),new Vector2(60,-83),"Hold to give up",23,font);
  var hint=Label("GiveUpHint",motion,new Vector2(496,30),new Vector2(0,-124),"Countdown runs 4× faster while held",18,font);hint.color=new Color(.7f,.79f,.83f);
  var so=new SerializedObject(view);Set(so,"m_giveUpKey",key);Set(so,"m_giveUpKeyText",keyText);Set(so,"m_giveUpPrompt",prompt);Set(so,"m_giveUpHint",hint);so.ApplyModifiedPropertiesWithoutUndo();
 }
 if(Pass>=2){
  var key=motion.Find("GiveUpKey").GetComponent<Image>();var outline=key.GetComponent<Outline>()??key.gameObject.AddComponent<Outline>();outline.effectColor=new Color(.98f,.96f,.9f,.8f);outline.effectDistance=new Vector2(1,-1);
  var keyText=key.GetComponentInChildren<TMP_Text>();keyText.fontSize=24;keyText.fontStyle=FontStyles.Bold;
  var prompt=motion.Find("GiveUpPrompt").GetComponent<TMP_Text>();prompt.fontSize=26;prompt.fontStyle=FontStyles.Bold;
  motion.Find("GiveUpHint").GetComponent<TMP_Text>().fontSize=20;
 }
 PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);EditorApplication.Exit(0);
 }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
 public static void Run(){try{
 EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
 var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));root.transform.localScale=Vector3.one;
 var view=root.GetComponentInChildren<DownedHudView>(true);var camera=new GameObject("Capture camera",typeof(Camera)).GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.17f,.19f,.22f);camera.orthographic=true;camera.transform.position=new Vector3(0,0,-10);
 var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
 var output=Path.GetFullPath("../../../Artifacts/UIReview/GiveUp/Pass"+Pass.ToString("00"));Directory.CreateDirectory(output);
 void Capture(string name,int w,int h,float remaining,bool held,bool revive=false,float age=.5f,bool reduced=false){
 view.Present(false,0,30,false,false,1);for(int i=0;i<Mathf.RoundToInt(age*120);i++)view.Present(true,remaining,30,true,revive,1f/120,held,reduced);
 var target=new RenderTexture(w,h,24);camera.targetTexture=target;Canvas.ForceUpdateCanvases();
 foreach(var text in root.GetComponentsInChildren<TMP_Text>()){text.ForceMeshUpdate(true,true);text.Rebuild(CanvasUpdate.PreRender);}
 foreach(var text in root.GetComponentsInChildren<Text>())text.Rebuild(CanvasUpdate.PreRender);
 Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
 var texture=new Texture2D(w,h,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,w,h),0,0);texture.Apply();File.WriteAllBytes(output+"/"+name+".png",texture.EncodeToPNG());
 foreach(var text in root.GetComponentsInChildren<TMP_Text>())if(text.isTextOverflowing)throw new Exception("Text overflow: "+text.name+" "+w+"x"+h);
 RenderTexture.active=null;camera.targetTexture=null;Object.DestroyImmediate(texture);target.Release();Object.DestroyImmediate(target);
 }
 Capture("Normal",1920,1080,24,false);Capture("Holding",1920,1080,12,true);Capture("Released",1920,1080,12,false);Capture("Reviving",1920,1080,12,true,true);
 if(Pass>=3){
 Capture("Holding-720p",1280,720,12,true);Capture("Holding-Ultrawide",2560,1080,4,true);Capture("Holding-4x3",1440,1080,4,true);Capture("Returning",1920,1080,0,true);Capture("ReducedMotion",1920,1080,12,true,false,.5f,true);
 for(int i=0;i<8;i++)Capture("Bounce-"+i,1920,1080,12,true,false,.25f+i/30f);
 // Re-render the actual panel over previously captured bright/dark Unity scenery.
 var backdrop=Rect("CaptureBackdrop",root.transform,new Vector2(1920,1080),Vector2.zero).gameObject.AddComponent<RawImage>();backdrop.raycastTarget=false;backdrop.rectTransform.SetAsFirstSibling();backdrop.rectTransform.anchorMin=Vector2.zero;backdrop.rectTransform.anchorMax=Vector2.one;backdrop.rectTransform.sizeDelta=Vector2.zero;
 foreach(string state in new[]{"Active","Dark"}){
 var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes(Path.GetFullPath("../../../Artifacts/UIReview/DeliveryArrows/Pass03/"+state+"-1920x1080.png")));backdrop.texture=texture;Capture("Backdrop-"+state,1920,1080,12,true);backdrop.texture=null;Object.DestroyImmediate(texture);
 }
 Object.DestroyImmediate(backdrop.gameObject);
 var motion=(RectTransform)Find(root.transform,"PulseMotion");float Phase()=>(float)typeof(DownedHudView).GetField("m_phase",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(view);
 void Check(bool ok,string message){if(!ok)throw new Exception(message);File.AppendAllText(output+"/checks.txt","PASS: "+message+"\n");}
 view.Present(false,0,30,false,false,1);view.Present(true,24,30,true,false,.1f);float normal=Phase();view.Present(false,0,30,false,false,1);view.Present(true,24,30,true,false,.1f,true);float held=Phase();Check(Mathf.Abs(held/normal-4)<.001f,"Holding makes the bounce frequency 4x the normal frequency");Check(motion.anchoredPosition.y>0,"Holding adds vertical bounce");
 view.Present(true,24,30,true,false,0,false);Check(motion.anchoredPosition.y==0,"Release immediately clears the vertical bounce");
 view.Present(true,24,30,true,false,.1f,true,true);Check(motion.localScale==Vector3.one&&motion.anchoredPosition==Vector2.zero,"Reduced motion removes scale and vertical motion while keeping the held prompt");
 view.Present(true,12,30,true,true,.1f,true);Check(!Find(root.transform,"GiveUpKey").gameObject.activeSelf,"Reviving hides the unavailable hold key");
 Check(Find(root.transform,"GiveUpPrompt").GetComponent<RectTransform>().anchoredPosition.x==0,"Revive message centers after hiding the key");
 view.Present(false,0,30,false,false,1);Check(view.GetComponent<CanvasGroup>().alpha==0,"Hidden after respawn/revival");
 }
 Debug.Log("GIVE_UP_CAPTURE_SUCCESS "+output);EditorApplication.Exit(0);
 }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
}
#endif
