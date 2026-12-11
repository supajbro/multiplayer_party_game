// Explicit batch review: inspect saved meshes and their actual vehicle mount poses.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Gameplay.Sled;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class HardCouchReview
{
    const string Out="Artifacts/HardCouches";
    static List<string> lines;
    static void Check(bool ok,string message) { if(!ok)throw new Exception(message);lines.Add("PASS: "+message); }
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Out);lines=new List<string>();
            ShaderUtil.allowAsyncCompilation=false;
            var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.68f,.71f,.78f);
            var sun=new GameObject("Studio key").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=2.2f;sun.transform.rotation=Quaternion.Euler(45,-30,0);
            var cam=new GameObject("Batch Camera").AddComponent<Camera>();cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.88f,.85f,.78f);cam.nearClipPlane=.01f;cam.farClipPlane=100;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.transform.localScale=Vector3.one*15;
            var floorMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));floorMat.color=new Color(.74f,.70f,.61f);floor.GetComponent<Renderer>().sharedMaterial=floorMat;
            var prefabs=Enumerable.Range(1,3).Select(i=>AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Couches/Hard/HardCouch_{i:00}.prefab")).ToArray();
            for(int i=0;i<3;i++)
            {
                var couch=Object.Instantiate(prefabs[i]);ForceLod(couch);
                var bounds=couch.GetComponent<CouchVisualBounds>().CollisionBounds;
                Check(bounds.size.x<=2.27f && bounds.size.z<=1.12f && bounds.size.y<=1.35f,$"{couch.name} vehicle envelope {bounds}");
                Capture(cam,$"Couch{i+1:00}-Front",new Vector3(-2.8f,1.9f,4.2f),new Vector3(0,.57f,0),1.25f);
                Capture(cam,$"Couch{i+1:00}-Rear",new Vector3(2.8f,1.9f,-4.2f),new Vector3(0,.57f,0),1.25f);
                Object.DestroyImmediate(couch);
            }
            foreach(string name in new[]{"Truck","ThiefGetawayTruck","Sled","MagneticHoverboard","ArmedMagneticHoverboard"})
            {
                var vehicle=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Vehicles/{name}.prefab"));ForceLod(vehicle);
                foreach(var behavior in vehicle.GetComponentsInChildren<MonoBehaviour>())behavior.enabled=false;
                var truck=vehicle.GetComponent<TruckController>();var sled=vehicle.GetComponent<SledController>();var board=vehicle.GetComponent<MagneticHoverboardController>();
                var mounts=new List<Transform>();
                if(truck!=null)for(int k=0;k<12;k++) {var point=truck.GetCargoPoint(k);if(point!=null)mounts.Add(point);}
                else if(sled!=null)for(int k=0;k<sled.CouchDockCount;k++)mounts.Add(sled.GetCouchDock(k));
                else if(board!=null && board.AllowsCouchMounting)mounts.Add(board.CouchAnchor);
                if(mounts.Count==0){lines.Add("INFO: "+name+" does not allow couch mounting.");Object.DestroyImmediate(vehicle);continue;}
                foreach(var r in vehicle.GetComponentsInChildren<Renderer>())if(r.name.Contains("LOD0") && (r.name.Contains("Cargo")||r.name.Contains("Door")||r.name.Contains("Deck")||r.name.Contains("Platform")))lines.Add("GEOMETRY: "+name+" "+r.name+" "+r.bounds);
                for(int cycle=0;cycle<3;cycle++)
                {
                var placed=new List<GameObject>();var worldBounds=new List<Bounds>();
                for(int k=0;k<mounts.Count;k++)
                {
                    var couch=Object.Instantiate(prefabs[(k+cycle)%3]);placed.Add(couch);ForceLod(couch);
                    var b=couch.GetComponent<CouchVisualBounds>().CollisionBounds;
                    // These are the runtime saved mount poses, not invented preview positions.
                    couch.transform.SetPositionAndRotation(mounts[k].position,mounts[k].rotation);
                    if(sled!=null)couch.transform.position+=mounts[k].rotation*new Vector3(-b.center.x,-b.min.y,-b.center.z);
                    Bounds wb=WorldBounds(couch);worldBounds.Add(wb);
                    if(name=="ThiefGetawayTruck")
                    {
                        var shell=vehicle.GetComponentsInChildren<Renderer>().Single(r=>r.name=="CargoBody_LOD0_Mesh").bounds;
                        Check(wb.min.x>shell.min.x+.18f && wb.max.x<shell.max.x-.18f && wb.min.z>shell.min.z+.18f && wb.max.z<shell.max.z-.18f && wb.max.y<shell.max.y-.18f,
                            $"{couch.name} remains inside the getaway truck shell with wall/roof clearance");
                    }
                    lines.Add($"MOUNT: {name} slot{k} {couch.name}: position={couch.transform.position}, rotation={couch.transform.eulerAngles}, mesh={wb}");
                    if(sled!=null)
                    {
                        var data=new SerializedObject(sled);var half=data.FindProperty("m_dockHalfExtents").vector2Value;
                        Check(b.size.x<=half.x*2-.015f && b.size.z<=half.y*2-.015f,$"{couch.name} fits {name} dock {k} with clearance");
                    }
                    // Check saved solid colliders at each cargo pose. Ignore chassis broad
                    // collision proxies enclosing hollow cargo space; list them explicitly.
                    var probe=couch.AddComponent<BoxCollider>();probe.center=b.center;probe.size=b.size;
                    Physics.SyncTransforms();
                    foreach(var hit in vehicle.GetComponentsInChildren<Collider>())
                    {
                        if(!hit.enabled||hit.isTrigger)continue;
                        bool penetrating=Physics.ComputePenetration(probe,couch.transform.position,couch.transform.rotation,hit,hit.transform.position,hit.transform.rotation,out var direction,out float distance) && distance>.015f;
                        Check(!penetrating,$"{name} slot{k} {couch.name} clears solid collider {hit.name} (penetration {distance:F4}m)");
                    }
                    Object.DestroyImmediate(probe);
                }
                for(int a=0;a<worldBounds.Count;a++)for(int b=a+1;b<worldBounds.Count;b++)
                {
                    var x=worldBounds[a];x.Expand(-.005f);Check(!x.Intersects(worldBounds[b]),$"{name} cargo slots {a}/{b} do not overlap");
                }
                var all=WorldBounds(vehicle);foreach(var c in placed)all.Encapsulate(WorldBounds(c));
                Capture(cam,name+$"-Loaded-{cycle+1}",all.center+new Vector3(8,8,-11),all.center,Mathf.Max(all.size.x,all.size.z)*.62f);
                // Close view includes every occupied dock while retaining the vehicle.
                if(worldBounds.Count>0)
                {var cargo=worldBounds[0];foreach(var b in worldBounds)cargo.Encapsulate(b);Capture(cam,name+$"-Cargo-{cycle+1}",cargo.center+new Vector3(5,6,-7),cargo.center,Mathf.Max(cargo.size.x,cargo.size.z)*.65f);}
                if(name=="ThiefGetawayTruck")
                {
                    var hidden=vehicle.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&(r.name.Contains("CargoBody")||r.name.Contains("RearCargoDoor")||r.name.Contains("StolenCouch")||r.name.Contains("YellowCargoStraps"))).ToArray();
                    foreach(var r in hidden)r.enabled=false;
                    Capture(cam,name+$"-Cutaway-{cycle+1}",all.center+new Vector3(8,6,-11),all.center,Mathf.Max(all.size.x,all.size.z)*.52f);
                    foreach(var r in hidden)r.enabled=true;
                }
                foreach(var c in placed)Object.DestroyImmediate(c);
                }
                Object.DestroyImmediate(vehicle);
            }
            File.WriteAllLines(Out+"/VehicleFit.txt",lines);EditorApplication.Exit(0);
        }
        catch(Exception e){if(lines!=null)File.WriteAllLines(Out+"/VehicleFit.txt",lines);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static Bounds WorldBounds(GameObject root)
    {
        var renderers=root.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy && !r.name.Contains("LOD1")&&!r.name.Contains("LOD2")).ToArray();
        var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);return b;
    }
    static void ForceLod(GameObject root){foreach(var lod in root.GetComponentsInChildren<LODGroup>())lod.ForceLOD(0);}
    static void Capture(Camera cam,string name,Vector3 position,Vector3 target,float size)
    {
        cam.transform.position=position;cam.transform.LookAt(target);cam.orthographicSize=size;
        var rt=new RenderTexture(1600,1100,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        // First-use URP shader variants must finish before the review image.
        Shader.WarmupAllShaders();cam.Render();RenderTexture.active=rt;
        var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes(Out+"/"+name+".png",image.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
    }
}
