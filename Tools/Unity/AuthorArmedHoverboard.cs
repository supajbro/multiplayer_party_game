using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Explicit batch authoring only. No import callbacks or runtime builders.
public static class AuthorArmedHoverboard
{
    const string Model = "Assets/_Project/Models/Vehicles/ArmedHoverboard/ArmedHoverboard.fbx";
    const string Prefab = "Assets/_Project/Prefabs/Vehicles/ArmedHoverboard.prefab";
    const string Materials = "Assets/_Project/Materials/Vehicles/ArmedHoverboard";
    [Serializable] public class Surface { public string name; public float[] color; public float metallic, roughness; public float[] emission; public float strength; }
    [Serializable] public class Report { public Surface[] materials; }
    static Color ColorOf(float[] v) => new Color(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1);
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    public static void Build()
    {
        try
        {
            Require(!File.Exists(Prefab), "Refusing to overwrite an existing customized prefab.");
            Directory.CreateDirectory(Materials);
            Directory.CreateDirectory(Path.GetDirectoryName(Prefab));
            AssetDatabase.Refresh();
            var report = JsonUtility.FromJson<Report>(File.ReadAllText("Assets/Authoring/ModelReport.json"));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Require(shader != null, "URP Lit shader missing");
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.bakeAxisConversion = true;
            importer.globalScale = 1;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var surface in report.materials)
            {
                var material = new Material(shader) { name = surface.name };
                material.SetColor("_BaseColor", ColorOf(surface.color));
                material.SetFloat("_Metallic", surface.metallic);
                material.SetFloat("_Smoothness", 1 - surface.roughness);
                if (surface.strength > 0)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", ColorOf(surface.emission) * surface.strength);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                AssetDatabase.CreateAsset(material, Materials + "/" + surface.name + ".mat");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), surface.name), material);
            }
            importer.SaveAndReimport();
            var root = new GameObject("ArmedHoverboard");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), root.transform);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Visual";
            var transforms = root.GetComponentsInChildren<Transform>(true);
            Transform Find(string name) => transforms.Single(t => t.name == name);
            var yaw = Find("TurretYaw");
            var pitch = Find("GunPitch");
            var muzzle = Find("Muzzle");
            var rider = Find("RiderAnchor");
            Require(pitch.parent == yaw && muzzle.parent == pitch, "Weapon pivots are not nested correctly");
            Require(muzzle.position.z > 2 && muzzle.position.y > 1, "Gun must face Unity +Z in metre scale: " + muzzle.position);
            Require(rider.position.y > .7f && rider.position.y < 1.2f, "Rider anchor height incorrect");
            Require(!transforms.Any(t => t.name.Contains("Magnetic_Arm") || t.name.Contains("Magnetic_Platform") || t.name.Contains("CouchAnchor")), "Cargo hardware survived");
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            Require(renderers.Length > 10, "Missing model geometry");
            foreach (var renderer in renderers)
            {
                Require(renderer.sharedMaterials.All(m => m != null && m.shader == shader), "Material remap missing: " + renderer.name);
                Require(renderer.GetComponent<MeshFilter>().sharedMesh != null, "Missing mesh");
            }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Require(bounds.size.z > 4 && bounds.size.z < 5.5f && bounds.size.y < 2.2f, "Unexpected imported dimensions " + bounds);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            // Reopen the saved asset to verify all references survive serialization.
            var saved = PrefabUtility.LoadPrefabContents(Prefab);
            Require(saved.GetComponentsInChildren<MeshFilter>().All(m => m.sharedMesh != null), "Saved mesh reference missing");
            Require(saved.GetComponentsInChildren<MonoBehaviour>().Length == 0, "Visual asset should have no gameplay or cargo scripts");
            PrefabUtility.UnloadPrefabContents(saved);
            File.WriteAllText("Validation.txt", "ARMED_HOVERBOARD_PASSED\nBounds: " + bounds + "\nMesh renderers: " + renderers.Length + "\nURP materials mapped; saved prefab reopened; pivots and +Z muzzle verified; no cargo hardware or gameplay scripts.\n");
            Debug.Log("ARMED_HOVERBOARD_PASSED " + bounds);
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
