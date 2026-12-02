using System;
using System.IO;
using System.Linq;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
public static class AuthorGoldenCouchCatapultGameplay
{
    public const string PrefabPath="Assets/_Project/Prefabs/Environment/GoldenCouchCatapult.prefab";
    public const string SettingsPath="Assets/_Project/Resources/GoldenCouchCatapultSettings.asset";
    static void Ref(Object target,string name,Object value){var so=new SerializedObject(target);so.FindProperty(name).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static BoxCollider Box(Transform parent,string name,Vector3 centre,Vector3 size)
    {var go=new GameObject(name);go.transform.SetParent(parent,false);var c=go.AddComponent<BoxCollider>();c.center=centre;c.size=size;return c;}
    static void Cylinder(Transform parent,float radius,float bottom,float top)
    {
        const int n=32;var v=new Vector3[n*2+2];var t=new int[n*12];
        for(int i=0;i<n;i++){float a=i*Mathf.PI*2/n;v[i]=new Vector3(Mathf.Cos(a)*radius,bottom,Mathf.Sin(a)*radius);v[i+n]=new Vector3(v[i].x,top,v[i].z);}
        v[n*2]=Vector3.up*bottom;v[n*2+1]=Vector3.up*top;
        for(int i=0;i<n;i++){int j=(i+1)%n,k=i*12;int[] q={i,i+n,j+n,i,j+n,j,n*2,i,j,n*2+1,j+n,i+n};for(int z=0;z<12;z++)t[k+z]=q[z];}
        var mesh=new Mesh{name="Catapult_Collision_"+radius};mesh.vertices=v;mesh.triangles=t;mesh.RecalculateNormals();mesh.RecalculateBounds();
        string path="Assets/_Project/Models/GoldenCouchCatapult/Collision/"+mesh.name+".asset";AssetDatabase.CreateAsset(mesh,path);
        var go=new GameObject(mesh.name);go.transform.SetParent(parent,false);go.AddComponent<MeshCollider>().sharedMesh=mesh;
    }
    public static void Build()
    {
        try
        {
            if(File.Exists(PrefabPath))throw new Exception("Prefab already exists; explicit authoring will not replace Inspector customizations.");
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));Directory.CreateDirectory("Assets/_Project/Models/GoldenCouchCatapult/Collision");Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));AssetDatabase.Refresh();
            var settings=ScriptableObject.CreateInstance<GoldenCouchCatapultSettings>();AssetDatabase.CreateAsset(settings,SettingsPath);
            var root=new GameObject("GoldenCouchCatapult");var logic=root.AddComponent<GoldenCouchCatapult>();
            var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/GoldenCouchCatapult/GoldenCouchCatapult.fbx"));model.transform.SetParent(root.transform,false);
            foreach(var animator in model.GetComponentsInChildren<Animator>())Object.DestroyImmediate(animator);
            var renderer=model.GetComponentInChildren<SkinnedMeshRenderer>();renderer.updateWhenOffscreen=true;
            var bones=model.GetComponentsInChildren<Transform>();var couch=bones.Single(t=>t.name=="Couch");var yaw=bones.Single(t=>t.name=="Yaw");
            var clips=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Models/GoldenCouchCatapult/GoldenCouchCatapult.fbx").OfType<AnimationClip>().ToArray();
            var angle=clips.Single(c=>c.name=="LaunchAngle");angle.SampleAnimation(model,angle.length*.2f);
            Vector3 seat=root.transform.InverseTransformPoint(couch.position);
            Cylinder(root.transform,3.65f,0,.65f);Cylinder(root.transform,2.45f,.65f,1.15f);Cylinder(root.transform,1.85f,1.15f,1.55f);
            for(int i=0;i<4;i++)Box(root.transform,"Front stairs "+i,new Vector3(0,.075f*(i+1),-3.75f+i*.3f),new Vector3(2.35f,.15f*(i+1),1));
            var hulls=new System.Collections.Generic.List<Collider>();
            hulls.Add(Box(root.transform,"Seat collision",seat+new Vector3(0,.64f,-.18f),new Vector3(4.75f,.30f,1.36f)));
            hulls.Add(Box(root.transform,"Back collision",seat+new Vector3(0,1.2f,.77f),new Vector3(5.35f,1.65f,.42f)));
            foreach(int side in new[]{-1,1})hulls.Add(Box(root.transform,"Arm collision",seat+new Vector3(side*2.79f,1,0),new Vector3(.75f,1.5f,1.9f)));
            var zone=Box(root.transform,"Launch zone",seat+new Vector3(0,1.05f,-.15f),new Vector3(5.1f,2.4f,2.1f));zone.isTrigger=true;
            var gold=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/GoldenCouchCatapult/Materials/GCC_PolishedGold.mat");
            var dark=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/GoldenCouchCatapult/Materials/GCC_Graphite.mat");
            Vector3[] steps={new Vector3(-5.2f,.65f,.6f),new Vector3(-5.2f,1.35f,2.2f),new Vector3(-5.2f,2.05f,3.8f),new Vector3(-3.6f,2.75f,3.8f),new Vector3(-2f,3.45f,2.2f)};
            for(int i=0;i<steps.Length;i++)
            {
                var column=GameObject.CreatePrimitive(PrimitiveType.Cube);column.name="Jump step "+(i+1);column.transform.SetParent(root.transform,false);
                steps[i].z=-steps[i].z;
                column.transform.localPosition=new Vector3(steps[i].x,steps[i].y*.5f,steps[i].z);column.transform.localScale=new Vector3(1.4f,steps[i].y,1.4f);column.GetComponent<Renderer>().sharedMaterial=dark;
                var tread=GameObject.CreatePrimitive(PrimitiveType.Cube);tread.name="Gold tread "+(i+1);tread.transform.SetParent(root.transform,false);tread.transform.localPosition=steps[i]+Vector3.up*.015f;tread.transform.localScale=new Vector3(1.45f,.1f,1.45f);tread.GetComponent<Renderer>().sharedMaterial=gold;Object.DestroyImmediate(tread.GetComponent<Collider>());
            }
            var light=GameObject.CreatePrimitive(PrimitiveType.Cube);light.name="Cycle warning light";light.transform.SetParent(root.transform,false);light.transform.localPosition=new Vector3(0,1.16f,-2.61f);light.transform.localScale=new Vector3(1.1f,.08f,.06f);Object.DestroyImmediate(light.GetComponent<Collider>());
            light.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/GoldenCouchCatapult/Materials/GCC_CyanEmission.mat");
            Ref(logic,"m_settings",settings);Ref(logic,"m_model",model);Ref(logic,"m_yaw",yaw);Ref(logic,"m_launchZone",zone);Ref(logic,"m_angleClip",angle);Ref(logic,"m_warningLight",light.GetComponent<Renderer>());
            var serialized=new SerializedObject(logic);var array=serialized.FindProperty("m_boardingColliders");array.arraySize=hulls.Count;for(int i=0;i<hulls.Count;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=hulls[i];serialized.ApplyModifiedPropertiesWithoutUndo();
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);Ref(settings,"m_prefab",prefab);AssetDatabase.SaveAssets();Object.DestroyImmediate(root);
            File.WriteAllText("Logs/CatapultAuthoring.txt","Saved configurable prefab, compound collision hulls, five jump steps, cycle settings and serialized rig references.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void RefineBoarding()
    {
        var root=PrefabUtility.LoadPrefabContents(PrefabPath);
        Vector3 seat=root.transform.InverseTransformPoint(root.GetComponentsInChildren<Transform>().Single(t=>t.name=="Couch").position);
        foreach(var collider in root.GetComponentsInChildren<BoxCollider>())
        {
            if(collider.name.StartsWith("Front stairs")){var p=collider.center;p.z=-Mathf.Abs(p.z);collider.center=p;}
            if(collider.name=="Seat collision")collider.center=seat+new Vector3(0,.64f,-.18f);
            if(collider.name=="Back collision")collider.center=seat+new Vector3(0,1.2f,.77f);
            if(collider.name=="Launch zone")collider.center=seat+new Vector3(0,1.05f,-.15f);
        }
        foreach(var t in root.GetComponentsInChildren<Transform>())
            if(t.name.StartsWith("Jump step") || t.name.StartsWith("Gold tread") || t.name=="Cycle warning light")
            {var p=t.localPosition;p.z=-Mathf.Abs(p.z);t.localPosition=p;}
        Vector3[] steps={new Vector3(-5.2f,.65f,-.6f),new Vector3(-5.2f,1.35f,-2.2f),new Vector3(-5.2f,2.05f,-3.8f),new Vector3(-3.6f,2.75f,-3.8f),new Vector3(-2f,3.45f,-2.2f)};
        for(int i=0;i<steps.Length;i++)
        {
            var step=root.transform.Find("Jump step "+(i+1));step.localPosition=new Vector3(steps[i].x,steps[i].y*.5f,steps[i].z);
            root.transform.Find("Gold tread "+(i+1)).localPosition=steps[i]+Vector3.up*.015f;
        }
        PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
}
