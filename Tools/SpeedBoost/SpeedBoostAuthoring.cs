using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CouchGuys.Gameplay.Weapons;
using System.IO;

public static class SpeedBoostAuthoring
{
    const string Hud = "Assets/_Project/Prefabs/UI/PlayerWeaponHud.prefab";
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            var hotbar = root.transform.Find("Hotbar");
            if (hotbar.Find("SpeedBoost") != null) throw new System.Exception("Already installed");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/UI/interaction_hold_outer_circle_filled.png");
            if (sprite == null) throw new System.Exception("Circle sprite missing");
            var panel = new GameObject("SpeedBoost", typeof(RectTransform));
            var rect = panel.GetComponent<RectTransform>(); rect.SetParent(hotbar, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, .447514f);
            rect.anchoredPosition = new Vector2(0f, 0f); rect.sizeDelta = new Vector2(48f, 48f);
            Image Add(string name, float size, Color color)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var r = go.GetComponent<RectTransform>(); r.SetParent(rect, false); r.sizeDelta = Vector2.one * size;
                var image = go.GetComponent<Image>(); image.sprite = sprite; image.color = color; image.raycastTarget = false;
                return image;
            }
            Add("Shell",48,new Color(.85f,.9f,.93f));
            Add("Visor",42,new Color(.055f,.08f,.11f));
            var fill = Add("Remaining",34,new Color(1f,.055f,.1f));
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360; fill.fillOrigin = 2; fill.fillClockwise = true;
            var label = new GameObject("Multiplier", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
            var lr = label.GetComponent<RectTransform>();lr.SetParent(rect,false);lr.sizeDelta=new Vector2(36,24);
            var text=label.GetComponent<TMPro.TextMeshProUGUI>();text.text="2x";text.fontSize=20;text.font=AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");text.alignment=TMPro.TextAlignmentOptions.Center;text.color=Color.white;text.raycastTarget=false;
            var data = new SerializedObject(root.GetComponent<PlayerWeaponHudView>());
            data.FindProperty("m_speedBoostPanel").objectReferenceValue = panel;
            data.FindProperty("m_speedBoostFill").objectReferenceValue = fill;
            data.ApplyModifiedPropertiesWithoutUndo(); panel.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root,Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Capture();
    }
    public static void Capture()
    {
        CapturePlayerWeaponHud.Capture("SpeedBoost-Full",1920,1080,v=>v.PresentSpeedBoost(1f));
        CapturePlayerWeaponHud.Capture("SpeedBoost-Half",1280,720,v=>v.PresentSpeedBoost(.5f),background:new Color(.65f,.72f,.8f));
        CapturePlayerWeaponHud.Capture("SpeedBoost-Low",2560,1080,v=>v.PresentSpeedBoost(.1f));
        CapturePlayerWeaponHud.Capture("SpeedBoost-Empty",1440,1080,v=>v.PresentSpeedBoost(0f));
        EditorApplication.Exit(0);
    }
    public static void Refine()
    {
        const string path="Assets/_Project/Art/UI/SpeedBoostCircle.png";
        var texture=new Texture2D(128,128,TextureFormat.RGBA32,false);
        for(int y=0;y<128;y++) for(int x=0;x<128;x++)
        {
            float distance=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(64,64));
            texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(63f-distance)));
        }
        texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
        importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        var root=PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            var panel=root.transform.Find("Hotbar/SpeedBoost");
            foreach(var image in panel.GetComponentsInChildren<Image>(true))image.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var text=panel.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            text.outlineColor=new Color(.055f,.08f,.11f);text.outlineWidth=.18f;
            PrefabUtility.SaveAsPrefabAsset(root,Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();Capture();
    }
    public static void FinalPass()
    {
        var root=PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            var panel=(RectTransform)root.transform.Find("Hotbar/SpeedBoost");
            panel.anchoredPosition=new Vector2(12f,0f);panel.sizeDelta=Vector2.one*56f;
            ((RectTransform)panel.Find("Shell")).sizeDelta=Vector2.one*56f;
            ((RectTransform)panel.Find("Visor")).sizeDelta=Vector2.one*50f;
            ((RectTransform)panel.Find("Remaining")).sizeDelta=Vector2.one*42f;
            var text=panel.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);text.fontSize=24;
            var font=AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Art/Fonts/Barlow_Semi_Condensed/BarlowSemiCondensed-BoldItalic SDF.asset");
            text.font=font;
            var material=new Material(font.material);
            material.SetColor(TMPro.ShaderUtilities.ID_OutlineColor,new Color(.055f,.08f,.11f));
            material.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth,.18f);
            AssetDatabase.CreateAsset(material,"Assets/_Project/Materials/SpeedBoostLabel.mat");
            text.fontSharedMaterial=material;
            PrefabUtility.SaveAsPrefabAsset(root,Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        CaptureOrb();
        Capture();
    }
    static void CaptureOrb()
    {
        var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var previous=RenderTexture.active;RenderTexture target=null;
        try
        {
            var orb=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/AI/SpeedBoostOrb.prefab"),scene);
            var cameraRoot=new GameObject("Orb camera",typeof(Camera));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot,scene);
            var camera=cameraRoot.GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-2);camera.orthographic=true;camera.orthographicSize=.6f;camera.backgroundColor=new Color(.025f,.04f,.06f);camera.clearFlags=CameraClearFlags.SolidColor;
            camera.overrideSceneCullingMask=UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(scene);
            target=new RenderTexture(512,512,24);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            var texture=new Texture2D(512,512,TextureFormat.RGBA32,false);texture.ReadPixels(new Rect(0,0,512,512),0,0);texture.Apply();File.WriteAllBytes("Logs/SpeedBoost-Orb.png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
        }
        finally {RenderTexture.active=previous;if(target!=null)Object.DestroyImmediate(target);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
    }
}
