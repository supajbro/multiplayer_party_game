using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class AuthorSummitTunnel
{
    const string Prefab="Assets/_Project/Prefabs/Environment/Tunnel/CouchGuys_SummitTunnel.prefab";
    const string Art="Assets/_Project/Materials/Environment/Tunnel/";
    const string Models="Assets/_Project/Models/Environment/Tunnel/";
    const float Start=-6,End=114;
    static void Check(bool ok,string message) {if(!ok) throw new Exception(message);Debug.Log("PASS: "+message);}
    public static void Run()
    {
        try {Author();ValidateAndRender();AssetDatabase.SaveAssets();EditorApplication.Exit(0);}
        catch(Exception e) {Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Reference(Object target,string field,Object value)
    {var so=new SerializedObject(target);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static Mesh Mesh(string name,List<Vector3> v,List<int> t)
    {
        string path=Models+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh) {mesh=new Mesh{name=name};AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear();mesh.SetVertices(v);mesh.SetTriangles(t,0);
        mesh.SetUVs(0,v.Select(p=>new Vector2(p.x/8,p.z/10)).ToList());
        mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
    }
    static void Quad(List<int> t,int a,int b,int c,int d) {t.AddRange(new[]{a,b,c,a,c,d});}
    static void RoadQuad(List<Vector3> v,List<int> t,float left,float right,float front,float back,float y)
    {int i=v.Count;v.AddRange(new[]{new Vector3(left,y,front),new Vector3(left,y,back),new Vector3(right,y,back),new Vector3(right,y,front)});Quad(t,i,i+1,i+2,i+3);}
    static GameObject MeshObject(Transform parent,string name,Mesh mesh,Material mat,bool collider)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
        if(collider) go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
    }
    static void Module(Transform parent,string model,Vector3 position,float yaw)
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Models+model+".fbx");
        var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,parent);
        go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
        string[] materials={"Tunnel_Concrete","Tunnel_Interior","Tunnel_Yellow","Tunnel_Dark","Tunnel_Light"};
        foreach(var r in go.GetComponentsInChildren<MeshRenderer>())
            r.sharedMaterials=r.sharedMaterials.Select(m=>AssetDatabase.LoadAssetAtPath<Material>(Art+materials.First(n=>m.name.StartsWith(n,StringComparison.Ordinal))+".mat")).ToArray();
        foreach(var f in go.GetComponentsInChildren<MeshFilter>()) go.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
    }
    static void Author()
    {
        var root=new GameObject("CouchGuys_SummitTunnel_120m");
        try
        {
            var geometry=root.AddComponent<SummitTunnelGeometry>();
            var lining=new GameObject("Forty saved 3m lining bays");lining.transform.SetParent(root.transform,false);
            for(int i=0;i<40;i++) Module(lining.transform,"Tunnel_Bay_3m",new Vector3(0,0,Start+1.5f+i*3),0);
            Module(root.transform,"Tunnel_Portal",new Vector3(0,0,Start+.5f),0);
            Module(root.transform,"Tunnel_Portal",new Vector3(0,0,End-.5f),180);
            for(float z=Start+5;z<End;z+=9)
            {
                var lightObject=new GameObject("Warm ceiling light "+z);lightObject.transform.SetParent(root.transform,false);
                lightObject.transform.localPosition=new Vector3(0,7.35f,z);var light=lightObject.AddComponent<Light>();
                light.type=LightType.Point;light.color=new Color(1,.84f,.55f);light.intensity=2;light.range=10;light.shadows=LightShadows.None;
            }
            var v=new List<Vector3>();var t=new List<int>();
            for(float z=Start;z<End;z+=10) RoadQuad(v,t,-4,4,z,Mathf.Min(End,z+10),.055f);
            MeshObject(root.transform,"RoadSurface_Summit_Full120m",Mesh("SummitTunnelRoadSurface",v,t),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Environment/SuburbsConcept/SuburbsRoughAsphalt.mat"),true);
            v=new List<Vector3>();t=new List<int>();
            RoadQuad(v,t,-6.5f,-4,Start,End,.055f);RoadQuad(v,t,4,6.5f,Start,End,.055f);
            MeshObject(root.transform,"RoadSurface_Summit_ConcreteShoulders",Mesh("SummitTunnelRoadShoulders",v,t),
                AssetDatabase.LoadAssetAtPath<Material>(Art+"Tunnel_Interior.mat"),true);
            v=new List<Vector3>();t=new List<int>();
            foreach(float x in new[]{-3.8f,3.8f}) RoadQuad(v,t,x-.07f,x+.07f,Start,End,.066f);
            for(float z=Start+2;z<End;z+=7.5f) RoadQuad(v,t,-.07f,.07f,z,Mathf.Min(End,z+2.5f),.066f);
            MeshObject(root.transform,"Road markings - continuous edges and dashed centre",Mesh("SummitTunnelRoadMarkings",v,t),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Toon/Generated/Roads_M_Road_WhitePaint_f031eda2_643939160564742568.mat"),false);
            Mountain(root.transform);
            var triggerObject=new GameObject("Summit transition near far end");triggerObject.transform.SetParent(root.transform,false);
            triggerObject.transform.localPosition=new Vector3(0,3.2f,108);
            var volume=triggerObject.AddComponent<BoxCollider>();volume.isTrigger=true;volume.size=new Vector3(9.6f,6.4f,6);
            var trigger=triggerObject.AddComponent<RegionTransitionTrigger>();trigger.Initialise("countryside");
            Reference(geometry,"m_transition",trigger);Reference(geometry,"m_transitionVolume",volume);
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);
        }
        finally {Object.DestroyImmediate(root);}
        var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        foreach(string path in new[]{"Assets/_Project/Settings/Regions/Region_Suburbs.asset","Assets/_Project/Resources/Region_Suburbs_Menu.asset"})
        {
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>(path);var so=new SerializedObject(region);
            so.FindProperty("m_border.SummitGatewayPrefab").objectReferenceValue=saved;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(region);
        }
        AssetDatabase.SaveAssets();
    }
    static void Mountain(Transform parent)
    {
        var v=new List<Vector3>();var rock=new List<int>();var grass=new List<int>();const int n=32;
        float[] widths={7.2f,13,34,38,38,38,48};float[] heights={5.55f,7.6f,17,18,18,17,-10};
        float[] bases={3.4f,2.7f,-3,-4,-4,-3,-12};float[] depths={-5.15f,-1,10,48,88,119,158};
        for(int row=0;row<widths.Length;row++) for(int i=0;i<=n;i++)
        {
            float a=i*Mathf.PI/n;float irregular=row==0?0:Mathf.Sin(a*7+row)*.6f*Mathf.Sin(a);
            v.Add(new Vector3(widths[row]*Mathf.Cos(a),bases[row]+heights[row]*Mathf.Sin(a)+irregular,depths[row]));
        }
        for(int row=0;row<widths.Length-1;row++) for(int i=0;i<n;i++) {int a=row*(n+1)+i;Quad(row==0?rock:grass,a,a+1,a+n+2,a+n+1);}
        for(int side=0;side<2;side++) for(int row=0;row<widths.Length-1;row++)
        {
            int a=row*(n+1)+(side==0?0:n),b=a+n+1,c=v.Count;float sign=side==0?1:-1;
            v.Add(new Vector3(v[a].x+sign*15,-24,v[a].z-12));v.Add(new Vector3(v[b].x+sign*15,-24,v[b].z-12));
            if(side==0) Quad(grass,a,b,c+1,c);else Quad(grass,b,a,c,c+1);
        }
        MeshObject(parent,"Summit rock entrance collar",Mesh("SummitTunnelMountainRock",v,rock),AssetDatabase.LoadAssetAtPath<Material>(Art+"Tunnel_Embankment.mat"),true);
        MeshObject(parent,"Summit mountain - covers the entire long tunnel",Mesh("SummitTunnelMountainGrass",v,grass),AssetDatabase.LoadAssetAtPath<Material>(Art+"TunnelMountainGround.mat"),true);
    }
    static void ValidateAndRender()
    {
        Directory.CreateDirectory("SummitScreenshots");EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var go=new GameObject("Summit validation");var generator=go.AddComponent<NeighbourhoodGenerator>();
        var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");
        generator.ConfigureDecorative(region);generator.Generate(12345);Physics.SyncTransforms();
        foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
        var summit=generator.GeneratedBorder.GetComponentInChildren<SummitTunnelGeometry>();
        Check(summit && Mathf.Approximately(summit.Length,120),"Separate summit prefab is 120 metres long");
        Check(generator.GeneratedBorder.GetComponentsInChildren<TunnelGeometry>().Length==generator.TrafficRoadPortals.Count,"Lower traffic tunnels retain their existing prefab");
        Check(summit.GetComponentsInChildren<TunnelPlayerBarrier>(true).Length==0,"Summit has no traffic-tunnel player barrier or darkness cap");
        Check(summit.GetComponentsInChildren<MeshCollider>().Length>=43,"Saved lining, mountain and road colliders exist");
        int count=0;
        for(float z=Start+.25f;z<End;z+=1) foreach(float x in new[]{-3f,0f,3f})
        {
            var origin=summit.transform.TransformPoint(new Vector3(x,3,z));
            var hits=Physics.RaycastAll(origin,-summit.transform.up,4,~0,QueryTriggerInteraction.Ignore);
            CheckSilent(hits.Any(h=>h.collider.name=="RoadSurface_Summit_Full120m"),"Missing saved road at "+x+","+z);count++;
        }
        Check(true,"Continuous saved road collision across all 120m: "+count+" lane samples");
        for(float z=Start+.25f;z<End;z+=1) foreach(float x in new[]{-5.7f,5.7f})
        {
            var hits=Physics.RaycastAll(summit.transform.TransformPoint(new Vector3(x,3,z)),-summit.transform.up,4,~0,QueryTriggerInteraction.Ignore);
            CheckSilent(hits.Any(h=>h.collider.name=="RoadSurface_Summit_ConcreteShoulders"),"Missing tunnel shoulder floor at "+x+","+z);
        }
        Check(true,"Both concrete shoulders close the floor for all 120m: 240 samples");
        for(float z=Start+1;z<End;z+=3)
        {
            var center=summit.transform.TransformPoint(new Vector3(0,2.5f,z));
            var hits=Physics.OverlapBox(center,new Vector3(1.7f,1.9f,1),summit.transform.rotation,~0,QueryTriggerInteraction.Ignore);
            CheckSilent(!hits.Any(c=>c.transform.IsChildOf(summit.transform)),"Truck-sized clearance obstructed at "+z);
        }
        Check(true,"Truck-sized clearance throughout the full summit tunnel");
        var trigger=summit.GetComponentInChildren<RegionTransitionTrigger>();
        Check(trigger && trigger.transform.localPosition.z>100 && trigger.DestinationRegionId=="countryside","Region transition moved to 108m near far end");
        var recovery=generator.GeneratedBorder.GetComponent<NeighbourhoodOutOfBoundsRecovery>();
        var bounds=(Rect)typeof(NeighbourhoodOutOfBoundsRecovery).GetField("m_localBounds",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(recovery);
        var farLocal=generator.GeneratedBorder.transform.InverseTransformPoint(summit.transform.TransformPoint(new Vector3(0,0,End)));
        Check(bounds.Contains(new Vector2(farLocal.x,farLocal.z)),"Recovery bounds include the far end of the long tunnel");
        foreach(var mat in summit.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Distinct())
            CheckSilent(mat && !ShaderUtil.ShaderHasError(mat.shader),"Invalid summit material");
        Check(true,"All summit materials compile");
        Render(summit,new Vector3(-17,7,-33),new Vector3(0,3,8),"Summit-Entrance.png");
        Render(summit,new Vector3(1.7f,2.4f,-2),new Vector3(0,2.4f,100),"Summit-LongInterior.png");
        Render(summit,new Vector3(-95,65,42),new Vector3(0,0,56),"Summit-FullLength.png");
        File.WriteAllText("SummitScreenshots/Validation.txt","PASS: summit-only 120m saved prefab; full-length saved asphalt, markings and concrete shoulders; 360 road collision samples and 240 shoulder samples; truck clearance; transition at 108m; recovery bounds cover far end; shaders compile.\nActual Unity renders: entrance, long interior, elevated full length.\nNo multiplayer session or driven vehicle play-mode test was run.");
    }
    static void CheckSilent(bool ok,string message) {if(!ok) throw new Exception(message);}
    static void Render(SummitTunnelGeometry tunnel,Vector3 position,Vector3 look,string file)
    {
        var go=new GameObject("Summit batch camera");var camera=go.AddComponent<Camera>();
        camera.transform.position=tunnel.transform.TransformPoint(position);camera.transform.LookAt(tunnel.transform.TransformPoint(look));
        camera.fieldOfView=60;camera.nearClipPlane=.1f;camera.farClipPlane=1600;
        var rt=new RenderTexture(1600,1000,24);var previous=RenderTexture.active;camera.targetTexture=rt;
        camera.Render();RenderTexture.active=rt;var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();File.WriteAllBytes("SummitScreenshots/"+file,image.EncodeToPNG());
        RenderTexture.active=previous;camera.targetTexture=null;rt.Release();Object.DestroyImmediate(image);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);
    }
}
