using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class CaptureRailgunGameplay
{
    public static int Pass
    {get{var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-railgunPass");return i>=0?int.Parse(args[i+1]):1;}}
    static void Ref(Object o,string name,Object value)=>AuthorRailgunGameplay.Ref(o,name,value);
    public static void Run()
    {
        try
        {
            string output=Path.GetFullPath("../../Artifacts/RailgunGameplay/Pass"+Pass.ToString("00"));Directory.CreateDirectory(output);
            AuthorRailgunGameplay.Refine(Pass);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var settings=AssetDatabase.LoadAssetAtPath<GnomeRailgunSettings>(AuthorRailgunGameplay.Settings);if(!settings)throw new Exception("Railgun settings missing");
            var data=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(data);pipeline.supportsHDR=true;GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.40f,.44f,.56f);
            var key=new GameObject("Review key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=2.2f;key.transform.rotation=Quaternion.Euler(45,-30,0);
            var fill=new GameObject("Review fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.8f;fill.color=new Color(.65f,.78f,1f);fill.transform.rotation=Quaternion.Euler(25,140,0);
            var volume=new GameObject("Review bloom").AddComponent<Volume>();volume.isGlobal=true;var profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;
            var bloom=profile.Add<Bloom>(true);bloom.intensity.Override(.55f);bloom.threshold.Override(1.2f);bloom.scatter.Override(.55f);
            var tone=profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);
            var cam=new GameObject("Railgun review camera").AddComponent<Camera>();cam.backgroundColor=new Color(.026f,.038f,.082f);cam.clearFlags=CameraClearFlags.SolidColor;cam.allowHDR=true;cam.orthographic=true;cam.orthographicSize=.88f;cam.nearClipPlane=.03f;cam.farClipPlane=100;
            cam.transform.position=new Vector3(1.0f,1.2f,3.8f);cam.transform.LookAt(new Vector3(.15f,.48f,0));cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var model=(GameObject)PrefabUtility.InstantiatePrefab(settings.EquippedPrefab);PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);model.transform.position=new Vector3(.95f,.26f,0);model.transform.rotation=Quaternion.Euler(0,-90,0);model.transform.localScale=Vector3.one*1.6f;
            var visual=model.GetComponent<RailgunVisual>();visual.enabled=false;
            var hud=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AuthorRailgunGameplay.Hud));PrefabUtility.UnpackPrefabInstance(hud,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);var view=hud.GetComponent<PlayerWeaponHudView>();var so=new SerializedObject(view);var panel=(GameObject)so.FindProperty("m_railgunPanel").objectReferenceValue;
            panel.transform.SetParent(hud.transform,false);foreach(Transform child in hud.transform)if(child.gameObject!=panel)child.gameObject.SetActive(false);
            var rt=(RectTransform)panel.transform;rt.localScale=Vector3.one;rt.localRotation=Quaternion.identity;rt.anchorMin=rt.anchorMax=new Vector2(.79f,.16f);rt.anchoredPosition=Vector2.zero;
            var canvas=hud.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=.5f;
            var label=new GameObject("Review state",typeof(RectTransform),typeof(Text));label.transform.SetParent(hud.transform,false);var lr=(RectTransform)label.transform;lr.anchorMin=lr.anchorMax=new Vector2(.03f,.94f);lr.pivot=new Vector2(0,.5f);lr.sizeDelta=new Vector2(750,60);var text=label.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=23;text.fontStyle=FontStyle.Bold;text.color=new Color(.9f,.95f,1f);text.raycastTarget=false;
            var target=new RenderTexture(1600,900,24,RenderTextureFormat.ARGBHalf);cam.targetTexture=target;
            foreach(string state in new[]{"Charging","Firing","Overheated"})
            {
                var old=Object.FindObjectsByType<RailgunPulse>(FindObjectsSortMode.None);foreach(var p in old)Object.DestroyImmediate(p.gameObject);
                bool hot=state=="Overheated";float charge=state=="Charging"?.84f:0f;
                visual.Present(charge,hot?1f:.36f,hot,1f);
                view.PresentRailgun(true,hot?.4f:.8f,hot?1f:.36f,hot,state=="Firing",settings.Weapon);
                File.AppendAllText(output+"/Diagnostics.txt",state+" before render panelSelf="+panel.activeSelf+" hierarchy="+panel.activeInHierarchy+"\n");
                if(hot)foreach(var ps in model.GetComponentsInChildren<ParticleSystem>()){ps.useAutoRandomSeed=false;ps.randomSeed=77;ps.Simulate(.95f,true,true);File.AppendAllText(output+"/Diagnostics.txt","Smoke particles="+ps.particleCount+"\n");}
                else foreach(var ps in model.GetComponentsInChildren<ParticleSystem>())ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                if(state=="Firing")
                {
                    var muzzle=model.GetComponentsInChildren<Transform>().First(t=>t.name=="MuzzleSocket");var pulse=Object.Instantiate(settings.PulsePrefab);pulse.Launch(muzzle.position,muzzle.position+muzzle.forward*25f,settings.Weapon.BulletSpeed);pulse.Present(.065f);
                    foreach(var ps in pulse.GetComponentsInChildren<ParticleSystem>()){ps.useAutoRandomSeed=false;ps.randomSeed=92;ps.Simulate(.065f,true,true);}
                }
                text.text="GNOME RAILGUN  /  "+state.ToUpperInvariant()+"\nVARIANT 1  |  IN-ENGINE REVIEW  "+Pass.ToString("00");
                Canvas.ForceUpdateCanvases();for(int frame=0;frame<5;frame++)cam.Render();
                var core=model.GetComponentsInChildren<Renderer>().First(r=>r.name=="EnergyCore");var block=new MaterialPropertyBlock();core.GetPropertyBlock(block);
                File.AppendAllText(output+"/Diagnostics.txt",state+" core emission="+block.GetColor("_EmissionColor")+" panel="+panel.activeInHierarchy+" rect="+rt.rect+" pos="+rt.position+" canvas="+canvas.enabled+"\n");
                RenderTexture.active=target;var image=new Texture2D(1600,900,TextureFormat.RGB24,false,true);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(output+"/"+state+".png",image.EncodeToPNG());Object.DestroyImmediate(image);
            }
            RenderTexture.active=null;cam.targetTexture=null;target.Release();Object.DestroyImmediate(target);
            if(Pass>=4)
            {
                hud.SetActive(false);visual.Present(0,0,false,1f);model.transform.position=Vector3.zero;model.transform.rotation=Quaternion.identity;model.transform.localScale=Vector3.one;
                cam.transform.position=new Vector3(.85f,.60f,1.15f);cam.transform.LookAt(new Vector3(0,.14f,.17f));cam.orthographicSize=.48f;cam.backgroundColor=Color.clear;
                var iconTarget=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32);cam.targetTexture=iconTarget;for(int i=0;i<5;i++)cam.Render();RenderTexture.active=iconTarget;
                var icon=new Texture2D(256,256,TextureFormat.RGBA32,false,true);icon.ReadPixels(new Rect(0,0,256,256),0,0);icon.Apply();
                AuthorRailgunGameplay.Ensure("Assets/_Project/Art/UI/Weapons");string path="Assets/_Project/Art/UI/Weapons/GnomeRailgun.png";File.WriteAllBytes(path,icon.EncodeToPNG());Object.DestroyImmediate(icon);RenderTexture.active=null;cam.targetTexture=null;iconTarget.Release();Object.DestroyImmediate(iconTarget);
                AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.SaveAndReimport();Ref(settings,"m_slotIcon",AssetDatabase.LoadAssetAtPath<Sprite>(path));AssetDatabase.SaveAssets();
            }
            File.WriteAllText(output+"/Capture.txt","PASS actual saved Variant 1 equipped prefab, material blocks, travelling charge rings/arcs, saved pulse/shockwaves, smoke and existing HUD panel rendered with URP.\n");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
