// Explicit isolated batch authoring only. No import, reload, or Play mode hooks.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class AuthorBaseballBatRobot
{
    const string Output = "Assets/_Project/Prefabs/Enemies/BaseballBat_Robot.prefab";
    const string Mats = "Assets/_Project/Materials/Enemies/BaseballBat_Robot";
    const string Anims = "Assets/_Project/Animations/Enemies/BaseballBat_Robot";
    const string Meshes = "Assets/_Project/Models/Enemies/BaseballBat_Robot";
    static readonly List<string> Report = new();
    static string Review => Path.GetFullPath("../../Artifacts/BaseballBat_Robot");
    static void Require(bool test, string message) { if (!test) throw new Exception(message); Report.Add("PASS " + message); }
    static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).First(x => x.name == n);

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\','/').Contains("/.utmp/baseballbat-robot-unity/Assets")) throw new Exception("Use the isolated authoring project.");
        Directory.CreateDirectory(Review);
        // Only disposable outputs in the isolated authoring project are replaced.
        AssetDatabase.DeleteAsset(Output);
        AssetDatabase.DeleteAsset(Mats);
        AssetDatabase.DeleteAsset(Anims);
        AssetDatabase.DeleteAsset(Meshes);
        Directory.CreateDirectory(Mats);
        Directory.CreateDirectory(Anims);
        Directory.CreateDirectory(Meshes);
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        AssetDatabase.Refresh();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var player = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/Player.prefab");
        GameObject enemy;
        try
        {
            var sourceAnimator = player.GetComponentsInChildren<Animator>(true).First(a => a.runtimeAnimatorController != null && a.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Weapon_BaseballBat"));
            enemy = new GameObject("BaseballBat_Robot");
            var visual = Object.Instantiate(sourceAnimator.gameObject, enemy.transform);
            visual.name = "RobotVisual";
            visual.transform.SetPositionAndRotation(sourceAnimator.transform.position, sourceAnimator.transform.rotation);
            visual.transform.localScale = sourceAnimator.transform.lossyScale;
        }
        finally { PrefabUtility.UnloadPrefabContents(player); }
        foreach (var t in enemy.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var behaviour in t.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(behaviour);
        }
        var bat = Find(enemy.transform, "Weapon_BaseballBat");
        foreach (var t in enemy.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Weapon_") && t != bat).ToArray())
            if (t != null && !bat.IsChildOf(t)) Object.DestroyImmediate(t.gameObject);
        foreach (var t in enemy.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Held_")).ToArray())
            if (t != null) Object.DestroyImmediate(t.gameObject);
        foreach (var ps in enemy.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
        foreach (var trail in enemy.GetComponentsInChildren<TrailRenderer>(true)) trail.enabled = false;
        bat.gameObject.SetActive(true);
        var animator = enemy.GetComponentInChildren<Animator>();
        var sourceController = animator.runtimeAnimatorController;
        var idle = sourceController.animationClips.First(c => c.name == "Idle" || c.name.EndsWith("|Idle"));
        var ready = sourceController.animationClips.First(c => c.name == "Bat_Ready");
        idle.SampleAnimation(animator.gameObject, 0);
        ready.SampleAnimation(animator.gameObject, 0);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(Anims + "/BaseballBat_Robot.controller");
        var state = controller.layers[0].stateMachine.AddState("Bat Ready");
        state.motion = ready;
        state.writeDefaultValues = false;
        controller.layers[0].stateMachine.defaultState = state;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var palette = new Dictionary<string, Material>();
        Color magenta = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_CabMagenta.mat").GetColor("_BaseColor");
        Color purple = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_CargoPurple.mat").GetColor("_BaseColor");
        Color yellow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Vehicles/ThiefTruck/TT01_Yellow.mat").GetColor("_BaseColor");
        foreach (var r in enemy.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(bat)))
        {
            if (r.name.StartsWith("FaceGraphic")) { r.enabled = false; continue; }
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            string role = r.name == "FaceDisplay" ? "Screen" :
                r.name.Contains("Glow") || r.name.Contains("Light") || r.name.Contains("Indicator") ? "Yellow" :
                r.name == "Head" || r.name.StartsWith("EarShell") || r.name.StartsWith("UpperArm") || r.name.StartsWith("ShoulderArmour") ? "Magenta" : "Purple";
            r.sharedMaterials = r.sharedMaterials.Select(src =>
            {
                Require(src != null, "Material present on " + r.name);
                string slotRole = role;
                string n = src.name.ToLowerInvariant();
                if (role != "Screen")
                {
                    if (n.Contains("glow") || n.Contains("emission")) slotRole = "Yellow";
                    else if (n.Contains("joint") || n.Contains("visor")) slotRole = "DarkSteel";
                    else if (n.Contains("metal")) slotRole = "Silver";
                }
                string key = slotRole + "_" + src.name.Replace(" (Instance)", "");
                if (!palette.TryGetValue(key, out var material))
                {
                    material = slotRole == "Screen" ? new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/RobotFace/RobotCRTDisplay.mat")) : new Material(src);
                    material.name = "BBR_" + key;
                    Color color = slotRole == "Magenta" ? magenta : slotRole == "Purple" ? purple : slotRole == "Yellow" ? yellow : slotRole == "Silver" ? new Color(.32f,.33f,.38f) : new Color(.055f,.045f,.065f);
                    if (slotRole == "Screen")
                    {
                        material.SetColor("_Cyan", yellow);
                        material.SetVector("_State", new Vector4(3,3,1,1));
                        material.SetVector("_Effects", Vector4.zero);
                        material.SetVector("_Display", new Vector4(1.4f,.16f,128,.035f));
                    }
                    else
                    {
                        material.shader = Shader.Find("Universal Render Pipeline/Lit");
                        material.SetColor("_BaseColor", color);
                        material.SetColor("_Color", color);
                        material.SetFloat("_Smoothness", .4f);
                        if (slotRole == "Yellow") { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", yellow * .25f); }
                        else { material.DisableKeyword("_EMISSION"); material.SetColor("_EmissionColor", Color.black); }
                    }
                    AssetDatabase.CreateAsset(material, Mats + "/" + material.name + ".mat");
                    palette.Add(key, material);
                }
                return material;
            }).ToArray();
        }
        AddCrewStripe(enemy, yellow);
        var collider = enemy.AddComponent<CapsuleCollider>();
        var bodyRenderers = enemy.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.transform.IsChildOf(bat) && !(r is TrailRenderer)).ToArray();
        var bounds = bodyRenderers.First().bounds;
        foreach (var r in bodyRenderers.Skip(1)) bounds.Encapsulate(r.bounds);
        collider.center = enemy.transform.InverseTransformPoint(bounds.center);
        collider.height = bounds.size.y / enemy.transform.lossyScale.y;
        collider.radius = bounds.size.x * .27f / enemy.transform.lossyScale.x;
        var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, Output);
        Object.DestroyImmediate(enemy);
        AssetDatabase.SaveAssets();
        var saved = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var savedBat = Find(saved.transform, "Weapon_BaseballBat");
        Require(savedBat.gameObject.activeInHierarchy, "Saved prefab holds the active existing bat");
        Require(savedBat.GetComponentsInParent<Transform>().Any(t => t.name.Contains("Hand") || t.name.Contains("Socket") || t.name.Contains("socket")), "Bat remains attached to the hand rig");
        Require(saved.GetComponentsInChildren<MonoBehaviour>(true).Length == 0, "No player scripts or runtime material tinting");
        Require(saved.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(savedBat) && r.enabled).SelectMany(r => r.sharedMaterials).All(m => AssetDatabase.GetAssetPath(m).StartsWith(Mats)), "Robot materials belong exclusively to the new prefab");
        foreach (var r in savedBat.GetComponentsInChildren<MeshRenderer>(true))
            Require(r.sharedMaterials.All(m => !AssetDatabase.GetAssetPath(m).StartsWith(Mats)), "Original baseball bat materials preserved: " + r.name);
        Require(saved.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).SelectMany(r => r.sharedMaterials).All(m => m && m.shader && m.shader.isSupported && !m.shader.name.Contains("Error")), "All saved materials have supported shaders");
        Capture(saved, "BaseballBat_Robot.png", new Vector3(-3,1.3f,7));
        Capture(saved, "BaseballBat_Robot_Back.png", new Vector3(3,1.5f,-7));
        File.WriteAllLines(Review + "/Validation.txt", Report);
    }

    static void AddCrewStripe(GameObject enemy, Color yellow)
    {
        var chest = enemy.GetComponentsInChildren<Renderer>().First(r => r.name == "ChestPanel");
        var torso = enemy.GetComponentsInChildren<Transform>().First(t => t.name == "Torso" && !t.GetComponent<Renderer>());
        var b = chest.bounds;
        var marking = new GameObject("GetawayCrew_ChestLightning");
        marking.transform.SetParent(torso, false);
        // Small surface marking on the existing chest plate; the robot meshes are unchanged.
        Vector2[] outline = { new(-.47f,-.26f),new(.08f,.13f),new(-.01f,-.10f),new(.47f,.14f),new(.47f,-.03f),new(-.13f,-.39f),new(-.04f,-.15f),new(-.47f,-.39f) };
        var vertices = outline.Select(p => marking.transform.InverseTransformPoint(new Vector3(b.center.x+p.x*b.size.x, b.center.y+p.y*b.size.y, b.max.z+.0015f))).ToArray();
        var mesh = new Mesh { name = "GetawayCrew_ChestLightning" };
        mesh.vertices = vertices;
        // Three convex strips form the angular bolt, with front-facing triangles.
        mesh.triangles = new[] { 0,1,2, 0,2,6, 0,6,7, 2,3,4, 2,4,5, 2,5,6 };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Meshes + "/ChestLightning.asset");
        marking.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "BBR_CrewYellow" };
        mat.SetColor("_BaseColor", yellow); mat.SetFloat("_Smoothness",.3f); mat.SetFloat("_Cull",0);
        AssetDatabase.CreateAsset(mat, Mats + "/BBR_CrewYellow.mat");
        var renderer = marking.AddComponent<MeshRenderer>(); renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is TrailRenderer) && !(r is ParticleSystemRenderer)).ToArray();
        var b = renderers.First().bounds;
        foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }
    static void Capture(GameObject robot, string filename, Vector3 direction)
    {
        ShaderUtil.allowAsyncCompilation = false;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.4f,.4f,.45f);
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(35,140,0);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = .4f;
        fill.transform.rotation = Quaternion.Euler(20,-40,0);
        var b = BoundsOf(robot);
        var camera = new GameObject("Capture camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.11f,.13f,.18f);
        camera.orthographic = true; camera.orthographicSize = Mathf.Max(b.extents.y, b.extents.x) * 1.22f;
        camera.nearClipPlane = .01f; camera.farClipPlane = 100;
        camera.transform.position = b.center + direction.normalized * b.size.magnitude * 2;
        camera.transform.LookAt(b.center);
        var rt = new RenderTexture(1400,1400,24);
        camera.targetTexture = rt;
        camera.Render(); camera.Render();
        RenderTexture.active = rt;
        var image = new Texture2D(1400,1400,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1400,1400),0,0); image.Apply();
        File.WriteAllBytes(Review + "/" + filename, image.EncodeToPNG());
        RenderTexture.active = null; camera.targetTexture = null; rt.Release();
        Object.DestroyImmediate(camera.gameObject); Object.DestroyImmediate(light.gameObject); Object.DestroyImmediate(fill.gameObject);
        Report.Add("PASS Headless URP screenshot of saved prefab: " + filename);
    }
}
