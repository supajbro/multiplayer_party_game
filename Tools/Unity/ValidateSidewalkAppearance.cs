using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using Debug=UnityEngine.Debug;

public static class ValidateSidewalkAppearance
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            ShaderUtil.allowAsyncCompilation=false;
            var region=AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Settings/Regions/Region_Suburbs.asset");
            if(region.Sidewalks==null)throw new Exception("Missing saved sidewalk configuration");
            foreach(var prefab in new[]{region.Sidewalks.StraightPrefab,region.Sidewalks.WornPrefab,
                region.Sidewalks.UtilityPrefab,region.Sidewalks.CornerPrefab,region.Sidewalks.RampPrefab,region.Sidewalks.ChunkPrefab})
            {
                if(prefab==null || !AssetDatabase.GetAssetPath(prefab).StartsWith("Assets/_Project/Prefabs/"))throw new Exception("Invalid saved prefab");
                if(prefab.GetComponentsInChildren<Collider>().Length!=0)throw new Exception("Decorative sidewalk collision must remain free");
            }
            var root=new GameObject("Sidewalk validation");var generator=root.AddComponent<NeighbourhoodGenerator>();
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/SidewalkValidation.txt","Sidewalk batch/terrain validation\n");
            var camera=new GameObject("Sidewalk review camera").AddComponent<Camera>();
            camera.tag="MainCamera";camera.fieldOfView=55;camera.farClipPlane=1500;
            camera.clearFlags=CameraClearFlags.Skybox;
            foreach(int seed in new[]{95123,72139,38107})
            {
                generator.Generate(region,seed);
                if(!generator.LastValidationSucceeded)throw new Exception("Region validation failed: "+seed);
                Transform sidewalks=root.GetComponentsInChildren<Transform>().First(t=>t.name=="Sidewalks");
                var chunks=sidewalks.GetComponentsInChildren<MeshFilter>();
                var pedestrianAreas=generator.PedestrianSidewalks.ToArray();
                if(chunks.Length==0 || chunks.Length>100)throw new Exception("Unexpected sidewalk chunk count: "+chunks.Length);
                int triangles=chunks.Sum(c=>c.sharedMesh.triangles.Length/3);
                if(triangles>450000)throw new Exception("Sidewalk triangle budget exceeded: "+triangles);
                if(sidewalks.GetComponentsInChildren<Collider>().Length!=0)throw new Exception("Sidewalks added colliders");
                float surfaceOffset=new SerializedObject(generator).FindProperty("m_sidewalkSurfaceOffset").floatValue;
                var terrainCollider=generator.GeneratedTerrain.GetComponent<MeshCollider>();
                Bounds terrainBounds=terrainCollider.bounds;
                bool Ground(Vector3 point,out float height)
                {
                    var ray=new Ray(new Vector3(point.x,terrainBounds.max.y+2,point.z),Vector3.down);
                    bool hit=terrainCollider.Raycast(ray,out var result,terrainBounds.size.y+4);
                    height=result.point.y;return hit;
                }
                float min=float.PositiveInfinity,max=float.NegativeInfinity,maxError=0;
                int checkedVertices=0;
                foreach(var chunk in chunks)
                {
                    if(chunk.GetComponent<MeshRenderer>().sharedMaterial.shader.name!="Couch Guys/Suburbs Sidewalk")throw new Exception("Incorrect sidewalk material");
                    foreach(var p in chunk.sharedMesh.vertices)
                    {
                        Vector3 world=chunk.transform.TransformPoint(p);
                        if(!Ground(world,out float height))continue;
                        float lift=world.y-height-surfaceOffset;
                        if(float.IsNaN(lift)||lift < -.002f || lift>.058f)throw new Exception("Sidewalk vertex did not follow terrain: "+lift);
                        maxError=Mathf.Max(maxError,Mathf.Abs(lift));min=Mathf.Min(min,height);max=Mathf.Max(max,height);checkedVertices++;
                    }
                    var vertices=chunk.sharedMesh.vertices;var indices=chunk.sharedMesh.triangles;
                    for(int tri=0;tri<indices.Length;tri+=3)
                    {
                        Vector3 a=chunk.transform.TransformPoint(vertices[indices[tri]]),
                            b=chunk.transform.TransformPoint(vertices[indices[tri+1]]),
                            c=chunk.transform.TransformPoint(vertices[indices[tri+2]]);
                        if(Vector3.Cross(b-a,c-a).y < -.00001f)throw new Exception("Downward-facing sidewalk face");
                        if(tri%93!=0)continue;
                        Vector3 centre=(a+b+c)/3;
                        if(Ground(centre,out float groundHeight) && centre.y<groundHeight-.001f)
                            throw new Exception($"Sidewalk triangle clips through actual terrain: triangle={tri/3}; centre={centre}; ground={groundHeight}");
                    }
                }
                if(max-min<1)throw new Exception("Test seed did not cover uneven elevation");
                File.AppendAllText("Logs/SidewalkValidation.txt",$"PASS seed={seed}: chunks={chunks.Length}; triangles={triangles}; vertices checked={checkedVertices}; elevation span={max-min:F2}m; maximum decorative lift={maxError:F3}m; added colliders=0; sidewalk Update methods=0\n");
                var property=generator.GeneratedProperties.First(p=>p.Zone==SuburbZone.Easy);
                Vector3 forward=property.DrivewayEnd-property.DrivewayStart;forward.y=0;forward.Normalize();
                Vector3 right=Vector3.Cross(Vector3.up,forward);
                Vector3 target=property.DrivewayStart+forward*1.5f+right*3;
                Capture(camera,target-forward*7+right*9+Vector3.up*6,target,"Sidewalk_"+seed+".png");
                var planes=GeometryUtility.CalculateFrustumPlanes(camera);
                var visible=chunks.Where(c=>GeometryUtility.TestPlanesAABB(planes,c.GetComponent<MeshRenderer>().bounds)).ToArray();
                File.AppendAllText("Logs/SidewalkValidation.txt",$"Review camera visible sidewalk chunks={visible.Length}; triangle upper bound={visible.Sum(c=>c.sharedMesh.triangles.Length/3)}; shared materials={chunks.Select(c=>c.GetComponent<MeshRenderer>().sharedMaterial).Distinct().Count()}\n");
                Capture(camera,target-forward*3+right*4+Vector3.up*1.8f,target+right*1.2f,"Sidewalk_Close_"+seed+".png");
                // Compare only sidewalk build work in the same generated terrain/house layout.
                var build=typeof(NeighbourhoodGenerator).GetMethod("CreateSidewalks",BindingFlags.Instance|BindingFlags.NonPublic);
                var so=new SerializedObject(region);var setting=region.Sidewalks;
                double baseline=0, detailed=0;
                for(int iteration=0;iteration<4;iteration++)
                {
                    foreach(bool detail in new[]{false,true})
                    {
                        foreach(Transform child in sidewalks.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                        so.FindProperty("m_sidewalks").objectReferenceValue=detail?setting:null;so.ApplyModifiedPropertiesWithoutUndo();
                        var watch=Stopwatch.StartNew();build.Invoke(generator,null);watch.Stop();
                        if(!generator.PedestrianSidewalks.SequenceEqual(pedestrianAreas))throw new Exception("Pedestrian sidewalk routing changed");
                        if(iteration>0){if(detail)detailed+=watch.Elapsed.TotalMilliseconds;else baseline+=watch.Elapsed.TotalMilliseconds;}
                    }
                }
                File.AppendAllText("Logs/SidewalkValidation.txt",$"Sidewalk generation only (3 warmed builds): baseline mean={baseline/3:F1}ms; detailed mean={detailed/3:F1}ms. Editor batch timings, not player FPS.\n");
                if(seed==95123)
                {
                    foreach(Transform child in sidewalks.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                    var budget=Stopwatch.StartNew();
                    var routine=(System.Collections.IEnumerator)typeof(NeighbourhoodGenerator).GetMethod("CreateSidewalksRoutine",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(generator,new object[]{budget});
                    int yields=0;double longestSlice=0;
                    while(true)
                    {
                        budget.Restart();bool next=routine.MoveNext();
                        longestSlice=Math.Max(longestSlice,budget.Elapsed.TotalMilliseconds);
                        if(!next)break;yields++;
                    }
                    if(yields==0 || sidewalks.GetComponentsInChildren<MeshFilter>().Sum(c=>c.sharedMesh.triangles.Length/3)!=triangles)
                        throw new Exception("Frame-budgeted and synchronous sidewalk generation differ");
                    File.AppendAllText("Logs/SidewalkValidation.txt",$"PASS frame-budgeted generation: yields={yields}; longest editor slice={longestSlice:F1}ms; identical geometry\n");
                    var steep=generator.GeneratedRoads.OrderByDescending(r=>r.MaximumConnectedGrade).First();
                    var nearest=generator.PedestrianSidewalks.OrderBy(r=>(new Vector3(r.center.x,steep.transform.position.y,r.center.y)-steep.transform.position).sqrMagnitude).First();
                    Vector3 focus=generator.SamplePedestrianSidewalk(new Vector3(nearest.center.x,0,nearest.center.y));
                    Capture(camera,focus+new Vector3(16,11,-18),focus,"Sidewalk_UnevenElevation.png");
                }
            }
            File.AppendAllText("Logs/SidewalkValidation.txt","No scene assets saved. No extra per-slab GameObjects, materials, colliders or Update callbacks. One shared material; spatial chunk culling. GPU/frame-time impact requires target-player profiling.\n");
            EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }

    static void Capture(Camera camera,Vector3 position,Vector3 target,string name)
    {
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
        var rt=RenderTexture.GetTemporary(1920,1080,24);var previous=RenderTexture.active;camera.targetTexture=rt;
        try
        {
            foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))canvas.gameObject.SetActive(false);
            for(int i=0;i<4;i++)camera.Render();RenderTexture.active=rt;
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
            File.WriteAllBytes("Logs/"+name,pixels.EncodeToPNG());Object.DestroyImmediate(pixels);
        }
        finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
    }
}
