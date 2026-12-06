using System;
using System.Collections.Generic;
using System.IO;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit one-time batch authoring. Never runs on import, reload or Play.
public static class AuthorSidewalkAppearance
{
    const string Art = "Assets/_Project/Art/Environment/Sidewalks";
    const string Prefabs = "Assets/_Project/Prefabs/Environment/Sidewalks";
    const string Settings = "Assets/_Project/Settings/Environment/SuburbsSidewalkSettings.asset";

    public static void Run()
    {
        try
        {
            if (File.Exists(Settings)) throw new Exception("Sidewalk assets already exist. Edit saved assets instead of overwriting customizations.");
            Directory.CreateDirectory(Art); Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh();
            var texture=new Texture2D(128,128,TextureFormat.RGB24,true,true);
            var pixels=new Color[128*128]; var random=new System.Random(9317);
            for(int i=0;i<pixels.Length;i++) { float v=(float)random.NextDouble(); pixels[i]=new Color(v,v,v); }
            texture.SetPixels(pixels); texture.Apply();
            string texturePath=Art+"/ConcreteGrain.png";
            File.WriteAllBytes(texturePath,texture.EncodeToPNG());Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.sRGBTexture=false; importer.mipmapEnabled=true; importer.wrapMode=TextureWrapMode.Repeat;
            importer.filterMode=FilterMode.Trilinear; importer.SaveAndReimport();
            var material=new Material(Shader.Find("Couch Guys/Suburbs Sidewalk")){ name="Warm concrete and kerb" };
            material.SetColor("_BaseColor",new Color(.72f,.71f,.68f,1));
            material.SetTexture("_DetailTex",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            AssetDatabase.CreateAsset(material,Art+"/SidewalkConcrete.mat");
            var settings=ScriptableObject.CreateInstance<SuburbsSidewalkSettings>();
            settings.StraightPrefab=Module("Sidewalk_Straight",material,0);
            settings.WornPrefab=Module("Sidewalk_Worn",material,1);
            settings.UtilityPrefab=Module("Sidewalk_Utility",material,2);
            settings.CornerPrefab=Module("Sidewalk_Corner",material,3);
            settings.RampPrefab=Module("Sidewalk_DrivewayRamp",material,4);
            var chunk=new GameObject("SidewalkChunk",typeof(MeshFilter),typeof(MeshRenderer),typeof(GeneratedTerrainMesh));
            chunk.GetComponent<MeshRenderer>().sharedMaterial=material;
            chunk.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            settings.ChunkPrefab=PrefabUtility.SaveAsPrefabAsset(chunk,Prefabs+"/SidewalkChunk.prefab");
            Object.DestroyImmediate(chunk);
            AssetDatabase.CreateAsset(settings,Settings);
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");
            var so=new SerializedObject(region);so.FindProperty("m_sidewalks").objectReferenceValue=settings;
            so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(region);AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    static GameObject Module(string name, Material material, int variant)
    {
        var v=new List<Vector3>();var c=new List<Color>();var t=new List<int>();
        Color concrete=new Color(0.64f,0.625f,0.585f), bevel=new Color(0.53f,0.52f,0.49f);
        // Normalized footprint: 2m along X and 1.5m across Z when placed. Sampling
        // subdivisions keep the large faces at most 1m apart on the terrain grid.
        float slabStart=variant==3?.12f:.008f;
        if(variant==2)
        {
            // The cover replaces the slab surface here; no coplanar layered faces.
            Surface(slabStart,.37f,.12f,.987f,.018f,concrete,1,2);
            Surface(.63f,.992f,.12f,.987f,.018f,concrete,1,2);
            Surface(.37f,.63f,.12f,.36f,.018f,concrete,1,1);
            Surface(.37f,.63f,.66f,.987f,.018f,concrete,1,1);
        }
        else Surface(slabStart,0.992f,0.12f,0.987f,0.018f,concrete,2,2);
        // Narrow recessed slab joints and gently bevelled silhouette, without holes.
        if(variant!=3)Surface(0,0.008f,.12f,1,0.002f,bevel,1,2);
        Surface(0.992f,1,.12f,1,0.002f,bevel,1,2);
        for(int edge=0;edge<2;edge++)
        {
            float a=edge*.5f,b=(edge+1)*.5f;
            float x0=Mathf.Lerp(slabStart,.992f,a),x1=Mathf.Lerp(slabStart,.992f,b);
            float z0=Mathf.Lerp(.12f,.987f,a),z1=Mathf.Lerp(.12f,.987f,b);
            float lowerZ0=Mathf.Lerp(.12f,1,a),lowerZ1=Mathf.Lerp(.12f,1,b);
            Quad(new Vector3(x0,.018f,.987f),new Vector3(x1,.018f,.987f),new Vector3(x1,0,1),new Vector3(x0,0,1),bevel);
            if(variant!=3)Quad(new Vector3(0,0,lowerZ0),new Vector3(.008f,.018f,z0),new Vector3(.008f,.018f,z1),new Vector3(0,0,lowerZ1),bevel);
            Quad(new Vector3(.992f,.018f,z0),new Vector3(1,0,lowerZ0),new Vector3(1,0,lowerZ1),new Vector3(.992f,.018f,z1),bevel);
        }
        Kerb(false);
        if(variant==3) Kerb(true);
        if(variant==1)
        {
            Color crack=new Color(.28f,.275f,.25f);
            Ribbon(new Vector2(.26f,.99f),new Vector2(.35f,.76f),crack);
            Ribbon(new Vector2(.35f,.76f),new Vector2(.32f,.65f),crack);
            Ribbon(new Vector2(.35f,.76f),new Vector2(.43f,.73f),crack);
            // Small grass-edge chips are colour accents, with no collision changes.
            Quad(new Vector3(.74f,.019f,.99f),new Vector3(.78f,.019f,.95f),new Vector3(.81f,.019f,.99f),new Vector3(.78f,.019f,1),bevel);
        }
        if(variant==2)
        {
            Color rim=new Color(.26f,.28f,.28f);
            Surface(.37f,.38f,.36f,.66f,.020f,rim,1,1);
            Surface(.62f,.63f,.36f,.66f,.020f,rim,1,1);
            Surface(.38f,.62f,.36f,.373f,.020f,rim,1,1);
            Surface(.38f,.62f,.647f,.66f,.020f,rim,1,1);
            float[] xs={.38f,.395f,.42f,.58f,.605f,.62f},zs={.373f,.48f,.53f,.647f};
            for(int x=0;x<xs.Length-1;x++)for(int z=0;z<zs.Length-1;z++)
                Surface(xs[x],xs[x+1],zs[z],zs[z+1],.022f,z==1&&(x==1||x==3)?
                    new Color(.19f,.20f,.20f):new Color(.44f,.46f,.45f),1,1);
        }
        var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(t,0);
        mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Art+"/"+name+".asset");
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;
        go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        var saved=PrefabUtility.SaveAsPrefabAsset(go,Prefabs+"/"+name+".prefab");Object.DestroyImmediate(go);return saved;

        void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Color colour)
        {
            int i=v.Count;
            if(Vector3.Cross(b-a,d-a).y<0) (b,e)=(e,b);
            v.AddRange(new[]{a,b,d,e});for(int n=0;n<4;n++)c.Add(colour);
            t.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
        }
        void Surface(float x0,float x1,float z0,float z1,float y,Color colour,int nx,int nz)
        {
            for(int x=0;x<nx;x++)for(int z=0;z<nz;z++)
            {
                float a=Mathf.Lerp(x0,x1,x/(float)nx), b=Mathf.Lerp(x0,x1,(x+1f)/nx);
                float d=Mathf.Lerp(z0,z1,z/(float)nz), e=Mathf.Lerp(z0,z1,(z+1f)/nz);
                Quad(new Vector3(a,y,d),new Vector3(b,y,d),new Vector3(b,y,e),new Vector3(a,y,e),colour);
            }
        }
        void Ribbon(Vector2 a,Vector2 b,Color colour)
        {
            var side=new Vector2(-(b-a).y,(b-a).x).normalized*.0018f;
            Quad(P(a-side),P(a+side),P(b+side),P(b-side),colour);
            Vector3 P(Vector2 p)=>new Vector3(p.x,.020f,p.y);
        }
        void Kerb(bool rotate)
        {
            for(int i=0;i<2;i++)
            {
                float a=i*.5f+.004f,b=(i+1)*.5f-.004f;
                if(rotate) a=Mathf.Max(a,.12f);
                float Height(float x)=>variant==4 ? Mathf.Lerp(.002f,.055f,Mathf.SmoothStep(0,1,x)) : .055f;
                Vector3 P(float x,float y,float z)=>rotate ? new Vector3(z,y,x) : new Vector3(x,y,z);
                // Dark gutter, chamfered road face, pale top, bevel back to slab.
                Quad(P(a,.001f,0),P(b,.001f,0),P(b,.001f,.028f),P(a,.001f,.028f),new Color(.35f,.35f,.33f));
                Quad(P(a,.001f,.028f),P(b,.001f,.028f),P(b,Height(b),.042f),P(a,Height(a),.042f),bevel);
                Quad(P(a,Height(a),.042f),P(b,Height(b),.042f),P(b,Height(b),.107f),P(a,Height(a),.107f),new Color(.69f,.68f,.64f));
                Quad(P(a,Height(a),.107f),P(b,Height(b),.107f),P(b,.018f,.12f),P(a,.018f,.12f),concrete);
            }
        }
    }
}
