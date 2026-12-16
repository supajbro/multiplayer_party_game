using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CouchGuys.ProceduralGeneration;
using CouchGuys.Gameplay.Traffic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class AuthorTunnelFix
{
    const string Folder="Assets/_Project/Materials/Environment/Tunnel/";
    const string Prefab="Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_Tunnel.prefab";
    static void Check(bool ok,string text) { if(!ok) throw new Exception(text); Debug.Log("PASS: "+text); }
    public static void Run()
    {
        try { Author(); ValidateAndRender(); AssetDatabase.SaveAssets(); EditorApplication.Exit(0); }
        catch(Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
    static Mesh SaveMesh(string name,List<Vector3> vertices,List<int> triangles)
    {
        string path=Folder+name+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh) { mesh=new Mesh{name=name}; AssetDatabase.CreateAsset(mesh,path); }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); return mesh;
    }
    static void Quad(List<int> t,int a,int b,int c,int d) { t.AddRange(new[]{a,b,c,a,c,d}); }
    static Mesh ArchDisk()
    {
        var v=new List<Vector3>{new Vector3(0,2,0),new Vector3(-6.5f,-1,0),new Vector3(6.5f,-1,0)};
        for(int i=0;i<=24;i++) { float a=i*Mathf.PI/24; v.Add(new Vector3(6.5f*Mathf.Cos(a),3.4f+4.7f*Mathf.Sin(a),0)); }
        var t=new List<int>{0,1,2,0,2,3};
        for(int i=3;i<v.Count-1;i++) t.AddRange(new[]{0,i,i+1});
        t.AddRange(new[]{0,v.Count-1,1});
        return SaveMesh("TunnelDarknessArch",v,t);
    }
    static GameObject MeshChild(Transform parent,string name,Mesh mesh,Material mat)
    {
        var go=new GameObject(name); go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.AddComponent<MeshRenderer>(); r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off; return go;
    }
    static Material Dark(string name,float opacity,bool depth)
    {
        string path=Folder+name+".mat"; var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat) {mat=new Material(Shader.Find("Couch Guys/Tunnel Darkness"));AssetDatabase.CreateAsset(mat,path);}
        mat.SetColor("_BaseColor",new Color(.006f,.009f,.012f,1)); mat.SetFloat("_Opacity",opacity); mat.SetFloat("_ZWrite",depth?1:0); mat.renderQueue=depth?2000:3000; EditorUtility.SetDirty(mat); return mat;
    }
    static Material MountainGround()
    {
        const string path=Folder+"TunnelMountainGround.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat) {mat=new Material(Shader.Find("Couch Guys/Suburbs Mowed Lawn"));AssetDatabase.CreateAsset(mat,path);}
        var settings=AssetDatabase.LoadAssetAtPath<SuburbsGrassSettings>("Assets/_Project/Settings/Environment/SuburbsGrassSettings.asset");
        mat.SetColor("_BaseColor",settings.BaseGrassColour);
        mat.SetColor("_LightStripeColor",settings.LightStripeColour);mat.SetColor("_DarkStripeColor",settings.DarkStripeColour);
        mat.SetFloat("_StripeContrast",0);mat.SetFloat("_DetailStrength",settings.GrassDetailStrength);
        mat.SetTexture("_SurfaceDetail",settings.SurfaceDetail);mat.SetFloat("_DetailTileSize",settings.DetailTileSize);
        mat.SetFloat("_NormalStrength",settings.NormalStrength);mat.SetFloat("_ContactStrength",0);
        mat.SetColor("_VergeGreen",settings.WoodlandVerge.GroundGreen);mat.SetColor("_VergeDry",settings.WoodlandVerge.GroundDry);
        const string maskPath=Folder+"TunnelMountainGroundMask.asset";
        var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
        if(!mask) {mask=new Texture2D(1,1,TextureFormat.RGBA32,false,true);mask.SetPixel(0,0,Color.blue);mask.Apply();AssetDatabase.CreateAsset(mask,maskPath);}
        mat.SetTexture("_LawnMask",mask);EditorUtility.SetDirty(mat);return mat;
    }
    static void Author()
    {
        var root=PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            foreach(string name in new[]{"Traffic interior boundary","Mountain continuation"})
            {var old=root.transform.Find(name);if(old) Object.DestroyImmediate(old.gameObject);}
            var group=new GameObject("Traffic interior boundary");group.transform.SetParent(root.transform,false);
            // An extra saved entrance bay keeps the entire vehicle hidden even when its
            // route follower accepts the last waypoint a few metres before the centre.
            var firstBay=root.transform.Cast<Transform>().First(t=>t.name.StartsWith("Tunnel_Bay_3m"));
            if(!root.transform.Find("Extended entrance lining"))
            {
                var bay=Object.Instantiate(firstBay.gameObject,root.transform);bay.name="Extended entrance lining";
                bay.transform.localPosition=new Vector3(0,0,-7.5f);
            }
            foreach(var portal in root.transform.Cast<Transform>().Where(t=>t.name.StartsWith("Tunnel_Portal") && t.localPosition.z<0))
                portal.localPosition=new Vector3(0,0,-8.5f);
            var disk=ArchDisk();
            var cap=MeshChild(group.transform,"Opaque darkness - conceals traffic handoff",disk,Dark("TunnelOpaqueDarkness",1,true));
            cap.transform.localPosition=new Vector3(0,0,-7.15f);
            for(int i=0;i<5;i++)
            {
                var fade=MeshChild(group.transform,"Darkness fade "+(i+1),disk,Dark("TunnelDarknessFade"+(i+1),.07f+i*.055f,false));
                fade.transform.localPosition=new Vector3(0,0,-8.35f+i*.23f);
            }
            var wall=new GameObject("Player and cargo boundary - traffic passes"); wall.transform.SetParent(group.transform,false);
            wall.transform.localPosition=new Vector3(0,3,-7.9f);
            var box=wall.AddComponent<BoxCollider>(); box.size=new Vector3(13.2f,10,.45f);
            var barrier=wall.AddComponent<TunnelPlayerBarrier>();
            var so=new SerializedObject(barrier);so.FindProperty("m_barrier").objectReferenceValue=box;so.ApplyModifiedPropertiesWithoutUndo();
            so=new SerializedObject(root.GetComponent<TunnelGeometry>());so.FindProperty("m_trafficInterior").objectReferenceValue=group;so.ApplyModifiedPropertiesWithoutUndo();
            // A closed mantle replaces the shallow, isolated embankment. Its outer edges bury into terrain.
            var oldHill=root.transform.Find("Terrain transition");if(oldHill) oldHill.gameObject.SetActive(false);
            var hill=new GameObject("Mountain continuation");hill.transform.SetParent(root.transform,false);
            var v=new List<Vector3>();var rock=new List<int>();var grass=new List<int>();
            const int n=32;
            float[] widths={7.2f,13,34,39,46}; float[] heights={5.55f,7.6f,17,18,-9};
            float[] bases={3.4f,2.7f,-3,-4,-12}; float[] zs={-8.15f,-4,5,23,55};
            for(int row=0;row<5;row++) for(int i=0;i<=n;i++)
            {
                float a=i*Mathf.PI/n;
                float irregular=row==0?0:Mathf.Sin(a*7+row)*.6f*Mathf.Sin(a);
                v.Add(new Vector3(widths[row]*Mathf.Cos(a),bases[row]+heights[row]*Mathf.Sin(a)+irregular,zs[row]+(row==0?0:Mathf.Sin(a*3)*1.1f)));
            }
            for(int row=0;row<4;row++) for(int i=0;i<n;i++) {int a=row*(n+1)+i;Quad(row==0?rock:grass,a,a+1,a+n+2,a+n+1);}
            // Close the vertical shoulders down below the generated ground, with no open side views.
            for(int side=0;side<2;side++) for(int row=0;row<4;row++)
            {
                int a=row*(n+1)+(side==0?0:n),b=a+n+1,c=v.Count;
                // Buried toes flare outward/forward, creating a grassy slope rather than
                // a sheer slab beneath the entrance on the raised approach.
                float sign=side==0?1:-1;
                v.Add(new Vector3(v[a].x+sign*15,-24,v[a].z-12));v.Add(new Vector3(v[b].x+sign*15,-24,v[b].z-12));
                if(side==0) Quad(grass,a,b,c+1,c);else Quad(grass,b,a,c,c+1);
            }
            // Each saved submesh gets its own material and collider.
            var rockGo=MeshChild(hill.transform,"Rock collar and buried shoulders",SaveMesh("TunnelMountainRock",v,rock),AssetDatabase.LoadAssetAtPath<Material>(Folder+"Tunnel_Embankment.mat"));
            var grassMat=MountainGround();
            var grassGo=MeshChild(hill.transform,"Continuous grassy mountain",SaveMesh("TunnelMountainGrass",v,grass),grassMat);
            foreach(var go in new[]{rockGo,grassGo}) {go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.TwoSided;go.AddComponent<MeshCollider>().sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;}
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();
    }
    static void ValidateAndRender()
    {
        Directory.CreateDirectory("Screenshots");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var go=new GameObject("Suburbs validation");var generator=go.AddComponent<NeighbourhoodGenerator>();
        generator.ConfigureDecorative(AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset"));
        generator.Generate(12345);Physics.SyncTransforms();
        // This world-only capture does not exercise the depot's UI canvases.
        foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
        var tunnels=generator.GeneratedBorder.GetComponentsInChildren<TunnelGeometry>();
        foreach(var tunnel in tunnels)
        {
            bool summit=tunnel.name=="SummitRegionGateway";
            var interior=tunnel.transform.Find("Traffic interior boundary");
            Check(interior && interior.gameObject.activeSelf!=summit,"Interior state: "+tunnel.name);
        }
        var target=tunnels.First(t=>t.name.StartsWith("Boundary"));
        var blocker=target.GetComponentInChildren<TunnelPlayerBarrier>().GetComponent<BoxCollider>();
        // Exercise the same activation registration explicitly in this edit-mode batch.
        blocker.GetComponent<TunnelPlayerBarrier>().SendMessage("OnEnable");
        Check(!blocker.isTrigger,"Player boundary is a solid collider");
        var player=new GameObject("Temporary player collision probe");var controller=player.AddComponent<CharacterController>();
        player.transform.position=target.transform.TransformPoint(new Vector3(0,1,-11));Physics.SyncTransforms();
        controller.Move(target.transform.forward*5);Physics.SyncTransforms();
        Check(target.transform.InverseTransformPoint(player.transform.position).z < -7.9f,"CharacterController cannot cross the boundary"); Object.DestroyImmediate(player);
        var car=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/TrafficCar.prefab"));
        TunnelPlayerBarrier.AllowTraffic(car.transform);
        Check(car.GetComponentsInChildren<Collider>().All(c=>Physics.GetIgnoreCollision(blocker,c)),"Autonomous traffic colliders bypass the boundary");Object.DestroyImmediate(car);
        foreach(var mat in target.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials)) Check(mat && !ShaderUtil.ShaderHasError(mat.shader),"Tunnel material compiles: "+mat.name);
        Render(target,new Vector3(-14,6,-29),new Vector3(0,3,0),"Tunnel-Suburbs.png");
        var baseline=Render(target,new Vector3(0,2.2f,-19),new Vector3(0,3,-2),"Tunnel-Entrance.png");
        var sentinel=GameObject.CreatePrimitive(PrimitiveType.Cube);
        sentinel.name="Temporary bright traffic handoff probe";
        sentinel.transform.position=target.transform.TransformPoint(new Vector3(0,2,0));
        sentinel.transform.localScale=new Vector3(3,3,5);
        var probeMat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));probeMat.SetColor("_BaseColor",Color.magenta);
        sentinel.GetComponent<Renderer>().sharedMaterial=probeMat;sentinel.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
        var hidden=Render(target,new Vector3(0,2.2f,-19),new Vector3(0,3,-2),"Tunnel-OcclusionProbe.png");
        // Exclude the outer foliage, whose wind animation can move between camera renders.
        // The tunnel and the full projected probe lie inside this central image area.
        int changed=0;for(int i=0;i<baseline.Length;i++)
        {
            int x=i%1600;if(x<200 || x>=1400) continue;
            if(Mathf.Abs(baseline[i].r-hidden[i].r)+Mathf.Abs(baseline[i].g-hidden[i].g)+Mathf.Abs(baseline[i].b-hidden[i].b)>6) changed++;
        }
        Check(changed==0,"Opaque darkness completely hides a bright vehicle-sized handoff probe (tunnel-area changed pixels="+changed+")");
        Object.DestroyImmediate(sentinel);Object.DestroyImmediate(probeMat);
        Render(target,new Vector3(-25,16,-14),new Vector3(0,3,7),"Tunnel-Mountain.png");
        File.WriteAllText("Screenshots/Validation.txt","PASS: generated suburbs seed 12345, solid CharacterController barrier, traffic collision exemptions, summit transition preserved, shader compilation, three actual Unity views.\nPASS: bright vehicle-sized probe behind the opaque darkness produces zero changed pixels in the tunnel area; outer wind-animated foliage excluded.\nNo multiplayer session was run.");
    }
    static Color32[] Render(TunnelGeometry tunnel,Vector3 position,Vector3 look,string file)
    {
        var go=new GameObject("Batch screenshot camera");var camera=go.AddComponent<Camera>();
        camera.transform.position=tunnel.transform.TransformPoint(position);camera.transform.LookAt(tunnel.transform.TransformPoint(look));
        camera.fieldOfView=55;camera.nearClipPlane=.1f;camera.farClipPlane=1200;
        var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;var previous=RenderTexture.active;
        camera.Render();RenderTexture.active=rt;var texture=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);texture.Apply();File.WriteAllBytes("Screenshots/"+file,texture.EncodeToPNG());
        var pixels=texture.GetPixels32();
        RenderTexture.active=previous;camera.targetTexture=null;rt.Release();Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);
        return pixels;
    }
}
