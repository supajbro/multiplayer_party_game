// Explicit headless probe only; no scene, prefab or hierarchy builders run on reload.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Editor;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Delivery;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class MediumCouchBatchValidation
{
    const string Pending="MediumCouches.Batch.Pending", ExitCode="MediumCouches.Batch.ExitCode";
    const string Report="Artifacts/MediumCouches/RuntimeValidation.txt";
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static IEnumerator probe;
    static NetworkManager host,remote;
    static float timeout;
    static MediumCouchBatchValidation() { EditorApplication.playModeStateChanged+=StateChanged; }
    static void Check(bool value,string message)
    {
        if(!value)throw new Exception(message);
        File.AppendAllText(Report,"PASS: "+message+"\n");
    }
    static GameObject Visual(CouchCarryController couch)=>(GameObject)typeof(CouchCarryController).GetField("m_modelInstance",Private).GetValue(couch);
    static DeliveryTierConfig Tier(string name)=>AssetDatabase.LoadAssetAtPath<DeliveryTierConfig>($"Assets/_Project/Settings/Delivery/{name}Delivery.asset");
    public static void Run()
    {
        Directory.CreateDirectory("Artifacts/MediumCouches");File.WriteAllText(Report,"Headless Medium couch validation\n");
        try
        {
            MediumCouchAuthoring.Validate();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Couch.prefab");
            var couch=prefab.GetComponent<CouchCarryController>();var data=new SerializedObject(couch);
            Check(data.FindProperty("m_mediumDeliveryVisuals").objectReferenceValue==Tier("Medium"),"Shared network couch references the saved Medium config");
            Check(Tier("Medium").CouchVisualCount==3 && Enumerable.Range(0,3).Select(Tier("Medium").GetCouchVisual).Distinct().Count()==3,
                "Medium tier references all three distinct saved prefabs");
            Check(Tier("Easy").CouchVisualCount==10 && Tier("Hard").CouchVisualCount==3,
                "Easy retains ten visuals; Hard has its three luxury models");
            Check(data.FindProperty("m_modelPrefabs").arraySize==3 && couch.GetComponentsInChildren<CouchCarryPoint>(true).Length==4,
                "Original models, four grab points and shared physics root are retained");
            foreach(var tier in new[]{DeliveryTier.Easy,DeliveryTier.Medium,DeliveryTier.Hard})
            {
                object[] args={tier,0,0};typeof(CouchCarryController).GetMethod("GetModelVariantRange",Private).Invoke(couch,args);
                int first=(int)args[1],count=(int)args[2];
                Check(first==(tier==DeliveryTier.Easy?3:tier==DeliveryTier.Medium?13:16) && count==(tier==DeliveryTier.Easy?10:3),tier+" uses its own non-overlapping synchronized index range");
                for(int i=0;i<count;i++)
                {
                    var resolved=(GameObject)typeof(CouchCarryController).GetMethod("ResolveModelVariant",Private).Invoke(couch,new object[]{first+i});
                    Check(resolved!=null && resolved==Tier(tier.ToString()).GetCouchVisual(i),tier+" resolves variant "+(first+i)+" to its serialized prefab");
                }
            }
            Check(typeof(CouchCarryController).GetMethod("ResolveModelVariant",Private).Invoke(couch,new object[]{-1})==null &&
                typeof(CouchCarryController).GetMethod("ResolveModelVariant",Private).Invoke(couch,new object[]{19})==null,"Invalid variant indices are rejected");
            SessionState.SetBool(Pending,true);SessionState.SetInt(ExitCode,0);EditorApplication.EnterPlaymode();
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void StateChanged(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {probe=Probe();timeout=Time.realtimeSinceStartup+90;EditorApplication.update+=Tick;}
        if(state==PlayModeStateChange.EnteredEditMode)
        {SessionState.SetBool(Pending,false);EditorApplication.Exit(SessionState.GetInt(ExitCode,1));}
    }
    static void Tick()
    {
        try
        {
            if(Time.realtimeSinceStartup>timeout)throw new Exception("Network probe timed out");
            if(!probe.MoveNext())Finish(0);
        }
        catch(Exception e){File.AppendAllText(Report,"FAIL: "+e+"\n");Debug.LogException(e);Finish(1);}
    }
    static void Finish(int code)
    {
        EditorApplication.update-=Tick;
        if(remote!=null)remote.ClientManager.StopConnection();
        if(host!=null){host.ClientManager.StopConnection();host.ServerManager.StopConnection(false);}
        SessionState.SetInt(ExitCode,code);EditorApplication.ExitPlaymode();
    }
    static NetworkManager Manager(string name,PrefabObjects prefabs)
    {
        var root=new GameObject(name);root.SetActive(false);var manager=root.AddComponent<NetworkManager>();
        typeof(NetworkManager).GetField("_persistence",Private).SetValue(manager,NetworkManager.PersistenceType.AllowMultiple);
        typeof(NetworkManager).GetField("_dontDestroyOnLoad",Private).SetValue(manager,false);
        manager.SpawnablePrefabs=prefabs;root.SetActive(true);return manager;
    }
    static IEnumerator Probe()
    {
        Application.runInBackground=true;
        var prefab=AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Project/Prefabs/Couch.prefab");
        var prefabs=ScriptableObject.CreateInstance<SinglePrefabObjects>();prefabs.AddObject(prefab,false,false);
        host=Manager("Medium couch headless host",prefabs);yield return null;
        host.TransportManager.Transport.SetPort(7799);host.TransportManager.Transport.SetMaximumClients(4);
        host.ServerManager.StartConnection();host.ClientManager.StartConnection();
        float until=Time.realtimeSinceStartup+20;
        while((!host.IsClientStarted || host.ServerManager.Clients.Count==0) && Time.realtimeSinceStartup<until)yield return null;
        Check(host.IsServerStarted && host.IsClientStarted && host.ServerManager.Clients.Count==1,"FishNet loopback host started");
        var owner=host.ServerManager.Clients.Values.First();host.SceneManager.AddConnectionToScene(owner,SceneManager.GetActiveScene());
        var couches=new CouchCarryController[3];
        var random=UnityEngine.Random.state;UnityEngine.Random.InitState(84123);
        for(int i=0;i<3;i++)
        {
            var instance=Object.Instantiate(prefab,new Vector3(i*4,3,0),Quaternion.identity);
            host.ServerManager.Spawn(instance);var couch=instance.GetComponent<CouchCarryController>();couches[i]=couch;
            couch.AssignDeliveryServer(801+i);couch.SetDepotTransportActiveServer(true);
            for(int tries=0;tries<120 && couch.ModelVariantIndex!=13+i;tries++)
            {couch.SelectDeliveryModelVariantServer(DeliveryTier.Medium);yield return null;}
            var visual=Visual(couch);
            Check(couch.ModelVariantIndex==13+i && visual!=null && visual.name==$"MediumCouch_{i+1:00}","Server random selection reaches Medium couch "+(i+1));
            var bounds=visual.GetComponent<CouchVisualBounds>().CollisionBounds;
            Check(Vector3.Distance(couch.GetComponent<BoxCollider>().size,bounds.size)<.001f &&
                couch.DeliveryId==801+i && couch.GetComponentsInChildren<CouchCarryPoint>(true).Length==4,
                "Medium couch "+(i+1)+" applies its saved collision envelope and retains delivery identity and grab points");
        }
        var rolls=new int[3];
        for(int i=0;i<90;i++)
        {
            couches[0].SelectDeliveryModelVariantServer(DeliveryTier.Medium);
            if(couches[0].ModelVariantIndex<13 || couches[0].ModelVariantIndex>=16)throw new Exception("Medium random roll escaped its pool");
            rolls[couches[0].ModelVariantIndex-13]++;yield return null;
        }
        Check(rolls.All(c=>c>0),"90 independent Medium rolls stay in the pool and reach every model: "+string.Join("/",rolls));
        UnityEngine.Random.state=random;
        remote=Manager("Medium couch independent late client",prefabs);yield return null;
        remote.TransportManager.Transport.SetClientAddress("127.0.0.1");remote.TransportManager.Transport.SetPort(7799);remote.ClientManager.StartConnection();
        until=Time.realtimeSinceStartup+20;
        while((!remote.IsClientStarted || host.ServerManager.Clients.Count<2) && Time.realtimeSinceStartup<until)yield return null;
        Check(remote.IsClientOnlyStarted && host.ServerManager.Clients.Count==2,"Independent late client connected");
        var lateOwner=host.ServerManager.Clients.Values.First(c=>c.ClientId!=owner.ClientId);
        host.SceneManager.AddConnectionToScene(lateOwner,SceneManager.GetActiveScene());
        until=Time.realtimeSinceStartup+15;
        while(couches.Any(c=>!remote.ClientManager.Objects.Spawned.ContainsKey(c.ObjectId)) && Time.realtimeSinceStartup<until)yield return null;
        for(int i=0;i<3;i++)
        {
            Check(remote.ClientManager.Objects.Spawned.ContainsKey(couches[i].ObjectId),"Late client received couch "+i);
            var replica=remote.ClientManager.Objects.Spawned[couches[i].ObjectId].GetComponent<CouchCarryController>();
            Check(replica.ModelVariantIndex==couches[i].ModelVariantIndex && Visual(replica)?.name==Visual(couches[i]).name &&
                Vector3.Distance(replica.GetComponent<BoxCollider>().size,couches[i].GetComponent<BoxCollider>().size)<.001f,
                "Late join reproduces Medium visual and collision bounds for couch "+i);
        }
        var first=couches[0];var client=remote.ClientManager.Objects.Spawned[first.ObjectId].GetComponent<CouchCarryController>();
        foreach(var tier in new[]{DeliveryTier.Hard,DeliveryTier.Easy,DeliveryTier.Medium})
        {
            first.SelectDeliveryModelVariantServer(tier);until=Time.realtimeSinceStartup+5;
            while((client.ModelVariantIndex!=first.ModelVariantIndex || Visual(client)?.name!=Visual(first)?.name) && Time.realtimeSinceStartup<until)yield return null;
            Check(client.ModelVariantIndex==first.ModelVariantIndex && Visual(client)?.name==Visual(first)?.name,
                tier+" variant changes replicate live (host="+first.ModelVariantIndex+"/"+Visual(first)?.name+", client="+client.ModelVariantIndex+"/"+Visual(client)?.name+")");
            Check(tier==DeliveryTier.Hard?first.ModelVariantIndex>=16 && first.ModelVariantIndex<19:tier==DeliveryTier.Easy?first.ModelVariantIndex>=3 && first.ModelVariantIndex<13:first.ModelVariantIndex>=13 && first.ModelVariantIndex<16,
                tier+" selection stays isolated after switching between tiers");
        }
        File.AppendAllText(Report,"COMPLETE: prefab assets, tier pools, server random selection, bounds, concurrent identities, independent late join and live variant replication.\n");
    }
}
