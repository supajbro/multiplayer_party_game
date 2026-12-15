using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Couch;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Editor
{
    /// <summary>Explicit authoring only. Never runs on import, reload or entering Play mode.</summary>
    public static class MediumCouchAuthoring
    {
        public const string Prefabs = "Assets/_Project/Prefabs/Couches/Medium";
        private const string Models = "Assets/_Project/Models/Couch/Medium";
        private static readonly string[] ModelsByName =
        {
            "medium_couch_01_chesterfield", "medium_couch_02_harbour_chaise", "medium_couch_03_sunset_club"
        };

        [MenuItem("Couch Guys/Couches/Create Missing Medium Couch Assets")]
        public static void Author()
        {
            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            for (int i = 0; i < ModelsByName.Length; i++)
            {
                string path = $"{Prefabs}/MediumCouch_{i + 1:00}.prefab";
                // Existing Inspector changes are authoritative, even on an explicit rerun.
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;
                string modelPath = $"{Models}/{ModelsByName[i]}.fbx";
                var root = new GameObject($"MediumCouch_{i + 1:00}");
                try
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    if (asset == null) throw new Exception("Missing model: " + modelPath);
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    model.transform.SetParent(root.transform, false);
                    // Scale the saved model child, leaving the profile and grab coordinates
                    // in couch-root metres. Existing prefabs are never overwritten.
                    var sourceBounds = model.GetComponentsInChildren<Renderer>(true)
                        .Single(r => r.name.EndsWith("LOD0")).bounds;
                    float scale = 2.24f / sourceBounds.size.x;
                    model.transform.localScale = new Vector3(scale, scale,
                        Mathf.Min(scale, 1.10f / sourceBounds.size.z));
                    foreach (var old in model.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(old);
                    var levels = new LOD[3];
                    for (int level = 0; level < 3; level++)
                    {
                        var renderers = model.GetComponentsInChildren<Renderer>(true)
                            .Where(r => r.name.EndsWith($"LOD{level}")).ToArray();
                        if (renderers.Length != 1) throw new Exception(modelPath + " missing LOD " + level);
                        foreach (var renderer in renderers)
                        {
                            renderer.gameObject.SetActive(true);
                            renderer.enabled = true;
                        }
                        levels[level] = new LOD(new[] { .55f, .25f, .065f }[level], renderers);
                    }
                    var lods = root.AddComponent<LODGroup>();
                    lods.SetLODs(levels);
                    lods.RecalculateBounds();
                    var bounds = levels[0].renderers[0].bounds;
                    var profile = new SerializedObject(root.AddComponent<CouchVisualBounds>());
                    profile.FindProperty("m_collisionBounds").boundsValue = new Bounds(
                        root.transform.InverseTransformPoint(bounds.center), bounds.size);
                    WriteGrabPoints(root, bounds, profile);
                    profile.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            Validate();
        }

        // Sample each side independently: the chaise and curved couch do not
        // follow a rectangular outline. Keep hands just outside actual upholstery.
        private static void WriteGrabPoints(GameObject root, Bounds bounds, SerializedObject profile)
        {
            var renderer = root.GetComponentsInChildren<MeshRenderer>(true)
                .Single(r => r.name.EndsWith("LOD0"));
            var probe = renderer.gameObject.AddComponent<MeshCollider>();
            try
            {
                probe.sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Physics.SyncTransforms();
                profile.FindProperty("m_overrideGrabPoints").boolValue = true;
                string[] names = { "frontLeft", "frontRight", "rearLeft", "rearRight" };
                for (int i = 0; i < names.Length; i++)
                {
                    float side = i < 2 ? -1f : 1f;
                    var local = new Vector3(bounds.center.x + (i % 2 == 0 ? -1f : 1f) * bounds.extents.x * .70f,
                        Mathf.Min(.34f, bounds.size.y * .35f), bounds.center.z + side * (bounds.extents.z + 1f));
                    var ray = new Ray(root.transform.TransformPoint(local), root.transform.TransformDirection(Vector3.back * side));
                    if (!probe.Raycast(ray, out var hit, bounds.size.z + 2f))
                        throw new Exception($"No couch surface at grab point {names[i]} on {root.name}");
                    var point = root.transform.InverseTransformPoint(hit.point) + Vector3.forward * side * .065f;
                    profile.FindProperty($"m_{names[i]}GrabPosition").vector3Value = point;
                }
            }
            finally { Object.DestroyImmediate(probe); }
        }

        [MenuItem("Couch Guys/Couches/Align Medium Couch Grab Points")]
        public static void AlignGrabPoints()
        {
            for (int i = 1; i <= 3; i++)
            {
                string path = $"{Prefabs}/MediumCouch_{i:00}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var component = root.GetComponent<CouchVisualBounds>();
                    var profile = new SerializedObject(component);
                    WriteGrabPoints(root, component.CollisionBounds, profile);
                    profile.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        [MenuItem("Couch Guys/Couches/Validate Medium Couch Assets")]
        public static void Validate()
        {
            var lines = new List<string>();
            for (int i = 1; i <= 3; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/MediumCouch_{i:00}.prefab");
                if (prefab == null) throw new Exception("Missing Medium couch " + i);
                var lods = prefab.GetComponent<LODGroup>().GetLODs();
                if (lods.Length != 3) throw new Exception("Expected three LODs: " + prefab.name);
                int previous = int.MaxValue;
                Bounds bounds = default;
                for (int level = 0; level < 3; level++)
                {
                    var renderer = lods[level].renderers.Single();
                    if (!renderer.enabled || !renderer.gameObject.activeSelf) throw new Exception("Disabled LOD: " + prefab.name);
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    int triangles = 0;
                    for (int sub = 0; sub < mesh.subMeshCount; sub++) triangles += (int)mesh.GetIndexCount(sub) / 3;
                    if (triangles <= 0 || triangles >= previous) throw new Exception("Invalid LOD geometry: " + prefab.name);
                    previous = triangles;
                    if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null ||
                        renderer.sharedMaterial.shader.name != "Couch Guys/Toon Lit" ||
                        renderer.sharedMaterial.GetTexture("_BaseMap") == null)
                        throw new Exception("Invalid Couch Guys atlas material: " + prefab.name);
                    if (level == 0) bounds = renderer.bounds;
                }
                var profile = prefab.GetComponent<CouchVisualBounds>();
                if (profile == null || Vector3.Distance(profile.CollisionBounds.size, bounds.size) > .001f ||
                    Vector3.Distance(profile.CollisionBounds.center, bounds.center) > .001f)
                    throw new Exception("Collision bounds do not match the model: " + prefab.name);
                if (bounds.size.x < 2.20f || bounds.size.x > 2.241f || bounds.size.y < .95f || bounds.size.y > 1.2f ||
                    bounds.size.z < .85f || bounds.size.z > 1.101f || Mathf.Abs(bounds.min.y) > .002f)
                    throw new Exception("Unexpected scale/orientation: " + prefab.name + " " + bounds);
                if (prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    prefab.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                    throw new Exception("Physics must stay on the shared couch: " + prefab.name);
                lines.Add($"PASS: {prefab.name}: three descending LODs, one Toon atlas material, bounds {bounds}, matching editable collision profile.");
            }
            Directory.CreateDirectory("Artifacts/MediumCouches");
            File.WriteAllLines("Artifacts/MediumCouches/AssetValidation.txt", lines);
            Debug.Log(string.Join("\n", lines));
        }

        public static void BatchAuthor()
        {
            try { Author(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
