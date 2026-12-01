#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Balloon;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.ProceduralGeneration;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEngine;

public sealed class BalloonBuddyNetworkProbe : MonoBehaviour
{
    NetworkManager server, client, late;
    string result = "";
    static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
    static NetworkManager Manager(string name, NetworkObject buddy, NetworkObject gun)
    {
        var go = new GameObject(name);go.SetActive(false);
        var tugboat = go.AddComponent<Tugboat>();tugboat.SetPort(28379);tugboat.SetClientAddress("127.0.0.1");
        var nm = go.AddComponent<NetworkManager>();
        typeof(NetworkManager).GetField("_persistence",Fields).SetValue(nm,NetworkManager.PersistenceType.AllowMultiple);
        typeof(NetworkManager).GetField("_dontDestroyOnLoad",Fields).SetValue(nm,false);
        var prefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();prefabs.AddObject(buddy);prefabs.AddObject(gun);
        nm.SpawnablePrefabs=prefabs;go.SetActive(true);return nm;
    }
    IEnumerator Start()
    {
        Application.runInBackground=true;
        var routine=Run();
        while(true)
        {
            object next=null;bool more=false;
            try {more=routine.MoveNext();if(more)next=routine.Current;}
            catch(Exception e){Finish(false,e.ToString());yield break;}
            if(!more)break;
            yield return next;
        }
        Finish(true,result);
    }
    IEnumerator Run()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Events/Balloon/BalloonBuddy.prefab").GetComponent<NetworkObject>();
        var gun=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/BalloonGun/BalloonGunPickup.prefab").GetComponent<NetworkObject>();
        server=Manager("Buddy test server",prefab,gun);server.ServerManager.StartConnection();
        yield return new WaitForSecondsRealtime(.5f);
        Check(server.IsServerStarted,"Server did not start");
        client=Manager("Buddy remote client",prefab,gun);client.ClientManager.StartConnection();
        yield return new WaitForSecondsRealtime(2f);
        Check(client.IsClientStarted && server.ServerManager.Clients.Count==1,"Remote client did not connect");
        var spawned=Instantiate(prefab,new Vector3(13,2,17),Quaternion.Euler(0,63,0));
        server.ServerManager.Spawn(spawned);
        yield return new WaitForSecondsRealtime(1.5f);
        var remote=client.ClientManager.Objects.Spawned.Values.Select(n=>n.GetComponent<BalloonBuddy>()).FirstOrDefault(n=>n!=null);
        Check(remote!=null && !remote.IsServerInitialized,"Remote buddy did not replicate");
        var authority=spawned.GetComponent<BalloonBuddy>();
        Check(Vector3.Distance(remote.transform.position,spawned.transform.position)<.1f,"Spawn position mismatch");
        Check(Quaternion.Angle(remote.transform.rotation,spawned.transform.rotation)<1f,"Spawn rotation mismatch");
        Physics.SyncTransforms();
        foreach(var c in spawned.GetComponentsInChildren<CapsuleCollider>())
            Check(c.bounds.size.magnitude>.15f && c.bounds.size.magnitude<3f,"Hurtbox world scale invalid: "+c.bounds.size);
        Check(remote.DanceStartedTick==authority.DanceStartedTick,"Dance start tick not synchronized");
        remote.ApplyDamageServer(10000);
        yield return null;
        Check(authority.IsAlive,"Client was able to kill buddy");
        var beforeLate=FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(p=>p.name.StartsWith("BalloonBuddyPop"));
        authority.ApplyDamageServer(10);
        Check(authority.IsAlive && Mathf.Abs(authority.CurrentHealth-40)<.01f,"Nonlethal health damage failed");
        authority.ApplyDamageServer(10000);authority.ApplyDamageServer(10000);
        var immediateDrop=server.ServerManager.Objects.Spawned.Values.First(n=>n.GetComponent<WeaponPickup>()!=null);
        Check(Vector3.Distance(immediateDrop.transform.position,new Vector3(13,2.35f,17))<.02f,"Gun did not drop at death position");
        yield return new WaitForSecondsRealtime(.15f);
        int pops=FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(p=>p.name.StartsWith("BalloonBuddyPop"));
        Check(pops==beforeLate+1,"Expected one pop on the remote client, saw "+pops);
        yield return new WaitForSecondsRealtime(.8f);
        Check(!server.ServerManager.Objects.Spawned.Values.Any(n=>n.GetComponent<BalloonBuddy>()!=null),"Server buddy not despawned");
        Check(!client.ClientManager.Objects.Spawned.Values.Any(n=>n.GetComponent<BalloonBuddy>()!=null),"Remote buddy not despawned");
        var drops=server.ServerManager.Objects.Spawned.Values.Where(n=>n.GetComponent<WeaponPickup>()!=null).ToArray();
        Check(drops.Length==1,"Death did not spawn exactly one pickup");
        Check(client.ClientManager.Objects.Spawned.Values.Count(n=>n.GetComponent<WeaponPickup>()!=null)==1,"Remote drop missing");
        // Add a late joiner after the death event. It should receive the persistent drop only.
        late=Manager("Buddy late client",prefab,gun);late.ClientManager.StartConnection();
        yield return new WaitForSecondsRealtime(2f);
        Check(late.IsClientStarted && server.ServerManager.Clients.Count==2,"Late client did not connect");
        Check(late.ClientManager.Objects.Spawned.Values.Count(n=>n.GetComponent<WeaponPickup>()!=null)==1,"Late client did not receive gun");
        Check(!late.ClientManager.Objects.Spawned.Values.Any(n=>n.GetComponent<BalloonBuddy>()!=null),"Late client received dead buddy");
        Check(!FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Any(p=>p.name.StartsWith("BalloonBuddyPop")),"Late join replayed pop");
        // Exercise the actual interval, clearance, cap and region-cleanup code on flat
        // generated-region bounds. The generator is disabled; no scene regeneration.
        var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="Buddy spawn test ground";
        ground.transform.position=new Vector3(0,-.1f,100);ground.transform.localScale=new Vector3(220,.2f,120);
        var region=new GameObject("Buddy spawn test suburbs");var generator=region.AddComponent<NeighbourhoodGenerator>();generator.enabled=false;
        typeof(NeighbourhoodGenerator).GetField("m_elevationEnabled",Fields).SetValue(generator,false);
        typeof(NeighbourhoodGenerator).GetField("<IsGenerationReady>k__BackingField",Fields).SetValue(generator,true);
        var bounds=new Bounds(new Vector3(0,0,100),new Vector3(200,10,100));
        typeof(NeighbourhoodGenerator).GetField("<PlayableWorldBounds>k__BackingField",Fields).SetValue(generator,bounds);
        var spawnerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Events/Balloon/BalloonBuddySpawner.prefab");
        var spawner=Instantiate(spawnerPrefab,region.transform).GetComponent<BalloonBuddySpawner>();
        var settings=Instantiate(AssetDatabase.LoadAssetAtPath<BalloonBuddySettings>("Assets/_Project/Settings/Gameplay/BalloonBuddySettings.asset"));
        settings.SpawnIntervalSeconds=Vector2.one;settings.MinimumPlayerDistance=0;settings.RetrySeconds=1;settings.PositionAttempts=128;
        typeof(BalloonBuddySpawner).GetField("m_settings",Fields).SetValue(spawner,settings);
        Physics.SyncTransforms();
        yield return new WaitForSecondsRealtime(.3f);
        Check(spawner.ActiveCount==0,"Spawner skipped initial interval");
        yield return new WaitForSecondsRealtime(2.2f);
        Check(spawner.ActiveCount==1,"Timed edge spawn failed");
        var edgeBuddy=server.ServerManager.Objects.Spawned.Values.First(n=>n.GetComponent<BalloonBuddy>()!=null);
        Vector3 edgePosition=edgeBuddy.transform.position;
        float edgeDistance=Mathf.Min(edgePosition.x-bounds.min.x,bounds.max.x-edgePosition.x,edgePosition.z-bounds.min.z,bounds.max.z-edgePosition.z);
        Check(edgeDistance>=4.99f && edgeDistance<=17.01f,"Actual spawn outside edge band");
        yield return new WaitForSecondsRealtime(1.3f);
        Check(spawner.ActiveCount==1,"Spawner exceeded cap");
        int dropCount=server.ServerManager.Objects.Spawned.Values.Count(n=>n.GetComponent<WeaponPickup>()!=null);
        typeof(BalloonBuddySpawner).GetMethod("ClearRegion",Fields).Invoke(spawner,new object[]{generator});
        settings.SpawningEnabled=false;
        yield return new WaitForSecondsRealtime(.5f);
        Check(!server.ServerManager.Objects.Spawned.Values.Any(n=>n.GetComponent<BalloonBuddy>()!=null),"Region clear left buddy alive");
        Check(server.ServerManager.Objects.Spawned.Values.Count(n=>n.GetComponent<WeaponPickup>()!=null)==dropCount,"Region clear incorrectly rewarded a gun");
        result="PASS: dedicated server + remote client + late joiner over Tugboat. Synchronized spawn/rotation/dance tick; client damage rejected; valid hurtbox scales; nonlethal damage; exactly one server gun drop at death position and client pop after duplicate lethal hits; replicated despawn; late join receives gun without dead buddy or pop replay. Actual timed edge spawn, initial delay, active cap and region cleanup without reward passed.";
    }
    void Finish(bool success,string message)
    {
        File.WriteAllText("BalloonBuddyNetworkResult.txt",message+"\n");
        if(!success)Debug.LogError(message);else Debug.Log(message);
        if(late!=null)late.ClientManager.StopConnection();if(client!=null)client.ClientManager.StopConnection();
        if(server!=null)server.ServerManager.StopConnection(true);
        EditorApplication.UnlockReloadAssemblies();
        EditorApplication.Exit(success?0:1);
    }
}
#endif
