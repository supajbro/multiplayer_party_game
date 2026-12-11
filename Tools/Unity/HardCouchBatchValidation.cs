// Explicit headless FishNet integration check using the saved network couch and tier pools.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class HardCouchBatchValidation
{
    const string Pending="HardCouches.Pending",Report="Artifacts/HardCouches/RuntimeValidation.txt";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static IEnumerator probe;static NetworkManager host,remote;static float timeout;
    static HardCouchBatchValidation(){EditorApplication.playModeStateChanged+=StateChanged;}
    static void Check(bool value,string message){if(!value)throw new Exception(message);File.AppendAllText(Report,"PASS: "+message+"\n");}
    static GameObject Visual(CouchCarryController couch)=>(GameObject)typeof(CouchCarryController).GetField("m_modelInstance",Private).GetValue(couch);
    static DeliveryTierConfig Tier(string name)=>AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>($"Assets/_Project/Settings/Delivery/{name}Delivery.asset");
    public static void Run()
    {
        Directory.CreateDirectory("Artifacts/HardCouches");File.WriteAllText(Report,"Hard couch integration validation\n");
        try
        {
            CouchGuys.Editor.HardCouchAuthoring.Validate();
            var couch=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab").GetComponent<CouchCarryController>();
            var data=new SerializedObject(couch);
            Check(data.FindProperty("m_hardDeliveryVisuals").objectReferenceValue==Tier("Hard"),"Network couch references Hard config");
            Check(Tier("Easy").CouchVisualCount==10&&Tier("Medium").CouchVisualCount==3&&Tier("Hard").CouchVisualCount==3,"Tier counts: Easy 10, Medium 3, Hard 3");
            Check(Enumerable.Range(0,3).Select(Tier("Hard").GetCouchVisual).Distinct().Count()==3,"Hard contains all three distinct luxury prefabs");
            Check(couch.GetComponentsInChildren<CouchCarryPoint>(true).Length==4,"Four saved carry points preserved");
            foreach(var tier in new[]{DeliveryTier.Easy,DeliveryTier.Medium,DeliveryTier.Hard})
            {
                object[] args={tier,0,0};typeof(CouchCarryController).GetMethod("GetModelVariantRange",Private).Invoke(couch,args);
                int first=(int)args[1],count=(int)args[2],expected=tier==DeliveryTier.Easy?3:tier==DeliveryTier.Medium?13:16;
                Check(first==expected && count==(tier==DeliveryTier.Easy?10:3),tier+" isolated synchronized range: "+first+" + "+count);
                for(int i=0;i<count;i++)Check(typeof(CouchCarryController).GetMethod("ResolveModelVariant",Private).Invoke(couch,new object[]{first+i})==Tier(tier.ToString()).GetCouchVisual(i),tier+" resolves only its own saved visual "+i);
            }
            foreach(int index in new[]{-1,19,99})Check(typeof(CouchCarryController).GetMethod("ResolveModelVariant",Private).Invoke(couch,new object[]{index})==null,"Reject invalid index "+index);
            SessionState.SetBool(Pending,true);SessionState.SetInt(Pending+"Exit",0);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void StateChanged(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){probe=Probe();timeout=Time.realtimeSinceStartup+110;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(Pending+"Exit",1));}
    }
    static void Tick()
    {
        try{if(Time.realtimeSinceStartup>timeout)throw new Exception("Network validation timeout");if(!probe.MoveNext())Finish(0);}
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;if(remote!=null)remote.ClientManager.StopConnection();if(host!=null){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        SessionState.SetInt(Pending+"Exit",code);EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name,PrefabObjects prefabs)
    {
        var root=new GameObject(name);root.SetActive(false);var manager=root.AddComponent<NetworkManager>();
        typeof(NetworkManager).GetField("_persistence",Private).SetValue(manager,NetworkManager.PersistenceType.AllowMultiple);
        typeof(NetworkManager).GetField("_dontDestroyOnLoad",Private).SetValue(manager,false);manager.SpawnablePrefabs=prefabs;root.SetActive(true);return manager;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var prefab=AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Couch.prefab");
        var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();prefabs.AddObject(prefab,false,false);
        host=Manager("Hard couch loopback host",prefabs);yield return null;
        host.TransportManager.Transport.SetPort(7799);host.TransportManager.Transport.SetMaximumClients(4);
        host.ServerManager.StartConnection();host.ClientManager.StartConnection();float until=Time.realtimeSinceStartup+20;
        while((!host.IsClientStarted||host.ServerManager.Clients.Count==0)&&Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted&&host.IsClientStarted&&host.ServerManager.Clients.Count==1,"FishNet host started");
        host.SceneManager.AddConnectionToScene(host.ServerManager.Clients.Values.First(),SceneManager.GetActiveScene());
        var couches=new CouchCarryController[3];var random=UnityEngine.Random.state;UnityEngine.Random.InitState(735281);
        for(int i=0;i<3;i++)
        {
            var instance=Object.Instantiate(prefab,new Vector3(i*4,3,0),Quaternion.identity);host.ServerManager.Spawn(instance);
            var couch=instance.GetComponent<CouchCarryController>();couches[i]=couch;couch.AssignDeliveryServer(901+i);couch.SetDepotTransportActiveServer(true);
            for(int tries=0;tries<120&&couch.ModelVariantIndex!=16+i;tries++){couch.SelectDeliveryModelVariantServer(DeliveryTier.Hard);yield return null;}
            Check(couch.ModelVariantIndex==16+i && Visual(couch)?.name==$"HardCouch_{i+1:00}","Random Hard selection reaches model "+(i+1));
            var profile=Visual(couch).GetComponent<CouchVisualBounds>();var bounds=profile.CollisionBounds;
            Check(Vector3.Distance(couch.GetComponent<BoxCollider>().size,bounds.size)<.001f && couch.DeliveryId==901+i,"Model "+(i+1)+" applies saved collider and preserves identity");
            var carryPoints=new SerializedObject(couch).FindProperty("m_carryPoints");
            for(int k=0;k<4;k++)
            {
                Check(profile.TryGetGrabPosition(k,out var position),"Authored grab position "+i+"/"+k);
                var point=(CouchCarryPoint)carryPoints.GetArrayElementAtIndex(k).objectReferenceValue;
                Check(Vector3.Distance(couch.transform.InverseTransformPoint(point.transform.position),position)<.002f,"Model-specific grab point applied "+i+"/"+k);
            }
        }
        var rolls=new int[3];for(int n=0;n<120;n++)
        {
            couches[0].SelectDeliveryModelVariantServer(DeliveryTier.Hard);int index=couches[0].ModelVariantIndex-16;
            if(index<0||index>2)throw new Exception("Hard roll escaped its pool");rolls[index]++;yield return null;
        }
        Check(rolls.All(c=>c>0),"120 independent random Hard deliveries stay in pool and reach all 3: "+string.Join("/",rolls));UnityEngine.Random.state=random;
        remote=Manager("Hard couch independent late client",prefabs);yield return null;remote.TransportManager.Transport.SetPort(7799);remote.ClientManager.StartConnection();until=Time.realtimeSinceStartup+20;
        while((!remote.IsClientStarted||remote.ClientManager.Objects.Spawned.Values.Count(o=>o.GetComponent<CouchCarryController>()!=null)<3)&&Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientStarted,"Independent late client connected");
        foreach(var server in couches)
        {
            var replica=remote.ClientManager.Objects.Spawned[server.ObjectId].GetComponent<CouchCarryController>();
            Check(replica.ModelVariantIndex==server.ModelVariantIndex&&Visual(replica)?.name==Visual(server)?.name&&replica.DeliveryId==server.DeliveryId,"Late join model and identity match "+server.DeliveryId);
            Check(Vector3.Distance(replica.GetComponent<BoxCollider>().size,server.GetComponent<BoxCollider>().size)<.001f,"Late join collision bounds match "+server.DeliveryId);
        }
        var first=couches[0];var client=remote.ClientManager.Objects.Spawned[first.ObjectId].GetComponent<CouchCarryController>();
        foreach(var tier in new[]{DeliveryTier.Easy,DeliveryTier.Medium,DeliveryTier.Hard,DeliveryTier.Medium,DeliveryTier.Hard})
        {
            first.SelectDeliveryModelVariantServer(tier);until=Time.realtimeSinceStartup+5;
            while((client.ModelVariantIndex!=first.ModelVariantIndex||Visual(client)?.name!=Visual(first)?.name)&&Time.realtimeSinceStartup<until)yield return null;
            int lo=tier==DeliveryTier.Easy?3:tier==DeliveryTier.Medium?13:16,hi=tier==DeliveryTier.Easy?13:tier==DeliveryTier.Medium?16:19;
            Check(first.ModelVariantIndex>=lo&&first.ModelVariantIndex<hi&&client.ModelVariantIndex==first.ModelVariantIndex&&Visual(client)?.name==Visual(first)?.name,tier+" live selection replicates and stays isolated");
        }
        File.AppendAllText(Report,"COMPLETE: Hard-only saved assets, server selection, collisions, grab positions, delivery identities, late join and live replication.\n");
    }
}
