using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Depot;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class AuthorRogueCarWorld
{
    const string Enemy = "Assets/_Project/Prefabs/Enemies/RogueCar.prefab";
    const string Visual = "Assets/_Project/Prefabs/Vehicles/RogueCarVisual.prefab";
    const string Materials = "Assets/_Project/Materials/Vehicles/RogueCar";
    static void Check(bool value, string message) { if (!value) throw new Exception(message); Debug.Log("PASS: " + message); }
    static void Ref(Object target, string field, Object value)
    { var so = new SerializedObject(target); so.FindProperty(field).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    static void Refs(Object target, string field, Object[] values)
    { var so = new SerializedObject(target); var p = so.FindProperty(field); p.arraySize = values.Length; for (int i=0;i<values.Length;i++) p.GetArrayElementAtIndex(i).objectReferenceValue=values[i]; so.ApplyModifiedPropertiesWithoutUndo(); }
    public static void Run()
    {
        try { Render("Before"); Author(); Validate(); Render("After"); AssetDatabase.SaveAssets(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
        EditorApplication.Exit(0);
    }
    static Material Mat(string name, Color color)
    {
        string path = Materials + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create=material==null;
        if(create) material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetColor("_BaseColor", color); material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0); material.SetFloat("_Cull", 0); material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); material.renderQueue=3000;
        if(name=="RC_WorldSmoke") {
            string texturePath=Materials+"/RC_SmokeSoft.png";
            if(!File.Exists(texturePath)) {
                var texture=new Texture2D(64,64,TextureFormat.RGBA32,false);
                for(int y=0;y<64;y++) for(int x=0;x<64;x++) {
                    float radius=Vector2.Distance(new Vector2(x,y),new Vector2(31.5f,31.5f))/31.5f;
                    texture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-radius),1.5f)));
                }
                texture.Apply(); File.WriteAllBytes(texturePath,texture.EncodeToPNG()); Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(texturePath);
            }
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        }
        if(create) AssetDatabase.CreateAsset(material,path); EditorUtility.SetDirty(material); return material;
    }
    static ParticleSystem Smoke(Transform parent, string name, Vector3 position, Material material, float size)
    {
        var go = new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition=position;
        var ps=go.AddComponent<ParticleSystem>(); var main=ps.main;
        main.playOnAwake=false; main.loop=true; main.startLifetime=1.5f; main.startSpeed=.55f; main.startSize=size;
        main.maxParticles=64; main.simulationSpace=ParticleSystemSimulationSpace.World; main.startColor=new Color(.65f,.63f,.6f,.75f);
        var emission=ps.emission; emission.rateOverTime=0;
        var shape=ps.shape; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.15f;
        var velocity=ps.velocityOverLifetime; velocity.enabled=true; velocity.y=.8f;
        var color=ps.colorOverLifetime; color.enabled=true;
        var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1f,0),new GradientAlphaKey(0,1)}); color.color=gradient;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=material; ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); return ps;
    }
    static void Author()
    {
        var visual=PrefabUtility.LoadPrefabContents(Visual);
        try { var group=visual.GetComponent<LODGroup>(); var lods=group.GetLODs();
            float[] thresholds={.22f,.09f,.015f};
            for(int i=0;i<lods.Length;i++){ lods[i].screenRelativeTransitionHeight=thresholds[i]; lods[i].fadeTransitionWidth=.12f; }
            group.SetLODs(lods); group.fadeMode=LODFadeMode.CrossFade; group.animateCrossFading=true;
            PrefabUtility.SaveAsPrefabAsset(visual,Visual);
        } finally { PrefabUtility.UnloadPrefabContents(visual); }
        var root=PrefabUtility.LoadPrefabContents(Enemy);
        try {
            var old=root.GetComponent<RogueCarWorldPresentation>(); if(old!=null) Object.DestroyImmediate(old);
            var existing=root.transform.Find("WorldPresence"); if(existing!=null) Object.DestroyImmediate(existing.gameObject);
            var effects=new GameObject("WorldPresence").transform; effects.SetParent(root.transform,false);
            var engineGo=new GameObject("Rogue Engine"); engineGo.transform.SetParent(effects,false);
            var engine=engineGo.AddComponent<AudioSource>(); engine.playOnAwake=false; engine.loop=true; engine.spatialBlend=1; engine.minDistance=6; engine.maxDistance=85; engine.dopplerLevel=.3f;
            engine.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Car/CouchGuys_Car_Engine_Seamless_Loop.wav");
            var audio=root.GetComponent<CouchGuys.Gameplay.Vehicles.VehicleAudioEmitter>(); Ref(audio,"m_engineLoopSource",engine);
            var hornGo=new GameObject("Rogue Horn"); hornGo.transform.SetParent(effects,false);
            var horn=hornGo.AddComponent<AudioSource>(); horn.playOnAwake=false; horn.spatialBlend=1; horn.volume=.55f; horn.minDistance=8; horn.maxDistance=90;
            horn.clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Car/truck_horn.wav");
            var smokeMat=Mat("RC_WorldSmoke",new Color(.4f,.38f,.35f,.9f)); var skidMat=Mat("RC_Skid",new Color(.055f,.05f,.045f,.65f));
            var damage=Smoke(effects,"Engine Damage Smoke",new Vector3(0,1.5f,1.1f),smokeMat,.85f);
            var tires=new ParticleSystem[2]; var trails=new TrailRenderer[2];
            for(int i=0;i<2;i++) {
                float x=i==0?-.8f:.8f;
                tires[i]=Smoke(effects,"Tire Smoke "+i,new Vector3(x,.25f,-1.2f),smokeMat,.35f);
                var mark=new GameObject("Skid Mark "+i); mark.transform.SetParent(effects,false); mark.transform.localPosition=new Vector3(x,-.55f,-1.2f);
                var trail=mark.AddComponent<TrailRenderer>(); trail.sharedMaterial=skidMat; trail.time=5; trail.widthMultiplier=.2f;
                trail.minVertexDistance=.16f; trail.emitting=false; trail.alignment=LineAlignment.TransformZ;
                mark.transform.localRotation=Quaternion.Euler(90,0,0); trails[i]=trail;
            }
            var presentation=root.AddComponent<RogueCarWorldPresentation>(); Ref(presentation,"m_vehicle",root.GetComponent<TrafficVehicleController>());
            Ref(presentation,"m_settings",AssetDatabase.LoadAssetAtPath<RogueCarSettings>("Assets/_Project/Settings/Delivery/RogueCarSettings_HardDelivery.asset"));
            var data=new SerializedObject(root.GetComponent<TrafficVehicleController>());
            var anchor=(Transform)data.FindProperty("m_visualAnchor").objectReferenceValue;
            Ref(presentation,"m_bodyVisual",anchor); Ref(presentation,"m_engine",engine); Ref(presentation,"m_horn",horn); Ref(presentation,"m_damageSmoke",damage);
            Refs(presentation,"m_tireSmoke",tires); Refs(presentation,"m_skidMarks",trails);
            var panels=anchor.GetComponentsInChildren<Transform>(true).Where(t=>t.name.IndexOf("Bumper",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            Refs(presentation,"m_loosePanels",panels);
            PrefabUtility.SaveAsPrefabAsset(root,Enemy);
        } finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    static void Validate()
    {
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(Enemy);
        Check(root.GetComponent<RogueCarWorldPresentation>()!=null,"Saved world presentation");
        Check(root.GetComponentsInChildren<AudioSource>(true).Count(s=>s.clip!=null)>=2,"Saved engine and horn sources with clips");
        Check(root.GetComponentsInChildren<ParticleSystem>(true).Length==3,"Saved damage and tire smoke");
        Check(root.GetComponentsInChildren<TrailRenderer>(true).Length==2,"Saved skid trails");
        var presence=new SerializedObject(root.GetComponent<RogueCarWorldPresentation>());
        Check(presence.FindProperty("m_loosePanels").arraySize>=6,"Damage panels saved across all LODs");
        var group=root.GetComponentInChildren<LODGroup>(true);
        Check(group.GetLODs()[0].screenRelativeTransitionHeight==.22f && group.fadeMode==LODFadeMode.CrossFade,"Longer detailed LOD and crossfade");
        Check(typeof(RogueCarSettings).GetField("MaxSpawnsPerDelivery")==null,"No lifetime delivery spawn cap");
        var tuning=AssetDatabase.LoadAssetAtPath<RogueCarSettings>("Assets/_Project/Settings/Delivery/RogueCarSettings_HardDelivery.asset");
        Check(tuning.MaxActiveCars==3 && tuning.MinimumSpawnDistance==45 && tuning.DepotExitGrace==8,"Active limit and spawn safety settings saved");
        var zone=new GameObject("TestDepot"); zone.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>().size=new Vector3(10,10,10); zone.AddComponent<DepotSafeZone>(); zone.SendMessage("OnEnable");
        Check(DepotSafeZone.ContainsExpanded(new Vector3(12,0,0),10),"Depot frontage clearance");
        Check(!DepotSafeZone.ContainsExpanded(new Vector3(20,0,0),10),"Depot exterior remains eligible");
        var road=new TrafficRoute(new[]{new Vector3(-20,0,0),Vector3.zero,new Vector3(20,0,0)});
        var segment=(Vector3[])typeof(TrafficManager).GetMethod("RoadSegment",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{road,0,24f});
        Check(segment.Length==0,"Arrival cannot cross protected depot"); zone.SendMessage("OnDisable"); Object.DestroyImmediate(zone);
        var visible=typeof(CouchGuys.Gameplay.Vehicles.FlameCouchController).Assembly.GetType("CouchGuys.Gameplay.Vehicles.FlameCouchSpawnVisibility");
        var planes=GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(80,1.7f,.1f,100)*Matrix4x4.Scale(new Vector3(1,1,-1)));
        var method=visible.GetMethod("IsVisible",BindingFlags.Static|BindingFlags.NonPublic);
        Check((bool)method.Invoke(null,new object[]{new Bounds(new Vector3(0,0,30),Vector3.one*5),Vector3.zero,planes}),"Visible road candidate rejected");
        Check(!(bool)method.Invoke(null,new object[]{new Bounds(new Vector3(0,0,-30),Vector3.one*5),Vector3.zero,planes}),"Offscreen road candidate accepted");
        var manager=new GameObject("NoCameraSpawnTest").AddComponent<TrafficManager>();
        Check(!(bool)typeof(TrafficManager).GetMethod("HiddenFromAllPlayers",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(manager,new object[]{Vector3.zero}),"Missing observers defer spawn and despawn");
        Object.DestroyImmediate(manager.gameObject);
    }
    static void Render(string label)
    {
        Directory.CreateDirectory("Logs/Renders");
        var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Enemy));
        var light=new GameObject("RenderSun").AddComponent<Light>(); light.type=LightType.Directional; light.intensity=2; light.transform.rotation=Quaternion.Euler(40,-35,0);
        RenderSettings.ambientLight=new Color(.5f,.5f,.5f);
        var camera=new GameObject("RenderCamera").AddComponent<Camera>(); camera.fieldOfView=65; camera.backgroundColor=new Color(.18f,.22f,.28f); camera.clearFlags=CameraClearFlags.SolidColor;
        var rt=new RenderTexture(1280,720,24); camera.targetTexture=rt;
        foreach(float distance in new[]{6f,15f,30f}) {
            camera.transform.position=new Vector3(.55f,.24f,.8f).normalized*distance+Vector3.up; camera.transform.LookAt(root.transform.position+Vector3.up);
            camera.Render(); RenderTexture.active=rt; var tex=new Texture2D(1280,720,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1280,720),0,0); tex.Apply();
            File.WriteAllBytes("Logs/Renders/"+label+"_"+distance+"m.png",tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        }
        if(label=="After") {
            foreach(var ps in root.GetComponentsInChildren<ParticleSystem>(true)) { var emission=ps.emission; emission.rateOverTime=20; ps.Play(); ps.Emit(30); ps.Simulate(.5f,true,false); Check(ps.particleCount>0,"Smoke preview emits particles: "+ps.name); }
            camera.transform.position=new Vector3(4,2.5f,5); camera.transform.LookAt(Vector3.up);
            camera.Render(); RenderTexture.active=rt; var tex=new Texture2D(1280,720,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1280,720),0,0); tex.Apply(); File.WriteAllBytes("Logs/Renders/After_DamageSmoke.png",tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        }
        camera.targetTexture=null; RenderTexture.active=null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camera.gameObject); Object.DestroyImmediate(light.gameObject); Object.DestroyImmediate(root);
    }
}
