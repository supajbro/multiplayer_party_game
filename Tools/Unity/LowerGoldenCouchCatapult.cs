// Explicit saved-prefab migration and batch validation; never an import hook.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class LowerGoldenCouchCatapult
{
    const string Path="Assets/_Project/Prefabs/Environment/GoldenCouchCatapult.prefab";
    public static void Present(GoldenCouchCatapult logic,float elapsed,float heading=90)
    {
        typeof(GoldenCouchCatapult).GetMethod("PresentCycle",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(logic,new object[]{elapsed,10f,45f,heading});
    }
    public static void Upgrade()
    {
        try
        {
            var root=PrefabUtility.LoadPrefabContents(Path);
            var logic=root.GetComponent<GoldenCouchCatapult>();var data=new SerializedObject(logic);
            var yaw=(Transform)data.FindProperty("m_yaw").objectReferenceValue;
            var couch=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="Couch");
            float oldHeight=root.transform.InverseTransformPoint(couch.position).y;
            Present(logic,0);
            float delta=root.transform.InverseTransformPoint(couch.position).y-oldHeight;
            var hulls=data.FindProperty("m_boardingColliders");
            for(int i=0;i<hulls.arraySize;i++)
                if(hulls.GetArrayElementAtIndex(i).objectReferenceValue is BoxCollider box)
                    box.center+=Vector3.up*delta;
            ((BoxCollider)data.FindProperty("m_launchZone").objectReferenceValue).center+=Vector3.up*delta;
            foreach(var t in root.GetComponentsInChildren<Transform>().ToArray())
                if(t!=null && (t.name.StartsWith("Jump step ") || t.name.StartsWith("Gold tread ")))
                    Object.DestroyImmediate(t.gameObject);
            // This hull belonged to the raised rotating plate. That plate now
            // stows inside the housing, so its old static hull would be invisible footing.
            foreach(var collider in root.GetComponentsInChildren<MeshCollider>())
                if(collider.sharedMesh!=null && collider.sharedMesh.name=="Catapult_Collision_1.85")
                    Object.DestroyImmediate(collider.gameObject);
            PrefabUtility.SaveAsPrefabAsset(root,Path);PrefabUtility.UnloadPrefabContents(root);AssetDatabase.SaveAssets();
            Debug.Log("Saved low boarding pose, removed climbing platforms, preserved prefab GUID and references.");
            Validate();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void Validate()
    {
        try
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Path));
            var logic=root.GetComponent<GoldenCouchCatapult>();var data=new SerializedObject(logic);
            var yaw=(Transform)data.FindProperty("m_yaw").objectReferenceValue;
            var couch=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="Couch");
            var seat=root.transform.Find("Seat collision").GetComponent<BoxCollider>();
            void Check(bool ok,string text){if(!ok)throw new Exception(text);File.AppendAllText("Logs/CatapultLoweringValidation.txt","PASS "+text+"\n");}
            File.WriteAllText("Logs/CatapultLoweringValidation.txt","Lowered boarding and smooth heading validation\n");
            Check(!root.GetComponentsInChildren<Transform>().Any(t=>t.name.StartsWith("Jump step ")||t.name.StartsWith("Gold tread ")),"no added climbing steps");
            Present(logic,0);float low=couch.position.y;
            Check(Mathf.Abs(seat.center.y+.15f-(low+.79f))<.02f,"boarding collider aligns with lowered cushions");
            Check(seat.center.y+.15f-1.15f<1.0f,"seat reachable from existing base with a standard jump");
            Present(logic,12.6f,0);float raisedHeight=couch.position.y;
            foreach(float heading in new[]{0f,1f,90f,179f,181f,359f})
            {
                Present(logic,12.6f,heading);
                Check(Mathf.Abs(couch.position.y-raisedHeight)<.001f,"yaw stays horizontal at "+heading+" degrees");
                Present(logic,11.9999f,heading);Quaternion previous=yaw.localRotation;Vector3 position=root.transform.InverseTransformPoint(yaw.position);
                float largestTurn=0,largestMove=0;
                for(float time=12;time<14.71f;time+=1f/120f)
                {
                    Present(logic,time,heading);
                    largestTurn=Mathf.Max(largestTurn,Quaternion.Angle(previous,yaw.localRotation));
                    Vector3 current=root.transform.InverseTransformPoint(yaw.position);
                    largestMove=Mathf.Max(largestMove,Vector3.Distance(position,current));
                    previous=yaw.localRotation;position=current;
                }
                Check(largestTurn<5f && largestMove<.06f,"continuous launch/reset heading and lift at "+heading+" degrees");
                Check(Quaternion.Angle(yaw.localRotation,Quaternion.identity)<.01f,"neutral heading restored without snapping");
                Check(Mathf.Abs(couch.position.y-low)<.001f,"couch returns to low boarding height");
            }
            Present(logic,12.6f);Check(couch.position.y>low+2,"launch pose raises the complete mechanism");
            Present(logic,0);Object.DestroyImmediate(root);
            ValidateCatapultGameplay.PhysicsOnly();
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
