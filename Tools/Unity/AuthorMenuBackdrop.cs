using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CouchGuys.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit installation only; never registers an import, reload or Play-mode builder.
public static class AuthorMenuBackdrop
{
    const string Art = "Assets/_Project/Art/UI/MenuBackdrop";
    const string Prefab = "Assets/_Project/Prefabs/UI/DepotMenu/MenuBackdrop.prefab";
    const int Size = 512;
    static Color32[] Pixels;

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/depot-menu-unity/Assets")) throw new Exception("Use the isolated menu authoring copy.");
        if (File.Exists(Prefab)) throw new Exception("Backdrop already exists. Edit the saved prefab and material instead of rebuilding it.");
        Directory.CreateDirectory(Art);
        DrawPattern(); AssetDatabase.Refresh();
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art + "/DeliveryIcons.png");
        importer.textureType = TextureImporterType.Default; importer.sRGBTexture = false;
        importer.mipmapEnabled = true; importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear; importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = Size; importer.SaveAndReimport();
        var shader = Shader.Find("Couch Guys/UI/Delivery Backdrop");
        if (shader == null || ShaderUtil.GetShaderMessages(shader).Any(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)) throw new Exception("Backdrop shader did not compile.");
        var material = new Material(shader) { name = "Moving Day Backdrop" };
        material.SetTexture("_PatternTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/DeliveryIcons.png"));
        AssetDatabase.CreateAsset(material, Art + "/MovingDayBackdrop.mat");
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Menu Backdrop"; Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.localPosition = new Vector3(0,0,80); quad.transform.localScale = new Vector3(300,200,1);
        var renderer = quad.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        var backdrop = quad.AddComponent<MenuBackdrop>();
        var serialized = new SerializedObject(backdrop); serialized.FindProperty("m_surface").objectReferenceValue = renderer; serialized.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(quad, Prefab); Object.DestroyImmediate(quad);
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        var menu = Object.FindFirstObjectByType<DepotMenuController>();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), menu.MenuCamera.transform);
        instance.GetComponent<MenuBackdrop>().Menu = menu;
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.GetComponent<MenuBackdrop>());
        EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    static void DrawPattern()
    {
        Pixels = new Color32[Size * Size];
        // Couch silhouette: back, arms, seat, legs. Red stores outline coverage.
        Path(false, .08f,.78f, .08f,.85f, .10f,.87f, .28f,.87f, .30f,.85f, .30f,.78f);
        Path(false, .08f,.78f, .05f,.79f, .04f,.77f, .04f,.70f, .34f,.70f, .34f,.77f, .33f,.79f, .30f,.78f, .30f,.74f, .08f,.74f, .08f,.78f);
        Path(false, .07f,.70f, .07f,.67f); Path(false, .31f,.70f, .31f,.67f);
        // Taped moving carton with a small perspective top.
        Path(false, .64f,.72f, .66f,.89f, .79f,.93f, .88f,.87f, .86f,.70f, .73f,.66f, .64f,.72f);
        Path(false, .64f,.72f, .77f,.76f, .88f,.87f); Path(false, .77f,.76f, .73f,.66f);
        Path(false, .70f,.91f, .81f,.84f, .80f,.79f, .76f,.81f, .77f,.86f);
        // Delivery trolley carrying a box.
        Path(false, .12f,.36f, .17f,.36f, .23f,.16f, .37f,.19f);
        Path(false, .22f,.20f, .20f,.30f, .32f,.33f, .35f,.23f, .22f,.20f);
        Path(false, .25f,.31f, .26f,.27f, .29f,.28f, .28f,.32f);
        Circle(.24f,.13f,.025f); Circle(.34f,.155f,.025f);
        // Sparse amber chevrons in a separate channel.
        Path(true, .75f,.28f, .78f,.25f, .75f,.22f);
        Path(true, .80f,.28f, .83f,.25f, .80f,.22f);
        var texture = new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
        texture.SetPixels32(Pixels); texture.Apply(); File.WriteAllBytes(Art + "/DeliveryIcons.png",texture.EncodeToPNG()); Object.DestroyImmediate(texture);
    }
    static void Circle(float x,float y,float radius)
    {
        for(int i=0;i<32;i++)
        {
            float a=i*Mathf.PI*2/32,b=(i+1)*Mathf.PI*2/32;
            Line(new Vector2(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius),new Vector2(x+Mathf.Cos(b)*radius,y+Mathf.Sin(b)*radius),false);
        }
    }
    static void Path(bool accent,params float[] points)
    { for(int i=0;i+3<points.Length;i+=2) Line(new Vector2(points[i],points[i+1]),new Vector2(points[i+2],points[i+3]),accent); }
    static void Line(Vector2 a,Vector2 b,bool accent)
    {
        a*=Size; b*=Size; Vector2 ab=b-a; float width=accent?2.3f:1.35f;
        int xmin=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,b.x)-width-1)),xmax=Mathf.Min(Size-1,Mathf.CeilToInt(Mathf.Max(a.x,b.x)+width+1));
        int ymin=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,b.y)-width-1)),ymax=Mathf.Min(Size-1,Mathf.CeilToInt(Mathf.Max(a.y,b.y)+width+1));
        for(int y=ymin;y<=ymax;y++) for(int x=xmin;x<=xmax;x++)
        {
            Vector2 p=new Vector2(x+.5f,y+.5f); float t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude);
            byte coverage=(byte)(Mathf.Clamp01(width*.5f+.5f-Vector2.Distance(p,a+ab*t))*255);
            int index=y*Size+x; var pixel=Pixels[index];
            if(accent) pixel.g=Math.Max(pixel.g,coverage); else pixel.r=Math.Max(pixel.r,coverage);
            pixel.a=255; Pixels[index]=pixel;
        }
    }
}
