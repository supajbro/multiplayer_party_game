using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Object.Synchronizing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ReviewJetpackSmoke
{
    static IEnumerator probe;
    static double deadline;
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static string Output=>Path.GetFullPath("../../Artifacts/JetpackSmoke/Pass0"+SessionState.GetInt("Smoke.Pass",1));
    static ReviewJetpackSmoke(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("Smoke.Review",false)){EditorApplication.LockReloadAssemblies();SessionState.SetBool("Smoke.Review",false);probe=Probe();deadline=EditorApplication.timeSinceStartup+100;EditorApplication.update+=Tick;}};}
    public static void Run(){AuthorJetpackSmoke.Author(AuthorJetpackSmoke.Pass);SessionState.SetInt("Smoke.Pass",AuthorJetpackSmoke.Pass);Directory.CreateDirectory(Output);File.WriteAllText(Output+"/Validation.txt","Runtime FishNet host smoke review\n");File.WriteAllText(Output+"/Materials.txt","");EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool("Smoke.Review",true);EditorApplication.EnterPlaymode();}
    static void Tick(){try{if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException();if(probe.MoveNext())return;EditorApplication.update-=Tick;EditorApplication.Exit(0);}catch(Exception e){File.AppendAllText(Output+"/Validation.txt","FAIL "+e);Debug.LogException(e);EditorApplication.Exit(1);}}
    static void Check(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText(Output+"/Validation.txt","PASS "+text+"\n");}
    static object Field(object target,string name)=>target.GetType().GetField(name,Private).GetValue(target);
    static void Active(PlayerWeaponController p,bool value){((SyncVar<float>)Field(p,"m_jetpackFlightRemaining")).Value=3;((SyncVar<bool>)Field(p,"m_jetpackActive")).Value=value;}
    static JetpackSmoke Smoke(PlayerWeaponController p)=>(JetpackSmoke)Field(p,"m_jetpackSmoke");
    static ParticleSystem[] Systems(PlayerWeaponController p)=>Smoke(p).GetComponentsInChildren<ParticleSystem>();
    static void Capture(Camera camera,string name)
    {
        var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;rt.Release();Object.Destroy(rt);Object.Destroy(tex);
    }
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var data=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(data);GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.69f,.75f);
        var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2;sun.transform.rotation=Quaternion.Euler(35,-40,0);
        var camera=new GameObject("Runtime review camera").AddComponent<Camera>();camera.backgroundColor=new Color(.31f,.47f,.61f);camera.clearFlags=CameraClearFlags.SolidColor;camera.fieldOfView=38;camera.nearClipPlane=.05f;camera.farClipPlane=100;
        var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="Review ground";ground.transform.position=new Vector3(0,-.15f,0);ground.transform.localScale=new Vector3(35,.3f,35);var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.color=new Color(.35f,.47f,.28f);ground.GetComponent<Renderer>().sharedMaterial=material;
        foreach(var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))Object.DestroyImmediate(old.gameObject);
        var bootstrap=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/SoloNetworkBootstrap.prefab"));var network=bootstrap.GetComponentInChildren<NetworkManager>();Object.DestroyImmediate(network.GetComponent<CouchGuys.Networking.NeighbourhoodPlayerSpawner>());
        yield return null;network.TransportManager.Transport.SetPort(17859);network.ServerManager.StartConnection();network.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+15;while((!network.IsClientStarted||network.ServerManager.Clients.Count==0)&&Time.realtimeSinceStartup<until)yield return null;Check(network.IsClientStarted,"FishNet host initialized");
        var owner=network.ServerManager.Clients.Values.First();network.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");var obj=Object.Instantiate(prefab,new Vector3(0,2,0),Quaternion.identity);network.ServerManager.Spawn(obj,owner);var player=obj.GetComponent<PlayerWeaponController>();
        until=Time.realtimeSinceStartup+8;while(!player.IsClientInitialized&&Time.realtimeSinceStartup<until)yield return null;
        obj.GetComponent<ThirdPersonPlayerController>().enabled=false;obj.GetComponent<CharacterController>().enabled=false;
        // The review project imports the FBX without the main project's cached material remaps.
        // Reuse the saved project toon equivalents for its embedded legacy Standard slots only.
        foreach(var r in obj.GetComponentsInChildren<Renderer>(true))
        {
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++)if(mats[i]&&mats[i].shader.name=="Standard")
            {
                var match=AssetDatabase.FindAssets("Props_"+mats[i].name+"_73579fa6 t:Material",new[]{"Assets/_Project/Materials/Toon/Generated"}).FirstOrDefault();
                if(match!=null)mats[i]=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(match));
                else
                {
                    var source=mats[i];var toon=new Material(Shader.Find("Couch Guys/Toon Lit")){name=source.name+" (review only)"};
                    toon.SetColor("_BaseColor",source.color);
                    if(source.HasProperty("_EmissionColor"))toon.SetColor("_EmissionColor",source.GetColor("_EmissionColor"));
                    mats[i]=toon;
                }
            }
            r.sharedMaterials=mats;
        }
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))if(c!=camera)c.enabled=false;
        Check(player.AcquireJetpackServer(),"Jetpack acquired");yield return null;Check(Smoke(player)==null,"Idle pack does not allocate smoke");
        Active(player,true);yield return null;yield return null;var smoke=Smoke(player);Check(smoke!=null,"Replicated thrust creates saved effect");var systems=Systems(player);Check(systems.Length==2,"One system per exhaust outlet");
        Check(systems.All(p=>p.main.simulationSpace==ParticleSystemSimulationSpace.World&&!p.main.playOnAwake),"World-space simulation and no automatic emission");
        Check(systems.All(p=>Vector3.Dot(p.transform.forward,Vector3.down)>.99f),"Both outlets emit downwards");Check(systems.All(p=>p.GetComponent<Renderer>().sharedMaterial.shader.isSupported),"URP material supported");
        // Controlled flight path in Play mode makes the three passes directly comparable.
        float started=Time.realtimeSinceStartup;
        while(Time.realtimeSinceStartup-started<1.05f){float t=Time.realtimeSinceStartup-started;obj.transform.position=new Vector3(t*1.5f,2+t*player.JetpackRiseSpeed,0);yield return null;}
        camera.transform.position=obj.transform.position+new Vector3(3f,2f,-8f);camera.transform.LookAt(obj.transform.position);
        foreach(var r in obj.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)if(m)File.AppendAllText(Output+"/Materials.txt",r.name+": "+m.name+" / "+m.shader.name+" supported="+m.shader.isSupported+"\n");
        Capture(camera,"Thrust");File.AppendAllText(Output+"/Validation.txt","Particles during thrust: "+systems.Sum(p=>p.particleCount)+"\n");
        var particles=new ParticleSystem.Particle[128];int count=systems[0].GetParticles(particles);Check(count>0,"Thrust produces live smoke");Vector3 before=particles[0].position;obj.transform.position+=Vector3.right;systems[0].GetParticles(particles);Check((particles[0].position-before).sqrMagnitude<.000001f,"Moving emitter leaves existing particles in world space");obj.transform.position-=Vector3.right;
        Active(player,false);yield return null;yield return null;Check(systems.All(p=>!p.isEmitting)&&systems.Sum(p=>p.particleCount)>0,"Thrust stop immediately stops emission and retains live smoke");
        float stopped=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-stopped<.22f)yield return null;Capture(camera,"Coast");
        while(Time.realtimeSinceStartup-stopped<1.4f)yield return null;Check(systems.All(p=>p.particleCount==0),"Smoke dissipates completely after stop");Capture(camera,"Idle");
        Active(player,true);yield return null;yield return null;Check(Smoke(player)==smoke&&systems.All(p=>p.isEmitting),"Repeated thrust reuses the same effect");
        started=Time.realtimeSinceStartup;while(Time.realtimeSinceStartup-started<.3f)yield return null;
        player.GetType().GetMethod("ReleaseJetpackServer",Private).Invoke(player,new object[]{obj.transform.position+Vector3.right,Quaternion.identity,Vector3.zero,null,false});yield return null;yield return null;Check(!player.HasJetpack&&systems.All(p=>!p.isEmitting)&&systems.Sum(p=>p.particleCount)>0&&smoke.gameObject.activeInHierarchy,"Dropping pack keeps dissipating smoke visible");
        Check(player.AcquireJetpackServer(),"Reacquire for lifecycle check");Active(player,true);yield return null;yield return null;player.enabled=false;Check(systems.All(p=>!p.isEmitting),"Disabling controller stops emission");player.enabled=true;
        // A server-owned player exercises the observer path without an ownership gate.
        var remote=Object.Instantiate(prefab,new Vector3(3,3,0),Quaternion.identity);network.ServerManager.Spawn(remote);var observer=remote.GetComponent<PlayerWeaponController>();remote.GetComponent<ThirdPersonPlayerController>().enabled=false;
        until=Time.realtimeSinceStartup+8;while(!observer.IsClientInitialized&&Time.realtimeSinceStartup<until)yield return null;Check(!observer.IsOwner&&observer.AcquireJetpackServer(),"Non-owner player initialized");Active(observer,true);yield return null;yield return null;Check(Smoke(observer)!=null&&Systems(observer).All(p=>p.isEmitting),"Non-owner observation also presents replicated thrust");observer.OnStopClient();Check(Systems(observer).All(p=>!p.isEmitting),"Client teardown stops emission");
        File.AppendAllText(Output+"/Validation.txt","SUCCESS. Captured actual player prefab in Play mode on a controlled flight path; no gameplay assets changed by review. Separate-machine transport latency not measured.\n");
    }
}
