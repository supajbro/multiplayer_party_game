using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Weapons;
using UnityEngine.UI;
using CouchGuys.Player;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using FishNet.Managing.Transporting;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Server-authoritative regression probe in an isolated batch project. Does not edit assets.
[InitializeOnLoad]
public static class ValidateMountedPlayerProtection
{
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const string Report = "Logs/MountedPlayerProtection.txt";
    static IEnumerator probe;
    static double deadline;
    static ValidateMountedPlayerProtection()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("MountedProtection", false)) return;
            SessionState.SetBool("MountedProtection", false);
            probe = Probe(); deadline = EditorApplication.timeSinceStartup + 60;
            EditorApplication.update += Tick;
        };
    }
    public static void Run()
    {
        Directory.CreateDirectory("Logs"); File.WriteAllText(Report,"Mounted player server damage regression\n");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool("MountedProtection",true); EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
            if (probe.MoveNext()) return;
            File.AppendAllText(Report,"SUCCESS\n"); EditorApplication.update -= Tick; EditorApplication.Exit(0);
        }
        catch(Exception e)
        {
            File.AppendAllText(Report,"FAIL: "+e+"\n"); Debug.LogException(e);
            EditorApplication.update -= Tick; EditorApplication.Exit(1);
        }
    }
    static void Check(bool condition,string message)
    {
        if(!condition) throw new Exception(message);
        File.AppendAllText(Report,"PASS: "+message+"\n");
    }
    static object Call(object target,string name,params object[] args) => target.GetType().GetMethod(name,Fields).Invoke(target,args);
    static void Sync(object target,string name,object value)
    {
        object field=target.GetType().GetField(name,Fields).GetValue(target);
        field.GetType().GetProperty("Value").SetValue(field,value);
    }
    static IEnumerator Probe()
    {
        var playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var truckPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Truck.prefab");
        var boardPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab");
        Check(playerPrefab && truckPrefab && boardPrefab,"Saved player, truck and hoverboard prefabs load");
        var registry=ScriptableObject.CreateInstance<SinglePrefabObjects>();
        foreach(var prefab in new[]{playerPrefab,truckPrefab,boardPrefab}) registry.AddObject(prefab.GetComponent<NetworkObject>(),true);
        // The game installs a bootstrap automatically on Play mode entry. Replace it only in this fixture.
        foreach(var old in Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var boot=new GameObject("Mounted protection test server"); boot.SetActive(false);
        var server=boot.AddComponent<NetworkManager>(); server.SpawnablePrefabs=registry;
        var transport=boot.AddComponent<Tugboat>();
        var transportManager=boot.GetComponent<TransportManager>() ?? boot.AddComponent<TransportManager>();
        transportManager.Transport=transport; boot.SetActive(true);
        yield return null;
        server.TransportManager.Transport.SetPort(17923); server.ServerManager.StartConnection();
        float until=Time.realtimeSinceStartup+15;
        while(!server.IsServerStarted && Time.realtimeSinceStartup<until) yield return null;
        Check(server.IsServerStarted,"FishNet authoritative server starts");
        GameObject Spawn(GameObject prefab,int offset)
        {
            var obj=Object.Instantiate(prefab,new Vector3(12000+offset,100,12000),Quaternion.identity);
            // No owner/input/AI/collision simulation is needed for synchronous damage tests.
            foreach(var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                if(behaviour is not NetworkObject) behaviour.enabled=false;
            foreach(var body in obj.GetComponentsInChildren<Rigidbody>()) body.isKinematic=true;
            server.ServerManager.Spawn(obj); return obj;
        }
        var player=Spawn(playerPrefab,0); var truck=Spawn(truckPrefab,30).GetComponent<TruckController>();
        var board=Spawn(boardPrefab,60).GetComponent<MagneticHoverboardController>();
        var health=player.GetComponent<PlayerHealth>(); var interactor=player.GetComponent<PlayerTruckInteractor>();
        var hoverboard=player.GetComponent<PlayerHoverboardInteractor>();
        Check(health.IsServerInitialized && truck.IsServerInitialized && board.IsServerInitialized,"Real network behaviours are server initialized");
        int damageEvents=0; health.HealthChanged += (_,_) => damageEvents++;
        void ResetHealth()
        {
            Sync(health,"m_currentHealth",health.MaximumHealth); Sync(health,"m_knockedDown",false);
            Sync(health,"m_returningToRing",false); damageEvents=0;
        }
        var hits=new (string,Action)[]
        {
            ("ordinary lethal damage",()=>health.ApplyDamageServer(health.MaximumHealth*3,Vector3.forward,10)),
            ("full knockback damage",()=>health.ApplyDamageWithFullKnockbackServer(health.MaximumHealth*3,Vector3.forward,10)),
            ("explosion",()=>health.ApplyExplosionDamageServer(health.MaximumHealth*3,Vector3.forward,10,5)),
            ("bat hit",()=>health.ApplyBatImpactServer(health.MaximumHealth*3,Vector3.forward,10,5)),
            ("zero-damage bat launch",()=>health.ApplyBatImpactServer(0,Vector3.forward,10,5)),
            ("vehicle collision",()=>health.ApplyVehicleImpactServer(health.MaximumHealth*3,Vector3.forward,10,5,true)),
            ("zero-damage vehicle push",()=>health.ApplyVehicleImpactServer(0,Vector3.forward,10,5,true)),
            ("forced dispatcher knockdown",()=>Call(health,"ApplyDispatcherRetaliationServer",Vector3.forward,10f))
        };
        void Protected(string context)
        {
            ResetHealth();
            foreach(var hit in hits)
            {
                hit.Item2();
                Check(health.CurrentHealth==health.MaximumHealth && health.IsAlive && !health.IsKnockedDown && !health.HasPendingRespawn,
                    context+": blocks "+hit.Item1+" without death, knockdown or respawn");
            }
            Check(damageEvents==0,context+": no health-change feedback emitted");
            Check(!(bool)Call(health,"TryClaimEnemyGrappleServer",2f),context+": enemy grapple cannot claim mounted player");
        }
        // Set the server's replicated mount state directly to isolate health protection from entry distance/input.
        for(int seat=0;seat<4;seat++)
        {
            Sync(interactor,"m_currentSeatIndex",seat); Sync(interactor,"m_currentTruckObject",truck.NetworkObject);
            Check(interactor.CurrentTruck==truck,"Truck seat "+seat+": replicated mount resolves");
            Protected("Truck seat "+seat);
            Check(interactor.CurrentTruck==truck,"Truck seat "+seat+": attacks do not eject occupant");
        }
        float truckBefore=truck.Health; truck.ApplyBulletDamageServer(10);
        Check(truck.Health<truckBefore && health.CurrentHealth==health.MaximumHealth,"Truck still takes damage while occupants remain protected");
        Sync(interactor,"m_currentTruckObject",null);
        Sync(hoverboard,"m_board",board.NetworkObject);
        Check(hoverboard.IsMounted,"Hoverboard replicated mount resolves"); Protected("Hoverboard driver");
        float boardBefore=board.Health; Call(board,"ApplyBulletDamageServer",10f,null);
        Check(board.Health<boardBefore && health.CurrentHealth==health.MaximumHealth && hoverboard.IsMounted,"Board still takes damage without injuring or unmounting its driver");
        // Exercise the production HUD binding with actual synchronized board health changes.
        var view=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab")).GetComponent<PlayerWeaponHudView>();
        var hud=player.GetComponent<PlayerWeaponHud>();
        hud.GetType().GetField("m_view",Fields).SetValue(hud,view);
        Call(hud,"RefreshMountedVehicle");
        var panel=(GameObject)view.GetType().GetField("m_truckHealthPanel",Fields).GetValue(view);
        var bar=(PlayerStatusBar)view.GetType().GetField("m_truckHealthBar",Fields).GetValue(view);
        var fill=(Image)bar.GetType().GetField("m_fill",Fields).GetValue(bar);
        Check(panel.activeSelf && Mathf.Approximately(fill.fillAmount,board.HealthFraction),"Hoverboard HUD initializes from current synchronized health");
        Sync(board,"m_health",board.Settings.MaximumHealth*.1f);
        Check(Mathf.Approximately(fill.fillAmount,.1f),"Hoverboard health event updates saved HUD without polling");
        var warning=(GameObject)view.GetType().GetField("m_truckCriticalWarning",Fields).GetValue(view);
        Check(warning.activeSelf,"Hoverboard critical warning appears after damage");
        var nextBoard=Spawn(boardPrefab,90).GetComponent<MagneticHoverboardController>();
        Sync(hoverboard,"m_board",nextBoard.NetworkObject); Call(hud,"RefreshMountedVehicle");
        Check(Mathf.Approximately(fill.fillAmount,1f) && !warning.activeSelf,"Switching hoverboards resets health and warning immediately");
        Sync(board,"m_health",board.Settings.MaximumHealth*.05f);
        Check(Mathf.Approximately(fill.fillAmount,1f),"Old hoverboard events no longer change the HUD");
        Sync(hoverboard,"m_board",null); Call(hud,"RefreshMountedVehicle");
        Check(!panel.activeSelf,"Hoverboard dismount hides vehicle health");
        Sync(interactor,"m_currentTruckObject",truck.NetworkObject); Call(hud,"RefreshMountedVehicle");
        Check(panel.activeSelf && Mathf.Approximately(fill.fillAmount,truck.HealthFraction),"Switching to truck preserves the shared HUD behavior");
        Call(hud,"ReleaseHud"); Sync(nextBoard,"m_health",nextBoard.Settings.MaximumHealth*.1f);
        Check(hud.View==null,"HUD release clears the view and subscriptions");
        foreach(var vehicle in new object[]{truck,nextBoard})
        {
            var listeners=(Action)vehicle.GetType().GetField("HealthChanged",Fields).GetValue(vehicle);
            Check(listeners==null || !listeners.GetInvocationList().Any(d=>ReferenceEquals(d.Target,hud)),"Released HUD is unsubscribed from "+vehicle.GetType().Name);
        }
        Sync(interactor,"m_currentTruckObject",null);
        Sync(hoverboard,"m_board",null); ResetHealth();
        health.ApplyDamageServer(1,Vector3.forward,0);
        Check(health.CurrentHealth==health.MaximumHealth-1 && !health.IsKnockedDown,"Dismount immediately restores ordinary damage");
        ResetHealth(); health.ApplyDamageWithFullKnockbackServer(health.MaximumHealth*.3f,Vector3.forward,1);
        Check(health.IsKnockedDown && health.IsAlive,"On-foot severe hits still knock down");
        ResetHealth(); health.ApplyDamageServer(health.MaximumHealth*3,Vector3.forward,1);
        Check(!health.IsAlive && health.IsKnockedDown,"On-foot lethal hits still down the player");
        server.ServerManager.StopConnection(false);
    }
}
