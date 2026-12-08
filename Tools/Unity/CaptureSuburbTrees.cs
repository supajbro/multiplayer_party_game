using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.ProceduralGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Explicit batch capture only; never saves scene or prefab changes.
public static class CaptureSuburbTrees
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/SuburbsTreeValidation.txt", "Headless tree/barrier validation\n");
            var generator = new GameObject("Suburbs tree capture").AddComponent<NeighbourhoodGenerator>();
            generator.Generate(AssetDatabase.LoadAssetAtPath<RegionDefinition>(
                "Assets/_Project/Settings/Regions/Region_Suburbs.asset"), 95123);
            if (!generator.LastValidationSucceeded) throw new Exception("Generation validation failed");
            ValidateBoundary(generator);
            var trees = generator.GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Forest_") && t.parent.name == "Scenery").ToArray();
            if (trees.Length == 0) throw new Exception("No border tree instances found");
            float minX = trees.Min(t => t.position.x);
            var side = trees.Where(t => t.position.x < minX + 18).OrderBy(t => t.position.z).ToArray();
            var tree = side[side.Length / 3];
            Vector3 target = tree.position + Vector3.up * 5;
            var camera = new GameObject("Tree capture camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 53; camera.farClipPlane = 1800;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.transform.position = target + new Vector3(48, 24, -34);
            camera.transform.LookAt(target);
            ShaderUtil.allowAsyncCompilation = false;
            const int width = 2560, height = 1440;
            var rt = RenderTexture.GetTemporary(width, height, 24);
            camera.targetTexture = rt;
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                canvas.gameObject.SetActive(false);
            for (int i = 0; i < 6; i++) camera.Render();
            RenderTexture.active = rt;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/Suburbs_Woodland_Verge.png", pixels.EncodeToPNG());
            Debug.Log($"Captured side trees: {trees.Length} border instances, target={target}");
            camera.targetTexture = null; RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
            var verge = generator.GetComponentInChildren<GeneratedWoodlandVerge>();
            if (verge == null || verge.LastSubmittedBatchCount == 0)
                throw new Exception("Woodland grass batches were not submitted for capture");
            Vector3 gap = verge.GrassPositions.Where(p => (p - tree.position).sqrMagnitude < 1800f)
                .OrderByDescending(p => trees.Min(t => (t.position - p).sqrMagnitude)).First();
            Vector3 closeTarget = gap + Vector3.up * 0.55f;
            camera.transform.position = closeTarget + new Vector3(14f, 7f, -11f);
            camera.transform.LookAt(closeTarget);
            CaptureClose(camera);
            foreach (int seed in new[] { 72139, 38107 })
            {
                generator.Generate(generator.SelectedRegion, seed);
                if (!generator.LastValidationSucceeded) throw new Exception("Generation failed: " + seed);
                ValidateBoundary(generator);
            }
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    private static void ValidateBoundary(NeighbourhoodGenerator generator)
    {
        var border = generator.GetComponentInChildren<NeighbourhoodBorderGenerator>();
        ValidateVerge(generator);
        var walls = border.GetComponentsInChildren<BoxCollider>()
            .Where(c => c.name.StartsWith("BoundaryWall_")).ToArray();
        if (walls.Length < 4) throw new Exception("Missing physical perimeter");
        var recovery = border.GetComponent<NeighbourhoodOutOfBoundsRecovery>();
        var inBounds = typeof(NeighbourhoodOutOfBoundsRecovery).GetMethod("IsInBounds",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Players/Player.prefab");
        var sourceController = prefab.GetComponent<CharacterController>();
        var probe = new GameObject("Boundary movement probe");
        probe.layer = prefab.layer;
        var controller = probe.AddComponent<CharacterController>();
        controller.height = sourceController != null ? sourceController.height : 1.8f;
        controller.radius = sourceController != null ? sourceController.radius : 0.35f;
        controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
        int count = 0;
        foreach (var wall in walls)
        {
            if (wall.isTrigger || !wall.enabled || wall.GetComponent<Renderer>() != null)
                throw new Exception("Barrier must be solid and invisible");
            Vector3 outward = wall.transform.forward;
            Vector3 centre = wall.transform.position;
            centre.y = generator.SampleTerrainHeight(centre) + 0.2f;
            Vector3 start = centre - outward * (wall.size.z * 0.5f + 3f);
            controller.enabled = false;
            probe.transform.position = start;
            controller.enabled = true;
            Physics.SyncTransforms();
            for (int step = 0; step < 12; step++) controller.Move(outward * 0.5f);
            float penetration = Vector3.Dot(probe.transform.position - centre, outward);
            if (penetration > -wall.size.z * 0.5f + 0.05f)
                throw new Exception("Player controller crossed barrier: " + wall.name);
            if (!(bool)inBounds.Invoke(recovery, new object[] { probe.transform.position }))
                throw new Exception("Recovery would teleport a player at the barrier: " + wall.name);
            if (Vector3.Distance(probe.transform.position, start) < 0.5f)
                throw new Exception("Movement probe obstructed before reaching wall");
            count++;
        }
        UnityEngine.Object.DestroyImmediate(probe);
        // Trees must be on the far side of the wall, including across clearings.
        var sideWall = walls.First(c => c.name.StartsWith("BoundaryWall_04"));
        Vector3 normal = sideWall.transform.forward;
        int sideTrees = 0;
        foreach (Transform tree in border.GetComponentsInChildren<Transform>())
        {
            if (!tree.name.StartsWith("Forest_Edge3_") || tree.parent.name != "Scenery") continue;
            Vector3 local = border.transform.InverseTransformPoint(tree.position);
            // Left side only; end borders are perpendicular and intentionally outside this band.
            Vector3 wallLocal = border.transform.InverseTransformPoint(sideWall.transform.position);
            if (local.x > wallLocal.x + 1f) continue;
            if (Vector3.Dot(tree.position - sideWall.transform.position, normal) < 4.9f)
                throw new Exception("Tree planted in front of barrier");
            sideTrees++;
        }
        if (sideTrees < 15) throw new Exception("Missing clustered side woodland");
        var windTree = border.GetComponentsInChildren<Transform>()
            .First(t => t.name.StartsWith("Forest_Edge3_") && t.childCount > 0);
        var visual = windTree.GetChild(0);
        var rootPose = new Pose(windTree.position, windTree.rotation);
        Quaternion rest = visual.localRotation;
        var applyWind = typeof(NeighbourhoodBorderGenerator).GetMethod("ApplyWind",
            BindingFlags.Instance | BindingFlags.NonPublic);
        applyWind.Invoke(border, new object[] { 1.25f });
        float sway = Quaternion.Angle(rest, visual.localRotation);
        // A tree may be crossing its rest pose at the first sample.
        applyWind.Invoke(border, new object[] { 1.25f + Mathf.PI * 0.5f });
        sway = Mathf.Max(sway, Quaternion.Angle(rest, visual.localRotation));
        if (sway < 0.05f ||
            windTree.position != rootPose.position || windTree.rotation != rootPose.rotation)
            throw new Exception("Wind must sway saved visual without moving tree roots");
        typeof(NeighbourhoodBorderGenerator).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(border, null);
        if (Quaternion.Angle(rest, visual.localRotation) > 0.01f)
            throw new Exception("Wind did not restore saved visual pose");
        Directory.CreateDirectory("Logs");
        File.AppendAllText("Logs/SuburbsTreeValidation.txt",
            $"PASS seed={generator.CurrentSeed}: {count} solid invisible walls; player controller blocked; recovery outside walls; side trees={sideTrees}; wind moves visual only and restores pose\n");
    }

    private static void ValidateVerge(NeighbourhoodGenerator generator)
    {
        var fields = generator.GetComponentsInChildren<GeneratedWoodlandVerge>();
        if (fields.Length != 1) throw new Exception("Expected one saved woodland field");
        var field = fields[0];
        var settings = generator.SelectedRegion.Grass.WoodlandVerge;
        if (field.GrassCount < 3000 || field.GrassCount > settings.MaximumClusters ||
            field.RockCount == 0 || field.RockCount > settings.MaximumRocks ||
            field.ShrubCount == 0 || field.ShrubCount > settings.MaximumShrubs || field.TriangleCount > 4000000)
            throw new Exception($"Invalid verge budgets: grass={field.GrassCount}, rocks={field.RockCount}, shrubs={field.ShrubCount}, triangles={field.TriangleCount}");
        if (field.transform.childCount != 0 || field.GetComponentsInChildren<Collider>().Length != 0)
            throw new Exception("Verge details must be instanced saved meshes without per-clump objects or colliders");
        var valid = typeof(NeighbourhoodGenerator).GetMethod("IsValidGrassTuftPosition",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var roadClear = typeof(NeighbourhoodGenerator).GetMethod("IsHillTreePositionClear",
            BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < field.GrassPositions.Count; i++)
        {
            Vector3 p = field.GrassPositions[i];
            if (field.Mask.Sample(p) < 0.079f) throw new Exception("Detail escaped shared woodland mask");
            if (i % 97 == 0 && (!(bool)valid.Invoke(generator, new object[] { p, 1f }) ||
                !(bool)roadClear.Invoke(generator, new object[] { p })))
                throw new Exception("Verge blocks a reserved road, tunnel or access route");
        }
        Vector3 lawn = generator.PlayableWorldBounds.center;
        if (field.Mask.Sample(lawn) > 0.01f) throw new Exception("Woodland mask leaked into central maintained lawn");
        foreach (string name in new[] { "Couch Guys/Suburbs Grass Tuft", "Couch Guys/Suburbs Mowed Lawn", "Couch Guys/Woodland Rock" })
            if (Shader.Find(name) == null || ShaderUtil.ShaderHasError(Shader.Find(name)))
                throw new Exception("Shader compilation failed: " + name);
        File.AppendAllText("Logs/SuburbsTreeValidation.txt", $"PASS woodland seed={generator.CurrentSeed}: grass={field.GrassCount}, shrubs={field.ShrubCount}, rocks={field.RockCount}, triangles={field.TriangleCount}, batches={field.BatchCount}; shared mask/access clear/budgets valid\n");
    }

    private static void CaptureClose(Camera camera)
    {
        const int width = 2560, height = 1440;
        var rt = RenderTexture.GetTemporary(width, height, 24);
        camera.targetTexture = rt;
        for (int i = 0; i < 4; i++) camera.Render();
        RenderTexture.active = rt;
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0); pixels.Apply();
        File.WriteAllBytes("Logs/Suburbs_Woodland_Verge_Close.png", pixels.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(pixels);
    }
}
