using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class ExportBatTelegraphRig
{
    [Serializable] public class Bone {public string name,path,parent;public Vector3 position;public Quaternion rotation,localRotation,parentRotation;}
    [Serializable] public class Surface {public string name,bone;public Vector3[] vertices;public int[] triangles;public Color color;}
    [Serializable] public class Rig {public Bone[] bones;public Surface[] surfaces;public Vector3 grip;public Quaternion batRotation;public Vector3 batForward;public float gripSpacing;public string hand;}
    public static void Run()
    {
        var player=PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/Player.prefab");
        try
        {
            var animator=player.GetComponentsInChildren<Animator>(true).First(a=>a.runtimeAnimatorController&&a.runtimeAnimatorController.animationClips.Any(c=>c.name=="Bat_Ready"));
            animator.Rebind();animator.Update(0);
            var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name=="Idle"||c.name.EndsWith("|Idle"));
            if(idle)idle.SampleAnimation(animator.gameObject,0);
            animator.runtimeAnimatorController.animationClips.First(c=>c.name=="Bat_Ready").SampleAnimation(animator.gameObject,0);
            var allBones=animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r=>r.bones).Where(b=>b).Distinct().ToArray();
            var names=new[]{"Torso","Head","UpperArm_R","LowerArm_R","Hand_R","UpperArm_L","LowerArm_L","Hand_L"};
            var bones=names.Select(n=>allBones.First(b=>b.name==n)).ToArray();
            var bat=animator.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Weapon_BaseballBat");
            var hand=bat.GetComponentsInParent<Transform>(true).First(t=>bones.Contains(t));
            var data=new Rig{hand=hand.name,bones=bones.Select(b=>new Bone{name=b.name,path=AnimationUtility.CalculateTransformPath(b,animator.transform),parent=b.parent.name,position=player.transform.InverseTransformPoint(b.position),rotation=Quaternion.Inverse(player.transform.rotation)*b.rotation,localRotation=b.localRotation,parentRotation=Quaternion.Inverse(player.transform.rotation)*b.parent.rotation}).ToArray(),grip=player.transform.InverseTransformPoint(bat.position),batRotation=Quaternion.Inverse(player.transform.rotation)*bat.rotation,batForward=player.transform.InverseTransformDirection(bat.forward),gripSpacing=.095f};
            var surfaces=new List<Surface>();
            foreach(var renderer in animator.GetComponentsInChildren<Renderer>(true))
            {
                if(renderer is TrailRenderer||renderer is ParticleSystemRenderer)continue;
                bool isBat=renderer.transform.IsChildOf(bat);
                if(isBat&&renderer.name.Contains("LOD")&&!renderer.name.EndsWith("LOD0"))continue;
                if(!isBat&&renderer.transform.GetComponentsInParent<Transform>(true).Any(t=>t.name.StartsWith("Weapon_")||t.name.StartsWith("Held_")))continue;
                Mesh mesh=null;string bone;Vector3[] skinnedWorld=null;
                if(renderer is SkinnedMeshRenderer skin)
                {
                    mesh=new Mesh();skin.BakeMesh(mesh);
                    var weights=skin.sharedMesh.boneWeights;var totals=new Dictionary<int,float>();
                    var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*skin.sharedMesh.bindposes[i]).ToArray();
                    var sourceVertices=skin.sharedMesh.vertices;skinnedWorld=new Vector3[sourceVertices.Length];
                    for(int v=0;v<sourceVertices.Length;v++)
                    {
                        var w=weights[v];var p=sourceVertices[v];
                        skinnedWorld[v]=player.transform.InverseTransformPoint(matrices[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0+matrices[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1+matrices[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2+matrices[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3);
                    }
                    foreach(var w in weights){if(!totals.ContainsKey(w.boneIndex0))totals[w.boneIndex0]=0;totals[w.boneIndex0]+=w.weight0;}
                    var bound=totals.Count>0?skin.bones[totals.OrderByDescending(p=>p.Value).First().Key]:null;
                    while(bound&&!names.Contains(bound.name))bound=bound.parent;
                    bone=bound?bound.name:null;
                }
                else {var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;mesh=Object.Instantiate(filter.sharedMesh);bone=isBat?hand.name:null;}
                var vertices=skinnedWorld??mesh.vertices.Select(v=>player.transform.InverseTransformPoint(renderer.transform.TransformPoint(v))).ToArray();
                for(int i=0;i<mesh.subMeshCount;i++)
                {
                    var material=renderer.sharedMaterials[Mathf.Min(i,renderer.sharedMaterials.Length-1)];
                    Color color=material&&material.HasProperty("_BaseColor")?material.GetColor("_BaseColor"):material?material.color:Color.gray;
                    if(renderer.name=="FaceDisplay")color=new Color(.01f,.02f,.03f);
                    surfaces.Add(new Surface{name=renderer.name+"_"+i,bone=bone,vertices=vertices,triangles=mesh.GetTriangles(i),color=color});
                }
                Object.DestroyImmediate(mesh);
            }
            data.surfaces=surfaces.ToArray();
            var output=Path.GetFullPath("../../ArtSource/Animations/BaseballBatTelegraph");Directory.CreateDirectory(output);
            File.WriteAllText(output+"/UnityRig.json",JsonUtility.ToJson(data));
            File.WriteAllText(output+"/RigSummary.txt",string.Join("\n",data.bones.Select(b=>$"{b.name}: {b.position} parent {b.parent}"))+"\nGrip "+data.grip+" forward "+data.batForward);
        }
        finally{PrefabUtility.UnloadPrefabContents(player);}
        EditorApplication.Exit(0);
    }
}
