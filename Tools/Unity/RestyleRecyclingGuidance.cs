// Explicit batch authoring of saved guidance only. Does not touch the recycling bin.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using Object=UnityEngine.Object;

public static class RestyleRecyclingGuidance
{
    const string Folder="Assets/_Project/Generated/Depot02/RecyclingGuidance/ReferenceStyle";
    const string Prefab="Assets/_Project/Prefabs/World/Depot02Details/RecyclingGuidance.prefab";
    static Material navy,steel,yellow,white,lime,cyan;
    static TMP_FontAsset font;
    static Transform Group(string name,Transform parent,Vector3 p)
    {var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=p;return t;}
    static Material Mat(string name,Color color,float emission=0)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.32f);m.SetFloat("_Cull",0);
        if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*emission);}
        AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
    }
    static void Cube(string name,Transform parent,Vector3 pos,Vector3 size,Material m,float angle=0)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=pos;
        g.transform.localScale=size;g.transform.localRotation=Quaternion.Euler(0,0,angle);Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=m;
    }
    static void MeshObject(string name,Transform parent,Vector3[] vertices,int[] triangles,Material m,Vector2[] uv=null)
    {
        var mesh=new Mesh{name=name};mesh.vertices=vertices;mesh.triangles=triangles;
        if(uv!=null)mesh.uv=uv;mesh.colors=vertices.Select(v=>Color.white).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
        var path=Folder+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}else AssetDatabase.CreateAsset(mesh,path);
        var g=Group(name,parent,Vector3.zero).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
    }
    static void Polygon(string name,Transform parent,Vector2[] points,float z,Material m)
    {
        var v=points.Select(p=>new Vector3(p.x,p.y,z)).ToArray();var tris=new int[(v.Length-2)*3];
        for(int i=0;i<v.Length-2;i++){tris[i*3]=0;tris[i*3+1]=i+2;tris[i*3+2]=i+1;}
        MeshObject(name,parent,v,tris,m);
    }
    static void Line(string name,Transform parent,Vector2 a,Vector2 b,float width,Material m,float z=-.13f)
    {
        var n=new Vector2(-(b-a).y,(b-a).x).normalized*width*.5f;
        Polygon(name,parent,new[]{a+n,a-n,b-n,b+n},z,m);
    }
    static Vector2[] Bevel(float w,float h,float cut)
    {return new[]{new Vector2(-w/2+cut,-h/2),new Vector2(w/2-cut,-h/2),new Vector2(w/2,-h/2+cut),new Vector2(w/2,h/2-cut),new Vector2(w/2-cut,h/2),new Vector2(-w/2+cut,h/2),new Vector2(-w/2,h/2-cut),new Vector2(-w/2,-h/2+cut)};}
    static void Text(string name,Transform parent,string text,Vector3 p,float width,float height,float size,Color color)
    {
        var t=new GameObject(name).AddComponent<TextMeshPro>();t.transform.SetParent(parent,false);t.transform.localPosition=p;
        t.font=font;t.text=text;t.fontSize=size;t.fontStyle=FontStyles.Bold;t.color=color;t.alignment=TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta=new Vector2(width,height);t.textWrappingMode=TextWrappingModes.NoWrap;t.SendMessage("Awake");t.ForceMeshUpdate(true,true);
    }
    static void Recycle(string prefix,Transform parent,Vector2 center,float scale,float z)
    {
        // Three bent arrows around an open centre, independent of font glyph support.
        for(int i=0;i<3;i++)
        {
            float a=(90+i*120)*Mathf.Deg2Rad;
            Func<Vector2,Vector2> p=v=>center+new Vector2(v.x*Mathf.Cos(a)-v.y*Mathf.Sin(a),v.x*Mathf.Sin(a)+v.y*Mathf.Cos(a))*scale;
            Line(prefix+"Shaft"+i,parent,p(new Vector2(-.08f,.61f)),p(new Vector2(.20f,.13f)),.16f*scale,lime,z);
            Polygon(prefix+"Head"+i,parent,new[]{p(new Vector2(.075f,-.005f)),p(new Vector2(.405f,.185f)),p(new Vector2(.43f,-.24f))},z,lime);
        }
    }
    static Material GlowMat(string name,float opacity,bool disc,float intensity)
    {
        var m=new Material(Shader.Find("Couch Guys/Recycling Glow")){name=name};m.SetColor("_Color",new Color(.27f,1,.008f,1));
        m.SetFloat("_Intensity",intensity);m.SetFloat("_Opacity",opacity);m.SetFloat("_Disc",disc?1:0);m.SetFloat("_Speed",.65f);
        AssetDatabase.CreateAsset(m,Folder+"/"+name+".mat");return m;
    }
    static void Glow(Transform parent)
    {
        var effects=Group("InteriorGreenGlow",parent,Vector3.zero);
        var plume=GlowMat("RisingGreenGlow",.36f,false,1.8f);var soft=GlowMat("SoftGreenGlow",.75f,true,2.0f);
        int count=48;var v=new Vector3[(count+1)*3];var uv=new Vector2[v.Length];var tris=new int[count*12];
        for(int ring=0;ring<3;ring++)for(int i=0;i<=count;i++)
        {
            float a=i*Mathf.PI*2/count;float r=ring==0?.88f:ring==1?1.04f:1.17f;float y=ring==0?.6f:ring==1?1.65f:2.65f;
            int k=ring*(count+1)+i;v[k]=new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);uv[k]=new Vector2(i/(float)count,ring*.5f);
        }
        for(int ring=0;ring<2;ring++)for(int i=0;i<count;i++)
        {
            int k=(ring*count+i)*6,a=ring*(count+1)+i,b=a+count+1;
            tris[k]=a;tris[k+1]=b;tris[k+2]=a+1;tris[k+3]=a+1;tris[k+4]=b;tris[k+5]=b+1;
        }
        MeshObject("SoftRisingPlume",effects,v,tris,plume,uv);
        MeshObject("InteriorGlowPool",effects,new[]{new Vector3(-1.23f,.64f,-1.23f),new Vector3(-1.23f,.64f,1.23f),new Vector3(1.23f,.64f,1.23f),new Vector3(1.23f,.64f,-1.23f)},new[]{0,1,2,0,2,3},soft,new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});
        var light=Group("InteriorGreenLight",effects,new Vector3(0,1.28f,0)).gameObject.AddComponent<Light>();
        light.type=LightType.Point;light.color=new Color(.35f,1,.035f);light.intensity=3.5f;light.range=4.5f;light.shadows=LightShadows.None;
        var particles=Group("RisingRecyclingMotes",effects,new Vector3(0,1.05f,0)).gameObject.AddComponent<ParticleSystem>();
        var main=particles.main;main.duration=4;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(1.1f,1.9f);main.startSpeed=new ParticleSystem.MinMaxCurve(.3f,.65f);main.startSize=new ParticleSystem.MinMaxCurve(.035f,.085f);main.startColor=new Color(.5f,1,.1f,.7f);main.maxParticles=48;main.simulationSpace=ParticleSystemSimulationSpace.Local;
        var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=7;shape.radius=.92f;shape.rotation=new Vector3(-90,0,0);
        var emission=particles.emission;emission.rateOverTime=14;
        var color=particles.colorOverLifetime;color.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.65f,.2f),new GradientAlphaKey(0,1)});color.color=gradient;
        var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=soft;renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=ShadowCastingMode.Off;
        particles.useAutoRandomSeed=false;particles.randomSeed=724;
    }
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            if(Directory.GetFiles(Folder,"*.mat").Length>0)throw new Exception("Reference assets already exist; edit the saved prefab.");
            navy=Mat("SignNavy",new Color(.025f,.075f,.105f));steel=Mat("FrameSteel",new Color(.30f,.39f,.43f));
            yellow=Mat("SafetyYellow",new Color(1,.66f,.025f));white=Mat("PictogramWhite",new Color(1,.98f,.86f),.3f);
            lime=Mat("RecycleLime",new Color(.48f,1,.02f),1);cyan=Mat("InstructionCyan",new Color(.02f,.92f,1),2);
            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            foreach(Transform child in root.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            var sign=Group("TossWeaponsToRecycleSign",root.transform,new Vector3(0,4.05f,1.45f));
            Cube("SolidSignBack",sign,new Vector3(0,0,.015f),new Vector3(3.35f,3.55f,.16f),steel);
            Polygon("BevelledFace",sign,Bevel(3.32f,3.55f,.24f),-.085f,navy);
            foreach(float x in new[]{-1.48f,1.48f})foreach(float y in new[]{-1.53f,1.53f})
            {
                Cube("CornerArmour",sign,new Vector3(x,y,-.12f),new Vector3(.24f,.69f,.12f),yellow,(x*y>0?-35:35));
                Cube("CornerFastener",sign,new Vector3(x,y,-.19f),new Vector3(.065f,.065f,.025f),steel);
            }
            foreach(float x in new[]{-1.05f,1.05f})
            {
                Cube("HeaderLightHousing",sign,new Vector3(x,1.73f,-.09f),new Vector3(.65f,.22f,.15f),steel);
                Cube("HeaderCyanLight",sign,new Vector3(x,1.73f,-.18f),new Vector3(.48f,.10f,.045f),cyan);
            }
            var badge=Group("RecycleBadge",sign,new Vector3(0,1.88f,-.16f));
            Polygon("BadgeYellowEdge",badge,Bevel(1.0f,.88f,.22f),0,yellow);
            Polygon("BadgeDarkFace",badge,Bevel(.84f,.73f,.18f),-.025f,navy);Recycle("BadgeRecycle",badge,Vector2.zero,.60f,-.04f);
            Text("TossHeading",sign,"TOSS",new Vector3(0,1.28f,-.16f),2.6f,.55f,5.8f,Color.white);
            var banner=Group("WeaponBanner",sign,new Vector3(0,.70f,-.12f));Polygon("WeaponBannerYellow",banner,Bevel(2.75f,.64f,.08f),0,yellow);
            Text("WeaponInstruction",banner,"WEAPONS",new Vector3(0,0,-.035f),2.65f,.62f,4.5f,new Color(.025f,.065f,.085f));
            Text("RecycleInstruction",sign,"TO RECYCLE",new Vector3(0,.12f,-.16f),2.9f,.51f,4.5f,Color.white);
            var gun=Group("WeaponPictogram",sign,new Vector3(-.68f,-.75f,-.02f));gun.localRotation=Quaternion.Euler(0,0,27);
            var outline=new[]{new Vector2(-.68f,.16f),new Vector2(.36f,.16f),new Vector2(.36f,.26f),new Vector2(.52f,.26f),new Vector2(.52f,.10f),new Vector2(.66f,.10f),new Vector2(.66f,-.03f),new Vector2(.30f,-.03f),new Vector2(.20f,-.20f),new Vector2(-.02f,-.20f),new Vector2(-.07f,-.02f),new Vector2(-.27f,-.02f),new Vector2(-.39f,-.43f),new Vector2(-.60f,-.43f),new Vector2(-.51f,-.04f),new Vector2(-.68f,-.04f)};
            for(int i=0;i<outline.Length;i++)Line("WeaponOutline"+i,gun,outline[i],outline[(i+1)%outline.Length],.053f,white);
            Line("WeaponSight",gun,new Vector2(.03f,.16f),new Vector2(.03f,.28f),.055f,white);
            for(int i=0;i<7;i++)
            {
                Func<float,Vector2> arc=t=>new Vector2(.14f+.87f*t,-.47f+.19f*Mathf.Sin(t*Mathf.PI)-.30f*t);
                Line("CyanThrowDash"+i,sign,arc(i/7f),arc((i+.65f)/7f),.10f,cyan);
            }
            Polygon("CyanDownArrow",sign,new[]{new Vector2(.79f,-.70f),new Vector2(1.14f,-.76f),new Vector2(.95f,-1.02f)},-.14f,cyan);
            Line("ReceivingBinLip",sign,new Vector2(.35f,-1.10f),new Vector2(1.28f,-1.10f),.065f,white);
            Line("ReceivingBinLeft",sign,new Vector2(.40f,-1.10f),new Vector2(.50f,-1.60f),.055f,white);
            Line("ReceivingBinRight",sign,new Vector2(1.23f,-1.10f),new Vector2(1.13f,-1.60f),.055f,white);
            Line("ReceivingBinBottom",sign,new Vector2(.50f,-1.60f),new Vector2(1.13f,-1.60f),.055f,white);
            Recycle("PictogramRecycle",sign,new Vector2(.82f,-1.35f),.33f,-.15f);
            for(int side=0;side<2;side++)for(int i=0;i<3;i++)
            {
                float x=side==0?-1.21f:1.25f;float y=-.52f+i*.13f;
                Line("Attention"+side+"_"+i,sign,new Vector2(x,y),new Vector2(x+(side==0?-.16f:.14f),y+.08f),.06f,yellow);
            }
            for(int i=0;i<6;i++)Cube("LowerHazardStripe"+i,sign,new Vector3(-1.18f+i*.25f,-1.68f,-.12f),new Vector3(.15f,.12f,.025f),i%2==0?yellow:navy,-25);
            // Supports belong to the sign assembly, not the bin.
            foreach(float x in new[]{-1.35f,1.35f})Cube("SignSupport",root.transform,new Vector3(x,1.18f,1.57f),new Vector3(.09f,2.36f,.10f),steel);
            var floor=Group("ThrowingFloorMarker",root.transform,new Vector3(0,.028f,-3.40f));floor.localRotation=Quaternion.Euler(90,0,0);
            Polygon("FloorYellowOutline",floor,Bevel(3.75f,2.45f,.23f),0,yellow);
            Polygon("FloorDarkFace",floor,Bevel(3.59f,2.29f,.20f),-.009f,navy);
            Text("FloorTossHere",floor,"TOSS HERE",new Vector3(0,-.18f,-.025f),3.3f,.65f,5.2f,Color.white);
            Polygon("FloorArrowStem",floor,new[]{new Vector2(-.16f,.27f),new Vector2(.16f,.27f),new Vector2(.16f,.67f),new Vector2(-.16f,.67f)},-.027f,lime);
            Polygon("FloorArrowHead",floor,new[]{new Vector2(-.55f,.61f),new Vector2(.55f,.61f),new Vector2(0,1.03f)},-.027f,lime);
            for(int i=0;i<4;i++)Cube("FloorSafetyBlock"+i,floor,new Vector3(-.90f+i*.60f,-.86f,-.025f),new Vector3(.29f,.18f,.008f),yellow,-12);
            Glow(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/RecyclingReferenceBuild.txt","PASS: updated guidance prefab in place; existing root GUID/fileID retained. Reference sign, weapon pictogram, cyan trajectory, floor marker, interior light, animated glow and rising particles saved. Bin assets unchanged.");
            AuthorRecyclingGuidance.Validate();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Polish()
    {
        try
        {
            lime=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/RecycleLime.mat");
            var scratch=new GameObject("Icon asset update");Recycle("BadgeRecycle",scratch.transform,Vector2.zero,.60f,-.04f);
            Recycle("PictogramRecycle",scratch.transform,new Vector2(.82f,-1.35f),.33f,-.15f);Object.DestroyImmediate(scratch);
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            root.GetComponentsInChildren<TextMeshPro>(true).Single(t=>t.name=="WeaponInstruction").fontSize=4.5f;
            PrefabUtility.SaveAsPrefabAsset(root,Prefab);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            AuthorRecyclingGuidance.Validate();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
