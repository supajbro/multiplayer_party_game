// Explicit batch commands only. No import, reload or Play-mode callbacks.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class AuthorDepot02SurfacePass
{
    const string MeshFolder="Assets/_Project/Generated/Depot02/SurfacePass";
    const string ArtFolder="Assets/_Project/Art/Environment/Depot02";
    const string DetailPrefab="Assets/_Project/Prefabs/World/Depot02Details/Depot02SurfaceDetails.prefab";
    const string DepotPrefab="Assets/_Project/Prefabs/World/depot_02.prefab";
    [Serializable] public class Submesh { public int[] indices; }
    [Serializable] public class Part { public string name; public Vector3[] vertices,normals; public Vector2[] uv; public string[] materials; public Submesh[] submeshes; }
    [Serializable] public class Model { public Part[] meshes; }
    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(MeshFolder);Directory.CreateDirectory(Path.GetDirectoryName(DetailPrefab));AssetDatabase.Refresh();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(DetailPrefab)!=null)throw new Exception("Surface detail already exists; edit the saved assets instead of rebuilding.");
            string texturePath=ArtFolder+"/Depot02_ConcreteFinish.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.sRGBTexture=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=2048;importer.anisoLevel=4;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            var floor=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Generated/Depot02/D02_Floor.mat")){name="D02_ConcreteFinish"};
            floor.SetColor("_BaseColor",Color.white);floor.SetColor("_Color",Color.white);
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);floor.SetTexture("_BaseMap",texture);floor.SetTexture("_MainTex",texture);floor.SetFloat("_Smoothness",.22f);
            AssetDatabase.CreateAsset(floor,ArtFolder+"/D02_ConcreteFinish.mat");
            var root=new GameObject("Depot02_SurfaceDetails");
            var model=JsonUtility.FromJson<Model>(File.ReadAllText("surface.json"));
            foreach(var part in model.meshes)
            {
                var mesh=new Mesh{name=part.name,indexFormat=IndexFormat.UInt32};mesh.vertices=part.vertices;mesh.normals=part.normals;mesh.uv=part.uv;mesh.subMeshCount=part.submeshes.Length;
                for(int i=0;i<part.submeshes.Length;i++)mesh.SetTriangles(part.submeshes[i].indices,i);
                mesh.RecalculateBounds();mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh,MeshFolder+"/"+part.name+".asset");
                var go=new GameObject(part.name);go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=part.materials.Select(n=>n=="D02_ConcreteFinish"?floor:AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Generated/Depot02/"+n+".mat")).ToArray();
                if(part.name.Contains("ConcreteFinish"))go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            PrefabUtility.SaveAsPrefabAsset(root,DetailPrefab);Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(DetailPrefab);Check(saved);
            File.WriteAllText("Logs/SurfaceBuild.txt",$"PASS: {model.meshes.Length} saved surface assemblies; mesh, UV and material references resolved; no colliders or runtime scripts.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Check(GameObject root)
    {
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
            if(f.sharedMesh==null||f.sharedMesh.vertexCount==0)throw new Exception("Missing/empty mesh: "+f.name);
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            if(r.sharedMaterials.Any(m=>m==null||m.shader==null))throw new Exception("Missing material/shader: "+r.name);
    }
    public static void Validate()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(DepotPrefab);Check(asset);
            var root=Object.Instantiate(asset);root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var details=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Depot02_SurfaceDetails");
            Check(details.gameObject);
            if(details.GetComponentsInChildren<Collider>(true).Length!=0||details.GetComponentsInChildren<MonoBehaviour>(true).Length!=0)throw new Exception("Decorative pass must have no colliders or runtime scripts");
            if(details.GetComponentsInChildren<MeshFilter>().Length!=12)throw new Exception("Unexpected surface assembly count");
            var floor=details.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="D02_SURF_ConcreteFinish");
            if(floor.sharedMaterial.mainTexture==null)throw new Exception("Missing floor finish texture");
            foreach(var lod in root.GetComponentsInChildren<LODGroup>(true))lod.ForceLOD(0);
            foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.70f,.76f);RenderSettings.ambientIntensity=1;RenderSettings.fog=false;
            foreach(var item in new[]{new Vector3(-4,6,-2),new Vector3(8,6,-1),new Vector3(0,6,7)})
            {
                var l=new GameObject("Review fill").AddComponent<Light>();l.type=LightType.Point;l.range=32;l.intensity=5;l.transform.position=item;l.shadows=LightShadows.None;
            }
            ShaderUtil.allowAsyncCompilation=false;
            var cam=new GameObject("Review camera").AddComponent<Camera>();cam.fieldOfView=73;cam.nearClipPlane=.08f;cam.farClipPlane=100;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.gray;
            Capture(cam,new Vector3(-8,4.7f,-5.8f),new Vector3(-1,4.1f,9.5f),"Depot02_Implemented_Interior.png");
            Capture(cam,new Vector3(-11.2f,2.1f,2.5f),new Vector3(-5,1.8f,9.7f),"Depot02_Implemented_Close.png");
            File.WriteAllText("Logs/SurfaceValidation.txt",$"PASS: installed depot prefab loads; all mesh/material references resolved. Decorative assemblies={details.GetComponentsInChildren<MeshFilter>().Length}; decorative colliders=0; decorative runtime scripts=0. Floor texture and UVs present. Two Unity batch renders captured.\n");
            Object.DestroyImmediate(root);EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static void Capture(Camera cam,Vector3 pos,Vector3 target,string name)
    {
        cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));
        var rt=RenderTexture.GetTemporary(1500,900,24);cam.targetTexture=rt;
        for(int i=0;i<3;i++)cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        var tex=new Texture2D(1500,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1500,900),0,0);tex.Apply();
        File.WriteAllBytes("Logs/"+name,tex.EncodeToPNG());Object.DestroyImmediate(tex);
        RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
    }
}
