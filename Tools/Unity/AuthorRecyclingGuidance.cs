// Explicit headless authoring only; no automatic import or Play-mode callbacks.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using Object = UnityEngine.Object;

public static class AuthorRecyclingGuidance
{
    const string Folder="Assets/_Project/Generated/Depot02/RecyclingGuidance";
    const string Prefab="Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab";
    static Material teal,yellow,cream,green;
    static TMP_FontAsset font;
    static Material Mat(string name,Color color,bool emission=false)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.2f);m.SetFloat("_Cull",0);
        if(emission){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*2);}
        AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
    }
    static Transform Group(string name,Transform parent,Vector3 position)
    {var g=new GameObject(name).transform;g.SetParent(parent,false);g.localPosition=position;return g;}
    static void Box(string name,Transform parent,Vector3 p,Vector3 size,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);
        g.transform.localPosition=p;g.transform.localScale=size;Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<Renderer>().sharedMaterial=mat;
    }
    static void Text(string name,Transform parent,string value,Vector3 p,float width,float height,float size)
    {
        var t=new GameObject(name).AddComponent<TextMeshPro>();t.transform.SetParent(parent,false);t.transform.localPosition=p;
        t.font=font;t.text=value;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.color=new Color(1,.96f,.77f);
        t.rectTransform.sizeDelta=new Vector2(width,height);t.textWrappingMode=TextWrappingModes.NoWrap;t.ForceMeshUpdate();
    }
    static void Shape(string name,Transform parent,Vector2[] points,Vector3 position,Material mat)
    {
        var mesh=new Mesh{name=name};mesh.vertices=points.Select(p=>new Vector3(p.x,p.y,0)).ToArray();
        // All supplied polygons are convex; fan triangulation, facing local -Z.
        int[] triangles=new int[(points.Length-2)*3];
        for(int i=0;i<points.Length-2;i++){triangles[i*3]=0;triangles[i*3+1]=i+2;triangles[i*3+2]=i+1;}
        mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");
        var g=Group(name,parent,position).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
    }
    static void Stroke(string name,Transform parent,Vector2 a,Vector2 b,float thickness,Material mat,float z=-.075f)
    {
        var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*thickness*.5f;
        Shape(name,parent,new[]{a+n,a-n,b-n,b+n},new Vector3(0,0,z),mat);
    }
    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            if(File.Exists(Prefab))throw new Exception("Guidance already exists; edit the saved prefab.");
            teal=Mat("GuidanceTeal",new Color(.035f,.17f,.20f));yellow=Mat("GuidanceYellow",new Color(1,.66f,.035f));
            cream=Mat("GuidanceCream",new Color(1,.96f,.77f));green=Mat("GuidanceLime",new Color(.48f,1,.035f),true);
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var root=new GameObject("RecyclingGuidance");
            var sign=Group("TossToRecycleSign",root.transform,new Vector3(0,3.8f,1.5f));
            Box("SignPlate",sign,Vector3.zero,new Vector3(2.9f,2.35f,.12f),teal);
            foreach(float x in new[]{-1.34f,1.34f})foreach(float y in new[]{-1.06f,1.06f})
                Box("YellowCorner",sign,new Vector3(x,y,-.075f),new Vector3(.21f,.22f,.035f),yellow);
            foreach(float x in new[]{-1.12f,1.12f})Box("Support",root.transform,new Vector3(x,1.35f,1.55f),new Vector3(.10f,2.7f,.12f),teal);
            Text("SignHeading",sign,"TOSS TO\nRECYCLE",new Vector3(0,.54f,-.09f),2.6f,1.1f,5.3f);
            // Pictogram: hand, tossed parcel, curved trajectory and open receiving bin.
            Shape("Hand",sign,new[]{new Vector2(-1.06f,-.28f),new Vector2(-.82f,-.28f),new Vector2(-.56f,-.12f),new Vector2(-.29f,-.12f),new Vector2(-.35f,-.23f),new Vector2(-.66f,-.40f),new Vector2(-1.06f,-.45f)},new Vector3(0,0,-.08f),cream);
            Shape("Parcel",sign,new[]{new Vector2(-.20f,-.42f),new Vector2(.02f,-.55f),new Vector2(.24f,-.42f),new Vector2(.02f,-.29f)},new Vector3(0,0,-.08f),cream);
            for(int i=0;i<9;i++)
            {
                float a=i/9f,b=(i+1)/9f;
                Func<float,Vector2> arc=t=>new Vector2(-.02f+.88f*t,-.13f+.25f*Mathf.Sin(t*Mathf.PI)-.34f*t);
                Stroke("Trajectory"+i,sign,arc(a),arc(b),.065f,green);
            }
            Shape("Arrowhead",sign,new[]{new Vector2(.67f,-.37f),new Vector2(.99f,-.41f),new Vector2(.82f,-.65f)},new Vector3(0,0,-.08f),green);
            Stroke("BinLip",sign,new Vector2(.34f,-.75f),new Vector2(1.09f,-.75f),.07f,cream);
            Stroke("BinLeft",sign,new Vector2(.36f,-.75f),new Vector2(.46f,-1.0f),.06f,cream);
            Stroke("BinRight",sign,new Vector2(1.07f,-.75f),new Vector2(.97f,-1.0f),.06f,cream);
            Stroke("BinBase",sign,new Vector2(.46f,-1.0f),new Vector2(.97f,-1.0f),.06f,cream);
            // Ring follows the existing octagonal mouth without covering its opening.
            var rim=new Mesh{name="OpenTargetRim"};var vertices=new Vector3[16];var tris=new int[48];
            for(int i=0;i<8;i++)
            {
                float a=(i*45+22.5f)*Mathf.Deg2Rad;
                for(int j=0;j<2;j++)vertices[i*2+j]=new Vector3(Mathf.Cos(a)*(j==0?1.61f:1.46f),1.69f,Mathf.Sin(a)*(j==0?1.61f:1.46f));
                int n=((i+1)%8)*2,k=i*6;tris[k]=i*2;tris[k+1]=n+1;tris[k+2]=n;tris[k+3]=i*2;tris[k+4]=i*2+1;tris[k+5]=n+1;
            }
            rim.vertices=vertices;rim.triangles=tris;rim.RecalculateNormals();rim.RecalculateBounds();AssetDatabase.CreateAsset(rim,Folder+"/OpenTargetRim.asset");
            var ring=Group("GreenTargetRim",root.transform,Vector3.zero).gameObject;ring.AddComponent<MeshFilter>().sharedMesh=rim;ring.AddComponent<MeshRenderer>().sharedMaterial=green;
            var floor=Group("ThrowingFloorMarker",root.transform,new Vector3(0,.022f,-3.7f));floor.localRotation=Quaternion.Euler(90,0,0);
            Box("FloorBorder",floor,Vector3.zero,new Vector3(2.6f,2.05f,.012f),yellow);
            Box("FloorFace",floor,new Vector3(0,0,-.008f),new Vector3(2.48f,1.93f,.012f),teal);
            Text("FloorInstruction",floor,"TOSS HERE",new Vector3(0,.04f,-.024f),2.3f,.5f,3.9f);
            Shape("FloorArrow",floor,new[]{new Vector2(-.10f,.42f),new Vector2(.10f,.42f),new Vector2(.10f,.66f),new Vector2(.28f,.66f),new Vector2(0,.92f),new Vector2(-.28f,.66f),new Vector2(-.10f,.66f)},new Vector3(0,0,-.024f),green);
            foreach(float x in new[]{-.26f,.26f})
            {
                var foot=Group(x<0?"LeftFootprint":"RightFootprint",floor,new Vector3(x,-.54f,-.025f));
                Box("Heel",foot,new Vector3(0,-.14f,0),new Vector3(.16f,.14f,.008f),cream);
                Box("Sole",foot,new Vector3(0,.07f,0),new Vector3(.18f,.24f,.008f),cream);
            }
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);Object.DestroyImmediate(root);AssetDatabase.SaveAssets();
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if(saved.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Decorations must have no collision");
            foreach(var r in saved.GetComponentsInChildren<Renderer>(true))if(r.sharedMaterials.Any(m=>!m))throw new Exception("Unresolved material");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(saved.transform,out string guid,out long id);
            File.WriteAllText("Logs/RecyclingGuidance.txt","PASS: saved editable sign, pictogram, open rim and floor marker; no colliders.\n"+guid+"\n"+id);
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Validate()
    {
        try
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var depot=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/depot_02.prefab"));
            var guidance=depot.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="RecyclingGuidance");
            if(guidance.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Unexpected guidance collision");
            foreach(var f in guidance.GetComponentsInChildren<MeshFilter>(true))if(!f.sharedMesh)throw new Exception("Missing mesh");
            foreach(var t in guidance.GetComponentsInChildren<TextMeshPro>(true)){if(!t.font)throw new Exception("Missing font");t.SendMessage("Awake");t.ForceMeshUpdate(true,true);if(t.textInfo.characterCount==0)throw new Exception("Empty text geometry");}
            foreach(var p in guidance.GetComponentsInChildren<ParticleSystem>(true)){p.Simulate(2,true,true);if(p.particleCount==0)throw new Exception("No recycling glow particles");}
            foreach(var c in depot.GetComponentsInChildren<Canvas>(true))c.gameObject.SetActive(false);
            foreach(var lod in depot.GetComponentsInChildren<LODGroup>(true))lod.ForceLOD(0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.7f,.76f);RenderSettings.fog=false;
            var light=new GameObject("Review light").AddComponent<Light>();light.type=LightType.Point;light.range=30;light.intensity=8;light.transform.position=new Vector3(-3,6,1);
            var key=new GameObject("Review key light").AddComponent<Light>();key.type=LightType.Directional;key.intensity=.65f;key.color=new Color(1,.94f,.81f);key.transform.rotation=Quaternion.Euler(55,-30,0);
            ShaderUtil.allowAsyncCompilation=false;
            var cam=new GameObject("Review camera").AddComponent<Camera>();cam.fieldOfView=60;cam.nearClipPlane=.1f;cam.farClipPlane=100;
            cam.transform.position=new Vector3(-4.4f,3.8f,-1.8f);cam.transform.LookAt(new Vector3(.55f,3.0f,7.7f));
            var rt=new RenderTexture(1400,1000,24);cam.targetTexture=rt;
            for(int i=0;i<3;i++)cam.Render();RenderTexture.active=rt;
            var tex=new Texture2D(1400,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1400,1000),0,0);tex.Apply();
            File.WriteAllBytes("Logs/RecyclingGuidancePreview.png",tex.EncodeToPNG());
            File.WriteAllText("Logs/RecyclingGuidanceValidation.txt","PASS: depot loads with guidance; meshes, materials and fonts resolve; decorative collision absent; saved particle systems emit successfully. Headless render captured.");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
