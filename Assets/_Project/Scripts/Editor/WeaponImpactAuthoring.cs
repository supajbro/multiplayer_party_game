using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CouchGuys.Editor
{
    /// <summary>Explicit, one-time upgrade of the saved impact assets. Never runs on import or reload.</summary>
    public static class WeaponImpactAuthoring
    {
        private const string Effects = "Assets/_Project/Prefabs/Weapons/Effects/";
        private const string Art = "Assets/_Project/Materials/Weapons/Impacts/";
        private const string Output = "Artifacts/WeaponImpactPreview";
        private static readonly string[] Names = { "Impact_TerrainGrass", "Impact_WallDust", "Impact_MetalSparks", "Impact_EnemyHit" };

        [MenuItem("Couch Guys/Weapons/Upgrade Missing Impact Presentation")]
        public static void Upgrade()
        {
            Directory.CreateDirectory(Art);
            const string texturePath = "Assets/_Project/Textures/Weapons/Impacts/ImpactSoft.png";
            if (!File.Exists(texturePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(texturePath));
                var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float u = (x + .5f) / 64f - 1, v = (y + .5f) / 64f - 1;
                    float noise = Mathf.PerlinNoise(x * .055f + 17, y * .055f + 31);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(u * u + v * v)), 1.6f);
                    texture.SetPixel(x, y, new Color(1, 1, 1, alpha * Mathf.Lerp(.4f, 1f, noise)));
                }
                texture.Apply(); File.WriteAllBytes(texturePath, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp; importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var soft = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            const string chipPath = "Assets/_Project/Textures/Weapons/Impacts/ImpactChip.png";
            if (!File.Exists(chipPath))
            {
                var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = (x + .5f) / 32f - 1, v = (y + .5f) / 32f - 1;
                    float edge = Mathf.Min(.65f - Mathf.Abs(u * 1.8f + v * .35f), .8f - Mathf.Abs(v));
                    texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(edge * 32)));
                }
                texture.Apply(); File.WriteAllBytes(chipPath, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(chipPath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(chipPath);
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp; importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var shard = AssetDatabase.LoadAssetAtPath<Texture2D>(chipPath);
            Material dust = Material("Dust", soft, new Color(.72f, .66f, .55f, .85f), false);
            Material dirt = Material("Soil", soft, new Color(.4f, .29f, .15f, .8f), false);
            Material chip = Material("Chips", shard, new Color(.5f, .48f, .43f), false);
            Material grass = Material("Grass", shard, new Color(.38f, .48f, .17f), false);
            Material spark = Material("Sparks", soft, new Color(1.5f, .9f, .3f, 1), true);
            Material hit = Material("Hit", soft, new Color(.35f, .88f, 1, .7f), true);
            Material tracer = Material("Tracer", soft, Color.white, true);
            foreach (string name in new[] { "Pistol_Bullet", "AssaultRifle_Bullet", "Shotgun_Pellet" })
            {
                string path = "Assets/_Project/Prefabs/Weapons/Projectiles/" + name + ".prefab";
                var projectile = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var trail = projectile.GetComponent<TrailRenderer>();
                    string previous = AssetDatabase.GetAssetPath(trail.sharedMaterial);
                    if (previous != "Assets/_Project/Prefabs/Weapons/Materials/Bullet_Yellow.mat" &&
                        previous != "Assets/_Project/Prefabs/Weapons/Materials/Bullet_Orange.mat") continue;
                    trail.sharedMaterial = tracer;
                    PrefabUtility.SaveAsPrefabAsset(projectile, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(projectile); }
            }
            for (int i = 0; i < Names.Length; i++)
            {
                string path = Effects + Names[i] + ".prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // A marker means the asset has already been upgraded. Leave subsequent Inspector edits alone.
                    if (root.GetComponent<WeaponEffectLifetime>() != null) continue;
                    root.transform.localScale = Vector3.one * 3f;
                    var primary = root.GetComponent<ParticleSystem>();
                    var secondary = root.transform.Find("SecondaryBurst").GetComponent<ParticleSystem>();
                    var timing = new SerializedObject(root.AddComponent<WeaponEffectLifetime>());
                    timing.FindProperty("m_lifetime").floatValue = new[] { 1.05f, .95f, .6f, .45f }[i];
                    timing.ApplyModifiedPropertiesWithoutUndo();
                    if (i == 0)
                    {
                        Configure(primary, dirt, 7, .55f, 1f, .3f, 60, .08f);
                        Configure(secondary, grass, 7, .42f, 2.4f, .055f, 52, .015f, .8f);
                    }
                    else if (i == 1)
                    {
                        Configure(primary, dust, 6, .62f, .85f, .3f, 62, .045f);
                        Configure(secondary, chip, 6, .36f, 2f, .045f, 48, .012f, .9f);
                    }
                    else if (i == 2)
                    {
                        Configure(primary, spark, 9, .26f, 4.5f, .035f, 63, .005f, .5f);
                        var renderer = primary.GetComponent<ParticleSystemRenderer>();
                        renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = .055f; renderer.lengthScale = 2.2f;
                        Configure(secondary, dust, 3, .36f, .4f, .12f, 70, .025f);
                    }
                    else
                    {
                        Configure(primary, hit, 6, .19f, 2f, .065f, 60, .005f);
                        Configure(secondary, hit, 2, .25f, .15f, .22f, 80, .01f);
                    }
                    var flash = new GameObject("ContactFlash", typeof(ParticleSystem)); flash.transform.SetParent(root.transform, false);
                    Configure(flash.GetComponent<ParticleSystem>(), i == 3 ? hit : spark, 1, .065f, .02f,
                        i == 2 ? .16f : .1f, 5, 0);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        private static Material Material(string name, Texture2D texture, Color colour, bool additive)
        {
            string path = Art + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing != null) return existing;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
            mat.SetTexture("_BaseMap", texture); mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", additive ? 2 : 0);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0); mat.SetFloat("_Cull", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, path); return mat;
        }

        private static void Configure(ParticleSystem ps, Material material, int count, float lifetime,
            float speed, float size, float angle, float radius, float gravity = 0)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.duration = .1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .65f, size);
            main.startColor = Color.white; main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 32;
            var emission = ps.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = angle; shape.radius = radius;
            var colour = ps.colorOverLifetime; colour.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .06f), new GradientAlphaKey(.7f, .35f), new GradientAlphaKey(0, 1) });
            colour.color = gradient;
            var sizing = ps.sizeOverLifetime; sizing.enabled = true;
            sizing.size = new ParticleSystem.MinMaxCurve(1, gravity > 0 ? AnimationCurve.Linear(0, 1, 1, .25f) : AnimationCurve.Linear(0, .5f, 1, 1.7f));
            var velocity = ps.limitVelocityOverLifetime; velocity.enabled = true; velocity.limit = speed * .6f; velocity.dampen = .15f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }

        // Non-interactive batch entry point. The preview scene and pipeline are disposable, never saved into gameplay assets.
        public static void UpgradeValidateAndRender()
        {
            if (!Application.isBatchMode) throw new Exception("Run validation renders in headless batch mode.");
            Upgrade(); Validate(); Render();
        }

        // Explicit revision requested after gameplay feedback; never invoked automatically.
        public static void ReviseCollisionAndFiring()
        {
            if (!Application.isBatchMode) throw new Exception("Run revision authoring in headless batch mode.");
            Upgrade();
            foreach (string name in Names)
            {
                string path = Effects + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.transform.localScale != Vector3.one) continue;
                    root.transform.localScale = Vector3.one * 3;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var soft = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Weapons/Impacts/ImpactSoft.png");
            const string solidPath = "Assets/_Project/Textures/Weapons/Impacts/EjectionSolid.png";
            if (!File.Exists(solidPath))
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); texture.Apply();
                File.WriteAllBytes(solidPath, texture.EncodeToPNG()); Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(solidPath);
            }
            var solid = AssetDatabase.LoadAssetAtPath<Texture2D>(solidPath);
            var flash = Material("MuzzleFlash", soft, new Color(2f, 1.25f, .4f, 1), true);
            var smoke = Material("MuzzleSmoke", soft, new Color(.65f, .69f, .73f, .55f), false);
            var casing = Material("EjectedBrass", solid, new Color(.85f, .57f, .18f, 1), false);
            var shell = Material("EjectedShell", solid, new Color(.7f, .19f, .08f, 1), false);
            string[] weapons = { "Pistol", "AssaultRifle", "Shotgun" };
            for (int i = 0; i < weapons.Length; i++)
            foreach (bool muzzle in new[] { true, false })
            {
                string name = weapons[i] + (muzzle ? "_MuzzleFlash" : i == 2 ? "_Shell" : "_Casing");
                string path = Effects + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<WeaponEffectLifetime>() != null) continue;
                    var timing = new SerializedObject(root.AddComponent<WeaponEffectLifetime>());
                    timing.FindProperty("m_lifetime").floatValue = muzzle ? .65f : .95f; timing.ApplyModifiedPropertiesWithoutUndo();
                    var primary = root.GetComponent<ParticleSystem>();
                    if (muzzle)
                    {
                        Configure(primary, flash, i == 2 ? 7 : 4, .065f, i == 2 ? 3.5f : 2.5f,
                            i == 2 ? .24f : .16f, 12, .01f);
                        var renderer = primary.GetComponent<ParticleSystemRenderer>();
                        renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = .035f; renderer.lengthScale = 1.8f;
                        var puff = root.GetComponentsInChildren<ParticleSystem>().First(p => p != primary);
                        Configure(puff, smoke, i == 2 ? 5 : 3, .4f, .55f, i == 2 ? .36f : .23f, 28, .015f);
                        var shape = puff.shape; shape.position = Vector3.forward * .035f;
                    }
                    else
                    {
                        // Saved mesh particles give ejected cases a rounded silhouette rather than a billboard quad.
                        Configure(primary, i == 2 ? shell : casing, 1, .7f, 1.65f, i == 2 ? .11f : .075f, 14, .005f, 1);
                        var main = primary.main; main.startSize3D = true;
                        main.startSizeX = main.startSizeZ = i == 2 ? .011f : .006f;
                        main.startSizeY = i == 2 ? .03f : i == 1 ? .024f : .016f;
                        var primitive = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        var renderer = primary.GetComponent<ParticleSystemRenderer>();
                        renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
                        Object.DestroyImmediate(primitive);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets(); Validate();
            foreach (string weapon in weapons)
            foreach (string name in new[] { weapon + "_MuzzleFlash", weapon + (weapon == "Shotgun" ? "_Shell" : "_Casing") })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Effects + name + ".prefab");
                foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>())
                {
                    var material = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    if (material.mainTexture == null || material.GetFloat("_Surface") != 1 || material.GetFloat("_ZWrite") != 0 ||
                        !ps.colorOverLifetime.enabled || !ps.sizeOverLifetime.enabled || ps.main.loop ||
                        ps.main.duration + ps.main.startLifetime.constantMax > prefab.GetComponent<WeaponEffectLifetime>().Lifetime)
                        throw new Exception("Invalid firing presentation: " + name);
                }
            }
            File.AppendAllText(Output + "/results.txt", "PASS: all six muzzle/smoke/ejection prefabs are textured, transparent, fading and within their pool lifetimes.\n");
            Render();
        }

        public static void Validate()
        {
            foreach (string name in Names)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Effects + name + ".prefab");
                if (prefab.GetComponent<WeaponEffectLifetime>() == null) throw new Exception("Missing lifetime: " + name);
                foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>())
                {
                    var mat = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                    if (mat.shader == null || !mat.shader.isSupported || mat.GetFloat("_ZWrite") != 0 || mat.mainTexture == null)
                        throw new Exception("Invalid particle material: " + name);
                    if (ps.main.loop || !ps.colorOverLifetime.enabled || !ps.sizeOverLifetime.enabled ||
                        ps.main.startLifetime.constantMax + ps.main.duration > prefab.GetComponent<WeaponEffectLifetime>().Lifetime)
                        throw new Exception("Invalid particle timing: " + name);
                }
            }
            var host = new GameObject("Grouping validation");
            try
            {
                var effects = host.AddComponent<PlayerWeaponEffects>();
                var method = typeof(PlayerWeaponEffects).GetMethod("SelectVisibleImpacts", BindingFlags.Instance | BindingFlags.NonPublic);
                var points = new[] { Vector3.zero, Vector3.right * .1f, Vector3.right * .7f, Vector3.zero };
                var normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.right };
                byte[] surfaces = { 2, 2, 2, 2 };
                var result = (bool[])method.Invoke(effects, new object[] { WeaponDefinition.CreateDefaults()[2], points, normals, surfaces });
                if (!result.SequenceEqual(new[] { true, false, true, true })) throw new Exception("Shotgun grouping failed");
                surfaces[1] = 4;
                result = (bool[])method.Invoke(effects, new object[] { WeaponDefinition.CreateDefaults()[2], points, normals, surfaces });
                if (!result[1]) throw new Exception("Enemy impacts must remain individual");
                var get = typeof(PlayerWeaponEffects).GetMethod("Get", BindingFlags.Instance | BindingFlags.NonPublic);
                var put = typeof(PlayerWeaponEffects).GetMethod("Return", BindingFlags.Instance | BindingFlags.NonPublic);
                var impact = AssetDatabase.LoadAssetAtPath<GameObject>(Effects + Names[0] + ".prefab");
                var instance = (GameObject)get.Invoke(effects, new object[] { impact, 1 });
                instance.transform.position = Vector3.one; host.transform.position = Vector3.right * 10;
                if (instance.transform.parent != null || instance.transform.position != Vector3.one)
                    throw new Exception("Impact moved with shooter");
                put.Invoke(effects, new object[] { instance }); put.Invoke(effects, new object[] { instance });
                var reused = (GameObject)get.Invoke(effects, new object[] { impact, 1 });
                if (reused != instance || !reused.activeSelf) throw new Exception("Pooling reuse failed");
            }
            finally { Object.DestroyImmediate(host); }
            Directory.CreateDirectory(Output); File.WriteAllText(Output + "/results.txt", "PASS: URP materials, fades, saved lifetimes, shotgun grouping, enemy separation, world-space placement and pool reuse.\n");
        }

        public static void Render()
        {
            if (!Application.isBatchMode) throw new Exception("Run validation renders in headless batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
            var light = new GameObject("Light", typeof(Light)).GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.7f;
            light.transform.rotation = Quaternion.Euler(45, -30, 0); RenderSettings.ambientLight = Color.gray;
            var camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 4, -7); camera.transform.LookAt(new Vector3(0, .25f, 0));
            camera.orthographic = true; camera.orthographicSize = 1.65f; camera.aspect = 2.4f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .09f, .12f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, -.06f, 0); floor.transform.localScale = new Vector3(10, .1f, 5);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); floorMat.color = new Color(.25f, .29f, .32f); floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            var instances = new GameObject[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                instances[i] = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Effects + Names[i] + ".prefab"));
                instances[i].transform.SetPositionAndRotation(new Vector3((i - 1.5f) * 2.2f, .03f, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward));
            }
            Directory.CreateDirectory(Output);
            var target = new RenderTexture(1440, 600, 24); camera.targetTexture = target;
            foreach (float time in new[] { .06f, .18f, .4f, .75f })
            {
                foreach (var instance in instances)
                foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>())
                { ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(ps.transform.GetSiblingIndex() + 7); ps.Simulate(time, false, true, false); }
                camera.Render(); camera.Render(); RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                File.WriteAllBytes(Output + "/impacts-" + Mathf.RoundToInt(time * 1000) + ".png", image.EncodeToPNG()); Object.DestroyImmediate(image);
            }
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(target);
            // Close views expose texture edges, debris shapes and spark stretching at their actual world sizes.
            camera.orthographicSize = 1.35f; camera.aspect = 1; target = new RenderTexture(512, 512, 24); camera.targetTexture = target;
            for (int i = 0; i < instances.Length; i++)
            {
                var centre = instances[i].transform.position;
                camera.transform.position = centre + new Vector3(0, 1.5f, -2.5f); camera.transform.LookAt(centre + Vector3.up * .1f);
                foreach (var ps in instances[i].GetComponentsInChildren<ParticleSystem>()) ps.Simulate(.08f, false, true, false);
                camera.Render(); camera.Render(); RenderTexture.active = target;
                var detail = new Texture2D(512, 512, TextureFormat.RGB24, false);
                detail.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); detail.Apply();
                File.WriteAllBytes(Output + "/" + Names[i] + ".png", detail.EncodeToPNG()); Object.DestroyImmediate(detail);
            }
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(target);
            foreach (var instance in instances) Object.DestroyImmediate(instance);
            RenderFiring(camera);
            camera.transform.position = new Vector3(0, .75f, -1.5f); camera.transform.LookAt(new Vector3(0, .05f, 0));
            camera.orthographicSize = .4f; camera.aspect = 2.4f;
            string[] projectiles = { "Pistol_Bullet", "AssaultRifle_Bullet", "Shotgun_Pellet" };
            for (int i = 0; i < projectiles.Length; i++)
            {
                var projectile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Weapons/Projectiles/" + projectiles[i] + ".prefab"));
                projectile.transform.SetPositionAndRotation(new Vector3((i - 1) * .55f, .1f, 0), Quaternion.LookRotation(Vector3.right));
            }
            target = new RenderTexture(1440, 600, 24); camera.targetTexture = target; camera.Render(); camera.Render();
            RenderTexture.active = target; var bullets = new Texture2D(1440, 600, TextureFormat.RGB24, false);
            bullets.ReadPixels(new Rect(0, 0, 1440, 600), 0, 0); bullets.Apply();
            File.WriteAllBytes(Output + "/projectile-models.png", bullets.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(bullets); Object.DestroyImmediate(target);
            Debug.Log("PASS: weapon impact validation and Unity rendered previews.");
        }

        private static void RenderFiring(Camera camera)
        {
            var objects = new System.Collections.Generic.List<GameObject>();
            string[] weapons = { "Pistol", "AssaultRifle", "Shotgun" };
            for (int i = 0; i < weapons.Length; i++)
            {
                foreach (string name in new[] { weapons[i] + "_MuzzleFlash", weapons[i] + (i == 2 ? "_Shell" : "_Casing") })
                {
                    var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Effects + name + ".prefab"));
                    bool muzzle = name.EndsWith("MuzzleFlash", StringComparison.Ordinal);
                    root.transform.SetPositionAndRotation(new Vector3((i - 1) * 2.2f + (muzzle ? 0 : -.1f), .35f, 0),
                        Quaternion.LookRotation(muzzle ? Vector3.right : new Vector3(-.25f, .45f, -1)));
                    objects.Add(root);
                }
                var gun = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                gun.transform.position = new Vector3((i - 1) * 2.2f - .23f, .35f, 0);
                gun.transform.rotation = Quaternion.Euler(0, 0, 90);
                gun.transform.localScale = new Vector3(.035f, .2f, .035f);
                var barrelMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")); barrelMaterial.color = new Color(.06f, .07f, .08f);
                gun.GetComponent<Renderer>().sharedMaterial = barrelMaterial; objects.Add(gun);
            }
            camera.transform.position = new Vector3(0, 2.6f, -6); camera.transform.LookAt(new Vector3(0, .4f, 0));
            camera.aspect = 2.4f; camera.orthographicSize = 1.65f;
            var target = new RenderTexture(1440, 600, 24); camera.targetTexture = target;
            foreach (float time in new[] { .035f, .12f, .3f })
            {
                foreach (var root in objects)
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
                { ps.useAutoRandomSeed = false; ps.randomSeed = 17; ps.Simulate(time, false, true, false); }
                camera.Render(); camera.Render(); RenderTexture.active = target;
                var picture = new Texture2D(1440, 600, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, 1440, 600), 0, 0); picture.Apply();
                File.WriteAllBytes(Output + "/firing-" + Mathf.RoundToInt(time * 1000) + ".png", picture.EncodeToPNG()); Object.DestroyImmediate(picture);
            }
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(target);
            foreach (var root in objects) Object.DestroyImmediate(root);
        }
    }
}
