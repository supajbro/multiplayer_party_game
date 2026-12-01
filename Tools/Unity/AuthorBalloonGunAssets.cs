// Explicit batch authoring for the isolated BalloonGun project only. No import hooks.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class AuthorBalloonGunAssets
{
    const string Models = "Assets/_Project/Models/Weapons/BalloonGun/";
    const string Materials = "Assets/_Project/Materials/Weapons/BalloonGun/";
    const string Prefabs = "Assets/_Project/Prefabs/Weapons/BalloonGun/";
    const string Shared = "Assets/_Project/Prefabs/Weapons/Materials/";
    static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
    static void Check(bool ok, string text) { if (!ok) throw new Exception(text); Debug.Log("BALLOON PASS: " + text); }

    public static void Run()
    {
        try
        {
            Check(Path.GetFullPath(".").Replace('\\','/').EndsWith("/.utmp/balloon-gun-unity"), "Authoring runs only in the isolated staging project");
            Directory.CreateDirectory(Materials); Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh();
            foreach (var name in new[] { "Rubber", "Yellow", "Orange" })
                Mats["CG_Grapple_" + name] = AssetDatabase.LoadAssetAtPath<Material>(Shared + "CG_Grapple_" + name + ".mat");
            Make("BG_Teal", new Color(.008f,.26f,.31f));
            Make("BG_DeepTeal", new Color(.018f,.095f,.11f));
            Make("BG_Ivory", new Color(.89f,.97f,.97f));
            Make("BG_Pink", new Color(1,.025f,.38f), .55f);
            Make("BG_Blue", new Color(.015f,.30f,1), .55f);
            Make("BG_Cyan", new Color(.01f,.76f,.83f), .55f);
            var glass = new Material(Shader.Find("Universal Render Pipeline/Lit")); glass.name="BG_Clear";
            glass.SetFloat("_Surface",1); glass.SetFloat("_Blend",0); glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha); glass.SetFloat("_ZWrite",0); glass.SetFloat("_Cull",2);
            glass.SetColor("_BaseColor",new Color(.65f,.9f,1,.10f)); glass.SetFloat("_Smoothness",.85f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.SetOverrideTag("RenderType","Transparent");
            glass.renderQueue=3000; glass.SetShaderPassEnabled("ShadowCaster",false);
            AssetDatabase.CreateAsset(glass,Materials+"BG_Clear.mat"); Mats["BG_Clear"]=glass;
            foreach(var name in new[]{"BalloonGun","InflatedBalloon"})
            {
                var path=Models+name+".fbx";
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                importer.globalScale=1; importer.useFileScale=true; importer.importAnimation=false;
                importer.importCameras=false;importer.importLights=false;importer.importVisibility=false;importer.isReadable=false;
                importer.meshCompression=ModelImporterMeshCompression.Off;
                importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
                foreach(var pair in Mats) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),pair.Key),pair.Value);
                importer.SaveAndReimport();
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(source);
                PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                go.name=name;
                Check(go.transform.position.sqrMagnitude<.00001f && go.transform.localScale==Vector3.one, name+" root at origin, unit scale");
                var renderers=go.GetComponentsInChildren<MeshRenderer>();
                foreach(var r in renderers)
                {
                    r.enabled=true;
                    Check(r.sharedMaterials.All(m=>m!=null && Mats.Values.Contains(m)), name+" material remaps: "+r.name);
                    if(r.name.StartsWith("Chamber")) {r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
                }
                foreach(var oldLod in go.GetComponentsInChildren<LODGroup>()) Object.DestroyImmediate(oldLod);
                var lod=go.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.22f,renderers.Where(r=>r.name.EndsWith("LOD0")).ToArray()),
                    new LOD(.015f,renderers.Where(r=>r.name.EndsWith("LOD1")).ToArray())});lod.RecalculateBounds();
                if(name=="BalloonGun")
                {
                    var muzzle=go.GetComponentsInChildren<Transform>().First(t=>t.name=="MuzzleSocket");
                    Check(muzzle.position.z>.3f && muzzle.position.y>.1f,"Unity +Z muzzle, +Y up");
                    var grip=go.GetComponentsInChildren<Transform>().First(t=>t.name=="GripSocket");
                    Check(grip.position.magnitude<.0001f,"Grip socket at palm-centre origin");
                    var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                    Check(bounds.size.z>.5f && bounds.size.z<.7f && bounds.size.x<.26f,"Gun size comparable to grapple gun: "+bounds.size);
                }
                int total=0;
                foreach(var filter in go.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh=filter.sharedMesh;
                    Check(mesh && mesh.vertexCount>0, "Valid imported mesh: "+filter.name);
                    if(filter.name.EndsWith("LOD0")) total+=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(int)mesh.GetIndexCount(i)/3);
                }
                Check(total<18000,name+" LOD0 triangle budget: "+total);
                Check(go.GetComponentsInChildren<MonoBehaviour>().Length==0 && go.GetComponentsInChildren<Collider>().Length==0 && go.GetComponentsInChildren<Rigidbody>().Length==0,"Visual-only asset: "+name);
                PrefabUtility.SaveAsPrefabAsset(go,Prefabs+name+".prefab");Object.DestroyImmediate(go);
                Check(AssetDatabase.GetDependencies(Prefabs+name+".prefab").All(p=>!p.Contains(".utmp")),"Portable serialized asset references");
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Validation.txt","SUCCESS: FBX import, material remaps, two saved visual-only prefabs, LODs, metre scale, +Z muzzle, grip origin and mesh budgets validated.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e) {Debug.LogException(e);File.WriteAllText("Validation.txt",e.ToString());EditorApplication.Exit(1);}
    }
    static void Make(string name,Color color,float spec=.35f)
    {
        var m=new Material(Mats["CG_Grapple_Yellow"]);m.name=name;m.SetColor("_BaseColor",color);
        m.SetFloat("_SpecularIntensity",spec);AssetDatabase.CreateAsset(m,Materials+name+".mat");Mats[name]=m;
    }
}
