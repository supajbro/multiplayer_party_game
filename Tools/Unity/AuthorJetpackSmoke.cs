using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class AuthorJetpackSmoke
{
    public const string Folder="Assets/_Project/Prefabs/Equipment/Jetpack/";
    public const string Smoke=Folder+"JetpackSmoke.prefab";
    public static int Pass { get {var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,"-smokePass");return i<0?1:int.Parse(a[i+1]);} }
    public static void Run()
    {
        try { Author(Pass); EditorApplication.Exit(0); }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Author(int pass)
    {
        Directory.CreateDirectory("Assets/_Project/Materials/Equipment");AssetDatabase.Refresh();
        const string mp="Assets/_Project/Materials/Equipment/JetpackSmoke.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(mp);
        if(!mat){mat=new Material(Shader.Find("CouchGuys/Jetpack Smoke URP"));AssetDatabase.CreateAsset(mat,mp);}
        mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/JMO Assets/WarFX/Desktop/Textures/Smoke/WFX_T_SmokeLoopAlpha.tga"));
        mat.SetFloat("_ScrollSpeed",.35f);EditorUtility.SetDirty(mat);
        var pack=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"JetpackCube.prefab"));
        pack.transform.localScale=Vector3.one;
        var root=new GameObject("JetpackSmoke");
        var smoke=root.AddComponent<JetpackSmoke>();
        var sockets=pack.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Exhaust_Origin_")).OrderBy(t=>t.name).ToArray();
        if(sockets.Length!=2)throw new Exception("Expected two exhaust outlets, found "+sockets.Length);
        var systems=new ParticleSystem[2];
        var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JMO Assets/WarFX/_Effects/Smoke/WFX_SmokeGrenade White.prefab");
        if(!source)throw new Exception("War FX white smoke source missing");
        for(int i=0;i<2;i++)
        {
            // Preserve the package particle effect, then tailor its modules for compact exhaust.
            var go=Object.Instantiate(source);go.name="ExhaustSmoke_"+(i==0?"L":"R");
            foreach(var child in go.GetComponentsInChildren<Transform>(true).Where(t=>t!=go.transform).ToArray()) if(child)Object.DestroyImmediate(child.gameObject);
            foreach(var behaviour in go.GetComponents<MonoBehaviour>())Object.DestroyImmediate(behaviour);
            go.transform.SetParent(root.transform,false);
            go.transform.localPosition=pack.transform.InverseTransformPoint(sockets[i].position);
            go.transform.localRotation=Quaternion.Inverse(pack.transform.rotation)*sockets[i].rotation;
            go.transform.localScale=Vector3.one;
            Debug.Log(go.name+" outlet="+go.transform.localPosition+" model socket forward="+sockets[i].forward);
            var ps=go.GetComponent<ParticleSystem>();systems[i]=ps;ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.prewarm=false;main.playOnAwake=false;main.duration=5;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.scalingMode=ParticleSystemScalingMode.Shape;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;main.stopAction=ParticleSystemStopAction.None;
            main.startDelay=0;main.gravityModifier=0;main.maxParticles=pass==1?80:pass==2?40:32;
            main.startLifetime=pass==1?new ParticleSystem.MinMaxCurve(.9f,1.25f):pass==2?new ParticleSystem.MinMaxCurve(.55f,.85f):new ParticleSystem.MinMaxCurve(.35f,.55f);
            main.startSpeed=pass==1?new ParticleSystem.MinMaxCurve(1.4f,2f):pass==2?new ParticleSystem.MinMaxCurve(.65f,1.1f):new ParticleSystem.MinMaxCurve(1.2f,1.7f);
            main.startSize3D=false;main.startSize=pass==1?new ParticleSystem.MinMaxCurve(.18f,.29f):pass==2?new ParticleSystem.MinMaxCurve(.10f,.16f):new ParticleSystem.MinMaxCurve(.18f,.24f);
            main.startRotation3D=false;main.startRotation=new ParticleSystem.MinMaxCurve(-Mathf.PI,Mathf.PI);
            main.startColor=new Color(.96f,.97f,1,pass==1?.65f:pass==2?.42f:.60f);
            main.simulationSpeed=1;
            var emission=ps.emission;emission.enabled=true;emission.rateOverTime=pass==1?40:pass==2?24:36;emission.rateOverDistance=0;emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
            var shape=ps.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=pass==1?14:8;shape.radius=.065f;shape.radiusThickness=1;shape.position=Vector3.zero;shape.rotation=Vector3.zero;shape.scale=Vector3.one;
            var velocity=ps.velocityOverLifetime;velocity.enabled=false;
            var force=ps.forceOverLifetime;force.enabled=false;
            var limit=ps.limitVelocityOverLifetime;limit.enabled=false;
            var inherit=ps.inheritVelocity;inherit.enabled=false;
            var color=ps.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.82f,.85f,.89f),1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,pass>=3?.04f:.1f),new GradientAlphaKey(.65f,.5f),new GradientAlphaKey(0,1)});color.color=gradient;
            var size=ps.sizeOverLifetime;size.enabled=true;size.separateAxes=false;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,pass>=3?.8f:.55f,1,pass==1?3f:pass==2?2.2f:2.5f));
            var rotation=ps.rotationOverLifetime;rotation.enabled=true;rotation.z=new ParticleSystem.MinMaxCurve(-.5f,.5f);
            var noise=ps.noise;noise.enabled=false;
            var collision=ps.collision;collision.enabled=false;var triggers=ps.trigger;triggers.enabled=false;
            var sub=ps.subEmitters;sub.enabled=false;var trails=ps.trails;trails.enabled=false;var lights=ps.lights;lights.enabled=false;
            var sheet=ps.textureSheetAnimation;sheet.enabled=false;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.maxParticleSize=.5f;renderer.sortMode=ParticleSystemSortMode.Distance;
        }
        var so=new SerializedObject(smoke);var refs=so.FindProperty("m_exhausts");refs.arraySize=2;for(int i=0;i<2;i++)refs.GetArrayElementAtIndex(i).objectReferenceValue=systems[i];so.ApplyModifiedPropertiesWithoutUndo();
        var saved=PrefabUtility.SaveAsPrefabAsset(root,Smoke);
        var settings=AssetDatabase.LoadAssetAtPath<JetpackSettings>("Assets/_Project/Resources/Equipment/Jetpack.asset");so=new SerializedObject(settings);so.FindProperty("m_smokePrefab").objectReferenceValue=saved.GetComponent<JetpackSmoke>();so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();Object.DestroyImmediate(root);Object.DestroyImmediate(pack);
    }
}
