using System;
using System.IO;
using System.Linq;
using CouchGuys.Gameplay.Vehicles;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CouchGuys.Tests.Editor
{
    // Explicit batch authoring only. Never runs on import or rebuilds at runtime.
    public static class FlameCouchEffectsAuthoring
    {
        public const string SmokePath = "Assets/_Project/Prefabs/Vehicles/VFX/FlameCouchExhaustSmoke.prefab";
        public static void AuthorAmbushGuards()
        {
            if (!Directory.GetCurrentDirectory().Contains(".utmp")) throw new Exception("Use isolated project.");
            foreach (var name in new[] { "Thief_Pistol", "Thief_AssaultRifle", "RogueCar" })
            {
                string path = $"Assets/_Project/Prefabs/Enemies/{name}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<FlameCouchAmbushMember>() != null) throw new Exception("Visibility guard already authored; preserve Inspector settings.");
                    var guard = root.AddComponent<FlameCouchAmbushMember>();
                    var data = new SerializedObject(guard); var renderers = data.FindProperty("m_renderers");
                    var meshes = root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                    renderers.arraySize = meshes.Length;
                    for (int i = 0; i < meshes.Length; i++) renderers.GetArrayElementAtIndex(i).objectReferenceValue = meshes[i];
                    var network = root.GetComponent<FishNet.Object.NetworkObject>();
                    var networkData = new SerializedObject(network); var behaviours = networkData.FindProperty("NetworkBehaviours");
                    int index = behaviours.arraySize; behaviours.arraySize++;
                    behaviours.GetArrayElementAtIndex(index).objectReferenceValue = guard;
                    data.FindProperty("_componentIndexCache").intValue = index;
                    data.FindProperty("_addedNetworkObject").objectReferenceValue = network;
                    data.FindProperty("_networkObjectCache").objectReferenceValue = network;
                    data.ApplyModifiedPropertiesWithoutUndo(); networkData.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets(); EditorApplication.Exit(0);
        }

        public static void AuthorAudio()
        {
            if (!Directory.GetCurrentDirectory().Contains(".utmp")) throw new Exception("Use isolated project.");
            var root = PrefabUtility.LoadPrefabContents(FlameCouchRideTests.PrefabPath);
            try
            {
                var controller = new SerializedObject(root.GetComponent<FlameCouchController>());
                var emitters = controller.FindProperty("m_engineAudio");
                if (emitters.arraySize > 0 && emitters.GetArrayElementAtIndex(0).objectReferenceValue != null)
                    throw new Exception("Audio already configured; preserve saved Inspector customizations.");
                string[] clips = { "spaceEngine_003.ogg", "freesound_community-thrusters_loopwav-14699.mp3" };
                emitters.arraySize = 2;
                for (int i = 0; i < 2; i++)
                {
                    var child = new GameObject(i == 0 ? "SpaceEngineLoop" : "ThrustersLoop"); child.transform.SetParent(root.transform, false);
                    child.transform.localPosition = new Vector3(0f, 1f, -.7f);
                    var source = child.AddComponent<AudioSource>();
                    source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Engine/" + clips[i]);
                    if (source.clip == null) throw new Exception("Missing audio clip " + clips[i]);
                    source.loop = true; source.playOnAwake = false; source.volume = 0f;
                    source.spatialBlend = 1f; source.dopplerLevel = 0f; source.minDistance = 4f; source.maxDistance = 65f;
                    source.rolloffMode = AudioRolloffMode.Logarithmic;
                    var emitter = child.AddComponent<VehicleAudioEmitter>(); var data = new SerializedObject(emitter);
                    data.FindProperty("m_engineLoopSource").objectReferenceValue = source;
                    data.FindProperty("m_enginePitchBySpeed").animationCurveValue = AnimationCurve.Linear(0f, i == 0 ? .8f : .75f, 1f, i == 0 ? 1.45f : 1.25f);
                    data.FindProperty("m_engineVolumeBySpeed").animationCurveValue = AnimationCurve.Linear(0f, i == 0 ? .16f : .08f, 1f, i == 0 ? .65f : .5f);
                    data.ApplyModifiedPropertiesWithoutUndo();
                    emitters.GetArrayElementAtIndex(i).objectReferenceValue = emitter;
                }
                controller.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, FlameCouchRideTests.PrefabPath); AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            EditorApplication.Exit(0);
        }

        public static void RenderReview()
        {
            if (!Directory.GetCurrentDirectory().Contains(".utmp")) throw new Exception("Use isolated project.");
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var couch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FlameCouchRideTests.PrefabPath));
            var camera = new GameObject("Exhaust review camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(8, 5, -9); camera.transform.LookAt(new Vector3(0, 1.7f, 0));
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.38f, .46f, .57f);
            camera.fieldOfView = 43; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
            var light = new GameObject("Review key light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            RenderSettings.ambientLight = Color.gray;
            var output = Path.GetFullPath("../../Artifacts/FlameCouch"); Directory.CreateDirectory(output);
            foreach (float rate in new[] { 4f, 80f })
            {
                foreach (var particle in couch.GetComponentsInChildren<ParticleSystem>())
                {
                    var emission = particle.emission; emission.rateOverTime = rate;
                    particle.useAutoRandomSeed = false; particle.randomSeed = 42;
                    particle.Simulate(1f, false, true, true);
                    Debug.Log($"Smoke review rate={rate} live={particle.particleCount} origin={particle.transform.position} direction={particle.transform.forward}");
                }
                var target = new RenderTexture(1200, 800, 24); camera.targetTexture = target; camera.Render();
                RenderTexture.active = target;
                var texture = new Texture2D(1200, 800, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(output, rate < 10 ? "SmokeIdle.png" : "SmokeFullSpeed.png"), texture.EncodeToPNG());
                RenderTexture.active = null; camera.targetTexture = null; Object.DestroyImmediate(texture); target.Release(); Object.DestroyImmediate(target);
            }
            EditorApplication.Exit(0);
        }

        public static void Run()
        {
            if (!Directory.GetCurrentDirectory().Contains(".utmp")) throw new Exception("Author in isolated validation project, then promote reviewed assets.");
            var root = PrefabUtility.LoadPrefabContents(FlameCouchRideTests.PrefabPath);
            try
            {
                var controller = new SerializedObject(root.GetComponent<FlameCouchController>());
                var exhausts = controller.FindProperty("m_exhaustSmoke");
                if (exhausts.arraySize == 4 && exhausts.GetArrayElementAtIndex(0).objectReferenceValue != null)
                    throw new Exception("Smoke already authored; preserve saved Inspector customizations.");
                if (AssetDatabase.LoadAssetAtPath<GameObject>(SmokePath) == null)
                {
                    var existing = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Equipment/Jetpack/JetpackSmoke.prefab");
                    var smoke = Object.Instantiate(existing.GetComponentsInChildren<ParticleSystem>(true)[0].gameObject);
                    smoke.name = "FlameCouchExhaustSmoke";
                    smoke.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); smoke.transform.localScale = Vector3.one;
                    var particle = smoke.GetComponent<ParticleSystem>();
                    var main = particle.main; main.simulationSpace = ParticleSystemSimulationSpace.World;
                    main.playOnAwake = false; main.loop = true; main.startLifetime = 1.1f;
                    main.startSize = .34f; main.startSpeed = 1.7f; main.maxParticles = 128;
                    var emission = particle.emission; emission.rateOverTime = 4f;
                    Directory.CreateDirectory(Path.GetDirectoryName(SmokePath));
                    PrefabUtility.SaveAsPrefabAsset(smoke, SmokePath); Object.DestroyImmediate(smoke);
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokePath);
                exhausts.arraySize = 4;
                for (int i = 0; i < 4; i++)
                {
                    var marker = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == $"Exhaust_{i+1:00}");
                    var smoke = (GameObject)PrefabUtility.InstantiatePrefab(prefab, marker);
                    smoke.name = $"ExhaustSmoke_{i+1:00}";
                    smoke.transform.localPosition = Vector3.zero; smoke.transform.localRotation = Quaternion.identity; smoke.transform.localScale = Vector3.one;
                    exhausts.GetArrayElementAtIndex(i).objectReferenceValue = smoke.GetComponent<ParticleSystem>();
                }
                controller.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, FlameCouchRideTests.PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log("Saved four editable exhaust emitters using existing JetpackSmoke particles and material.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            EditorApplication.Exit(0);
        }
    }
}
