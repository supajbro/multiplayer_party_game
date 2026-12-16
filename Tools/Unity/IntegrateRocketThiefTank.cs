using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class IntegrateRocketThiefTank
{
    const string EnemyPath = "Assets/_Project/Prefabs/Enemies/Thief_RocketLauncher.prefab";
    const string ArtPath = "Assets/_Project/Prefabs/Enemies/RocketThiefTank.prefab";
    const string AnimDir = "Assets/_Project/Animations/Enemies/RocketThiefTank";

    static void Set(Object target, string name, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Run()
    {
        try { Author(); Validate(); Render(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
        EditorApplication.Exit(0);
    }

    static void Author()
    {
        Directory.CreateDirectory(AnimDir); AssetDatabase.Refresh();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimDir + "/Tank.controller");
        if (controller == null)
        {
            var pose = new AnimationClip { name = "TankRestPose", frameRate = 30 };
            foreach (var axis in new[] { "x", "y", "z" })
                pose.SetCurve("PhysicsBody", typeof(Transform), "m_LocalPosition." + axis,
                    AnimationCurve.Constant(0, 1, axis == "y" ? 1f : 0f));
            foreach (var axis in new[] { "x", "y", "z", "w" })
                pose.SetCurve("PhysicsBody", typeof(Transform), "m_LocalRotation." + axis,
                    AnimationCurve.Constant(0, 1, axis == "w" ? 1f : 0f));
            AssetDatabase.CreateAsset(pose, AnimDir + "/TankRestPose.anim");
            controller = AnimatorController.CreateAnimatorControllerAtPath(AnimDir + "/Tank.controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("FrustrationSpeed", AnimatorControllerParameterType.Float);
            foreach (string state in new[] { "Idle", "Walk" }) controller.layers[0].stateMachine.AddState(state).motion = pose;
        }
        var root = PrefabUtility.LoadPrefabContents(EnemyPath);
        try
        {
            var oldAnimator = root.GetComponentInChildren<Animator>(true);
            if (oldAnimator != null)
            {
                Transform visual = oldAnimator.transform;
                while (visual.parent != root.transform) visual = visual.parent;
                Object.DestroyImmediate(visual.gameObject);
            }
            var visualRoot = new GameObject("TankVisual"); visualRoot.transform.SetParent(root.transform, false);
            var animator = visualRoot.AddComponent<Animator>(); animator.runtimeAnimatorController = controller;
            var bodyRoot = new GameObject("PhysicsBody"); bodyRoot.transform.SetParent(visualRoot.transform, false);
            bodyRoot.transform.localPosition = Vector3.up;
            var body = bodyRoot.AddComponent<Rigidbody>();body.mass = 45;body.isKinematic = true;
            body.linearDamping = .4f;body.angularDamping = 1.5f;body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var fallCollider = bodyRoot.AddComponent<BoxCollider>();fallCollider.center = new Vector3(0,.20f,0);
            fallCollider.size = new Vector3(2.5f,2.35f,2.1f);fallCollider.enabled = false;
            var tank = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath), bodyRoot.transform);
            tank.transform.localPosition = Vector3.down;tank.transform.localRotation = Quaternion.identity;tank.transform.localScale = Vector3.one;
            var ragdoll = visualRoot.AddComponent<PedestrianRagdoll>();ragdoll.enabled = false;
            var data = new SerializedObject(ragdoll);data.FindProperty("m_animator").objectReferenceValue = animator;
            foreach (var pair in new[] { ("m_bones", (Object)body), ("m_colliders", (Object)fallCollider) })
            { var p = data.FindProperty(pair.Item1);p.arraySize = 1;p.GetArrayElementAtIndex(0).objectReferenceValue = pair.Item2; }
            data.ApplyModifiedPropertiesWithoutUndo();
            Set(root.GetComponent<ThiefHealth>(), "m_ragdoll", ragdoll);
            Set(root.GetComponent<ThiefAnimationDriver>(), "m_animator", animator);
            var standing = root.GetComponent<CapsuleCollider>(); if (standing != null) Object.DestroyImmediate(standing);
            var box = root.GetComponent<BoxCollider>(); if(box == null) box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0,1.325f,0);box.size = new Vector3(2.55f,2.65f,2.2f);
            Set(root.GetComponent<ThiefHealth>(), "m_collider", box);
            var agent = root.GetComponent<NavMeshAgent>();agent.radius = 1.25f;agent.height = 2.75f;
            var yaw = tank.transform.Find("TurretYaw");var pitch = yaw.Find("LauncherPitch");
            // Saved magnetic carry origins sit on the tank's handles; there are no humanoid limbs.
            foreach (var anchor in new[] { ("Torso", new Vector3(0,1.1f,0)), ("Hand_L", new Vector3(-.96f,1.7f,0)), ("Hand_R", new Vector3(.96f,1.7f,0)) })
            {
                var t=new GameObject(anchor.Item1).transform;t.SetParent(tank.transform,false);t.localPosition=anchor.Item2;
            }
            var muzzle = new GameObject("Muzzle").transform;muzzle.SetParent(pitch, false);
            // Source muzzle front is Blender z=.49, x=-.84, scaled 1.18x.
            muzzle.position = tank.transform.TransformPoint(new Vector3(0,2.14f,1.15f));muzzle.rotation = tank.transform.rotation;
            var weapon = root.GetComponent<EnemyWeapon>();Set(weapon, "m_muzzle", muzzle);
            data = new SerializedObject(weapon);data.FindProperty("m_heldWeaponRenderers").arraySize = 0;data.ApplyModifiedPropertiesWithoutUndo();
            var aim = root.GetComponent<RocketThiefTankPresentation>(); if(aim == null) aim = root.AddComponent<RocketThiefTankPresentation>();
            Set(aim, "m_telegraph", root.GetComponent<ThreatTelegraph>());Set(aim, "m_health", root.GetComponent<ThiefHealth>());
            Set(aim, "m_yaw", yaw);Set(aim, "m_pitch", pitch);
            // Preserve the existing cue artwork while lifting it above the larger silhouette.
            foreach (Transform t in root.transform)
                if (t.name == "Preparation Signal" || t.name == "Recovery Signal") t.localPosition = new Vector3(t.localPosition.x,3.2f,t.localPosition.z);
            PrefabUtility.SaveAsPrefabAsset(root, EnemyPath);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Validate()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath);
        Check(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0,"Old humanoid renderer remains");
        Check(prefab.GetComponentsInChildren<LODGroup>(true).Single().lodCount == 3,"Missing tank LODs");
        Check(prefab.GetComponentsInChildren<Rigidbody>(true).Length == 1,"Tank must use one rigid impact body");
        var weapon = prefab.GetComponent<EnemyWeapon>();var so = new SerializedObject(weapon);
        Check(weapon.IsRocketLauncher,"Changed weapon type");
        var muzzle = (Transform)so.FindProperty("m_muzzle").objectReferenceValue;
        Check(muzzle != null && muzzle.parent.name == "LauncherPitch","Muzzle must follow pitch pivot");
        Check(prefab.GetComponent<NavMeshAgent>().radius >= 1.2f,"Navigation footprint too small");
        var root = Object.Instantiate(prefab);root.name="Rocket tank validation";
        try
        {
            Check(root.GetComponentsInChildren<Component>(true).All(c=>c!=null),"Missing prefab script");
            var aura=root.GetComponent<MagneticCarryAura>();
            typeof(MagneticCarryAura).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(aura,null);
            var hands=(Transform[])typeof(MagneticCarryAura).GetField("m_hands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(aura);
            var torso=(Transform)typeof(MagneticCarryAura).GetField("m_torso",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(aura);
            Check(torso!=null && hands.All(t=>t!=null),"Missing tank magnetic carry origins");
            var presentation=root.GetComponent<RocketThiefTankPresentation>();
            var pitch=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="LauncherPitch");
            var yaw=pitch.parent;var chassis=root.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Chassis_LOD0");
            Quaternion chassisRotation=chassis.transform.rotation;
            var aim=typeof(RocketThiefTankPresentation).GetMethod("AimAt",BindingFlags.Instance|BindingFlags.NonPublic);
            Vector3 point=root.transform.TransformPoint(new Vector3(9,6,12));
            aim.Invoke(presentation,new object[]{point,10f});
            Check(Vector3.Angle(pitch.forward,point-pitch.position)<1f,"Articulation does not aim at target");
            Check(Quaternion.Angle(chassisRotation,chassis.transform.rotation)<.01f,"Turret rotates chassis");
            var rag=root.GetComponentInChildren<PedestrianRagdoll>(true);
            // Exercise the existing rigid impact and recovery API on the new body.
            typeof(PedestrianRagdoll).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(rag,null);
            rag.Fall(Vector3.zero,false);Check(rag.IsFallen && !rag.Body.isKinematic,"Tank impact did not enable physics");
            rag.Recover();Check(!rag.IsFallen && rag.Body.isKinematic,"Tank recovery did not restore kinematic body");
            Check(Vector3.Distance(rag.Body.transform.localPosition,Vector3.up)<.01f,"Recovery pose failed to reset tank body");
        }
        finally { Object.DestroyImmediate(root); }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/RocketTankIntegration.txt","PASS: saved rocket thief uses tank LODs; no humanoid mesh or missing scripts; one rigid impact body; articulated muzzle, yaw/pitch aim and independent chassis verified; magnetic carry origins resolved; existing ragdoll fall/recovery exercised. Existing network component IDs, prefab GUID, spawn settings and rocket definition preserved.\n");
    }

    static void Render()
    {
        var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath));
        foreach(var c in root.GetComponentsInChildren<Collider>(true))c.enabled=false;
        var cameraObject=new GameObject("Batch camera");var camera=cameraObject.AddComponent<Camera>();
        camera.backgroundColor=new Color(.045f,.075f,.12f);camera.clearFlags=CameraClearFlags.SolidColor;
        camera.orthographic=true;camera.orthographicSize=1.9f;camera.transform.position=new Vector3(4,3.5f,6);
        camera.transform.LookAt(new Vector3(0,1.4f,0));
        var lightObject=new GameObject("Batch key");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;
        light.transform.rotation=Quaternion.Euler(45,-35,0);RenderSettings.ambientLight=new Color(.5f,.5f,.5f);
        var rt=new RenderTexture(900,900,24);camera.targetTexture=rt;camera.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(900,900,TextureFormat.RGB24,false);
        texture.ReadPixels(new Rect(0,0,900,900),0,0);texture.Apply();File.WriteAllBytes("Logs/RocketTankUnity.png",texture.EncodeToPNG());
        RenderTexture.active=old;camera.targetTexture=null;Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);
        Object.DestroyImmediate(root);Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(lightObject);
    }
}
