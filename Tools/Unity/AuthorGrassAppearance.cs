using System;
using System.Collections.Generic;
using System.IO;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Explicit one-time authoring only. No import/reload/Play-mode hooks.
public static class AuthorGrassAppearance
{
    public static void Run()
    {
        try
        {
            const string art="Assets/_Project/Art/Environment/Grass";
            const string prefabs="Assets/_Project/Prefabs/Environment/Grass";
            Directory.CreateDirectory(art); Directory.CreateDirectory(prefabs); AssetDatabase.Refresh();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(prefabs+"/GrassCluster.prefab")!=null)
                throw new Exception("Grass art already exists. Edit the saved assets; do not overwrite Inspector changes.");
            var vertices=new List<Vector3>(); var normals=new List<Vector3>();
            var uv=new List<Vector2>(); var phases=new List<Vector2>(); var colours=new List<Color>(); var triangles=new List<int>();
            var random=new System.Random(90217);
            for(int blade=0;blade<5;blade++)
            {
                float angle=blade*2.399963f;
                Vector3 right=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 centre=right*(blade==0?0:0.045f);
                float height=0.20f+(float)random.NextDouble()*0.13f;
                float width=0.035f+(float)random.NextDouble()*0.025f;
                int start=vertices.Count;
                vertices.Add(centre-right*width); vertices.Add(centre+right*width);
                vertices.Add(centre+Vector3.up*height+right*(0.05f+(float)random.NextDouble()*0.09f));
                for(int i=0;i<3;i++)
                {
                    normals.Add((Vector3.up*0.7f+Vector3.Cross(Vector3.up,right)*0.3f).normalized);
                    phases.Add(new Vector2(blade*0.19f,0)); colours.Add(Color.white);
                }
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(new Vector2(0.5f,1));
                triangles.Add(start);triangles.Add(start+2);triangles.Add(start+1);
            }
            var mesh=new Mesh { name="Five blade grass cluster" };
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetUVs(1,phases);
            mesh.SetColors(colours);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,art+"/GrassCluster.asset");
            var material=new Material(Shader.Find("Couch Guys/Suburbs Grass Tuft")){name="Grass Cluster",enableInstancing=true};
            AssetDatabase.CreateAsset(material,art+"/GrassCluster.mat");
            var cluster=new GameObject("GrassCluster",typeof(MeshFilter),typeof(MeshRenderer));
            cluster.GetComponent<MeshFilter>().sharedMesh=mesh;
            cluster.GetComponent<MeshRenderer>().sharedMaterial=material;
            cluster.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            var savedCluster=PrefabUtility.SaveAsPrefabAsset(cluster,prefabs+"/GrassCluster.prefab");Object.DestroyImmediate(cluster);
            var field=new GameObject("GrassField",typeof(GeneratedGrassTufts));
            var fieldSO=new SerializedObject(field.GetComponent<GeneratedGrassTufts>());
            fieldSO.FindProperty("m_clusterPrefab").objectReferenceValue=savedCluster;fieldSO.ApplyModifiedPropertiesWithoutUndo();
            var savedField=PrefabUtility.SaveAsPrefabAsset(field,prefabs+"/GrassField.prefab");Object.DestroyImmediate(field);
            var detail=CreateDetail(); string texturePath=art+"/GrassSurfaceDetail.png";
            File.WriteAllBytes(texturePath,detail.EncodeToPNG());Object.DestroyImmediate(detail);
            AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.sRGBTexture=false;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Repeat;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.filterMode=FilterMode.Trilinear;
            importer.anisoLevel=4;importer.SaveAndReimport();
            var settings=AssetDatabase.LoadAssetAtPath<SuburbsGrassSettings>("Assets/_Project/Settings/Environment/SuburbsGrassSettings.asset");
            var so=new SerializedObject(settings);
            so.FindProperty("m_surfaceDetail").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            so.FindProperty("m_grassFieldPrefab").objectReferenceValue=savedField.GetComponent<GeneratedGrassTufts>();
            so.FindProperty("m_baseGrassColour").colorValue=new Color32(104,153,52,255);
            so.FindProperty("m_lightStripeColour").colorValue=new Color32(131,174,64,255);
            so.FindProperty("m_darkStripeColour").colorValue=new Color32(70,116,34,255);
            Set("m_stripeContrast",0.16f);Set("m_grassDetailStrength",0.75f);Set("m_windStrength",0.16f);
            Set("m_grassTuftDensity",0.009f);Set("m_grassTuftDrawDistance",38f);Set("m_contactWidth",0.85f);
            so.FindProperty("m_contactResolution").intValue=1024;
            so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
            void Set(string name,float value)=>so.FindProperty(name).floatValue=value;
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void UpdateSurfaceDetail()
    {
        var texture=CreateDetail();
        File.WriteAllBytes("Assets/_Project/Art/Environment/Grass/GrassSurfaceDetail.png",texture.EncodeToPNG());
        Object.DestroyImmediate(texture);AssetDatabase.Refresh();EditorApplication.Exit(0);
    }
    static Texture2D CreateDetail()
    {
        const int n=256;var texture=new Texture2D(n,n,TextureFormat.RGB24,true,true);
        var heights=new float[n*n];var pixels=new Color[n*n];
        var random=new System.Random(73193);
        var grids=new float[4][];
        for(int level=0;level<4;level++)
        {
            int count=16<<level;grids[level]=new float[count*count];
            for(int i=0;i<grids[level].Length;i++)grids[level][i]=(float)random.NextDouble();
        }
        float Noise(int level,float u,float v)
        {
            int size=16<<level;
            float px=u*size,pz=v*size;
            int ix=Mathf.FloorToInt(px)%size,iz=Mathf.FloorToInt(pz)%size;
            float fx=px-Mathf.Floor(px),fz=pz-Mathf.Floor(pz);
            fx=fx*fx*(3-2*fx);fz=fz*fz*(3-2*fz);
            var grid=grids[level];
            return Mathf.Lerp(Mathf.Lerp(grid[iz*size+ix],grid[iz*size+(ix+1)%size],fx),
                Mathf.Lerp(grid[((iz+1)%size)*size+ix],grid[((iz+1)%size)*size+(ix+1)%size],fx),fz);
        }
        // Wrapped stochastic clumps and fine grains; no regular waves or grid pattern.
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float u=x/(float)n,v=y/(float)n;
            heights[y*n+x]=Noise(0,u,v)*0.15f+Noise(1,u,v)*0.20f+Noise(2,u,v)*0.30f+Noise(3,u,v)*0.35f;
        }
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            float dx=heights[y*n+(x+1)%n]-heights[y*n+(x+n-1)%n];
            float dz=heights[((y+1)%n)*n+x]-heights[((y+n-1)%n)*n+x];
            pixels[y*n+x]=new Color(heights[y*n+x],0.5f-dx*0.75f,0.5f-dz*0.75f);
        }
        texture.SetPixels(pixels);texture.Apply();return texture;
    }
}
