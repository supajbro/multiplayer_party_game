// Explicit batch authoring/validation only. Never runs on import or script reload.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using CouchGuys.Gameplay.Enemies;
using Object = UnityEngine.Object;

public static class RepairGrapplerGrip
{
    const string Visual = "Assets/_Project/Prefabs/Enemies/GrappleThiefVisual.prefab";
    const string Enemy = "Assets/_Project/Prefabs/Enemies/GrapplerThief.prefab";
    // Measured handle center of the saved GrappleGun mesh (same socket used by firearm grip authoring).
    static readonly Vector3 Handle = new Vector3(0, -.0334f, -.0663f);
    static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }
    static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
    public static void Run()
    {
        try
        {
            var visual = PrefabUtility.LoadPrefabContents(Visual);
            try
            {
                var gun = Find(visual, "Weapon_GrappleGun");
                Require(gun.parent.name == "Hand_R", "Unexpected existing mount; refusing to overwrite it.");
                var pivot = new GameObject("WeaponGrip").transform;
                pivot.SetParent(gun.parent, false);
                pivot.SetPositionAndRotation(gun.TransformPoint(Handle), gun.rotation);
                gun.SetParent(pivot, true);
                var marker = new GameObject("HandleCenter").transform;
                marker.SetParent(gun, false); marker.localPosition = Handle;
                PrefabUtility.SaveAsPrefabAsset(visual, Visual);
            }
            finally { PrefabUtility.UnloadPrefabContents(visual); }
            var root = PrefabUtility.LoadPrefabContents(Enemy);
            try
            {
                var so = new SerializedObject(root.GetComponent<GrapplerThief>());
                so.FindProperty("m_gun").objectReferenceValue = Find(root, "WeaponGrip");
                so.FindProperty("m_muzzle").objectReferenceValue = Find(root, "Weapon_GrappleGun").Find("Muzzle");
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Enemy);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Check();
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    public static void Check()
    {
        try
        {
            var root = PrefabUtility.LoadPrefabContents(Enemy);
            int samples = 0;
            try
            {
                var so = new SerializedObject(root.GetComponent<GrapplerThief>());
                var pivot = (Transform)so.FindProperty("m_gun").objectReferenceValue;
                var muzzle = (Transform)so.FindProperty("m_muzzle").objectReferenceValue;
                Require(pivot && muzzle, "Gun or muzzle reference missing after prefab reload.");
                Require(pivot.name == "WeaponGrip" && pivot.parent.name == "Hand_R", "Grip must follow animated right hand.");
                var gun = Find(root, "Weapon_GrappleGun");
                Require(muzzle == gun.Find("Muzzle") && muzzle.IsChildOf(pivot), "Shot origin must be the actual saved gun muzzle.");
                var animator = root.GetComponentInChildren<Animator>();
                var glove = Find(root, "Hand_R_LOD0").GetComponent<SkinnedMeshRenderer>();
                var mesh = new Mesh();
                try
                {
                    glove.BakeMesh(mesh);
                    // BakeMesh already includes the model scale.
                    Vector3 center = glove.transform.position + glove.transform.rotation * mesh.bounds.center;
                    Require(Vector3.Distance(center, pivot.position) < .04f, "Handle misses the skinned glove.");
                }
                finally { Object.DestroyImmediate(mesh); }
                var localPalm = pivot.localPosition;
                foreach (var clip in animator.runtimeAnimatorController.animationClips.Distinct())
                    foreach (float fraction in new[] { 0f, .125f, .25f, .5f, .75f, .99f })
                    {
                        clip.SampleAnimation(animator.gameObject, clip.length * fraction);
                        foreach (var direction in new[] { Vector3.forward, Vector3.back, Vector3.right, new Vector3(-1, 1, 1), new Vector3(1, -1, 1) })
                        {
                            pivot.rotation = Quaternion.LookRotation(direction);
                            Require(Vector3.Distance(gun.TransformPoint(Handle), pivot.position) < .0001f, "Handle separates from palm while aiming.");
                            Require(Vector3.Distance(pivot.position, pivot.parent.TransformPoint(localPalm)) < .0001f, "Grip leaves animated hand.");
                            Require(Vector3.Distance(muzzle.position, gun.TransformPoint(new Vector3(0, .11217475f, .3254152f))) < .0001f, "Muzzle differs from saved barrel socket.");
                            Require(Vector3.Distance(muzzle.position, pivot.position) < .7f, "Shot origin too far from palm.");
                            samples++;
                        }
                    }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("GRAPPLER_GRIP_PASS: reloaded saved prefab references; " + samples + " animated aiming samples; handle stays in palm and muzzle stays on barrel.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
