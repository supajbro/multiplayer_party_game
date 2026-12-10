using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit batch-only regression checks. Never authors or saves project assets.
public static class ValidateRocketLaunch
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Report = "Logs/RocketLaunch.txt";
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    private static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);
    private static Vector3 Origin(PlayerWeaponController owner) =>
        (Vector3)Call(owner, "GetMuzzlePosition", (int)PlayerWeaponType.RocketLauncher, Vector3.zero);
    private static bool Sweep(RocketProjectile rocket, Vector3 start, Vector3 end)
    {
        object[] args = {start, end - start, default(RaycastHit)};
        return (bool)Call(rocket, "Sweep", args);
    }
    private static void Log(string message) => File.AppendAllText(Report, message + "\n");

    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Report, "Rocket launch regression checks\n");
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string path in new[] {
                "Assets/_Project/Prefabs/Players/Player.prefab",
                "Assets/_Project/Prefabs/Players/WheeliePlayer.prefab",
                "Assets/_Project/Prefabs/Players/HoverDeliveryPlayer.prefab",
                "Assets/_Project/Prefabs/Player.prefab"}) ValidatePlayer(path);
            Log("PASS: all rocket launch checks completed.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Log("FAIL: " + exception);
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidatePlayer(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Check(prefab != null, "Missing player prefab: " + path);
        var player = Object.Instantiate(prefab);
        GameObject projectile = null, ground = null, wall = null;
        try
        {
            player.transform.SetPositionAndRotation(new Vector3(20, 0, 20), Quaternion.Euler(0, 35, 0));
            var owner = player.GetComponent<PlayerWeaponController>();
            var settings = new SerializedObject(owner);
            var socket = settings.FindProperty("m_rocketLaunchSocket").objectReferenceValue as Transform;
            Check(socket != null && socket.parent == player.transform, "Launch socket must be saved directly under player root: " + path);
            Vector3 expected = Origin(owner);
            Check(expected.y > .5f, "Launch origin lacks ground clearance: " + path);
            var muzzles = settings.FindProperty("m_muzzles");
            var muzzle = muzzles.GetArrayElementAtIndex(4).objectReferenceValue as Transform;
            bool legacy = path == "Assets/_Project/Prefabs/Player.prefab";
            Check(muzzle != null || legacy, "Cosmetic hand muzzle must remain configured: " + path);

            // Sample actual controller clips throughout their cycles, including locomotion and aim.
            int samples = 0;
            float lowestHandMuzzle = float.PositiveInfinity;
            foreach (var animator in player.GetComponentsInChildren<Animator>(true))
            {
                if (animator.runtimeAnimatorController == null) continue;
                animator.Rebind();
                foreach (var clip in animator.runtimeAnimatorController.animationClips.Distinct())
                {
                    for (int i = 0; i <= 16; i++)
                    {
                        clip.SampleAnimation(animator.gameObject, clip.length * i / 16f);
                        Check(Vector3.Distance(Origin(owner), expected) < .0001f,
                            $"Animation moved gameplay origin: {path}, {clip.name}, sample {i}");
                        if (muzzle != null) lowestHandMuzzle = Mathf.Min(lowestHandMuzzle, muzzle.position.y);
                        samples++;
                    }
                }
            }
            Check(samples > 0 || legacy, "No animation samples checked: " + path);
            // Extreme visual displacement represents a lowered hand or cosmetic hover/recoil.
            if (muzzle != null) muzzle.position = player.transform.position - Vector3.up * 2;
            Check(Vector3.Distance(Origin(owner), expected) < .0001f, "Lowered visual muzzle moved gameplay origin.");
            Log($"PASS: {path}: saved root socket; {samples} animation samples stable; lowest sampled cosmetic muzzle Y={lowestHandMuzzle:F3}.");

            projectile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Weapons/RocketLauncher/RocketProjectile.prefab"), expected, Quaternion.identity);
            var rocket = projectile.GetComponent<RocketProjectile>();
            rocket.InitializeServer(owner, player.GetComponent<PlayerHealth>(), WeaponDefinition.CreateDefaults()[4], ~0);
            var health = player.GetComponent<PlayerHealth>();
            foreach (var collider in player.GetComponentsInChildren<Collider>(true))
                Check(!(bool)Call(rocket, "IsCollisionTarget", collider), "Shooter collider must remain ignored: " + collider.name);

            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = player.transform.position - Vector3.up * .1f;
            ground.transform.localScale = new Vector3(20, .2f, 20);
            foreach (float slope in new[] {0f, 12f, -12f})
            {
                ground.transform.rotation = Quaternion.Euler(slope, 0, 0);
                Physics.SyncTransforms();
                Check(!Sweep(rocket, health.AimPoint, expected), "Ground blocked body-to-launch sweep on slope " + slope);
                Check(!Sweep(rocket, expected, expected + player.transform.forward * .5f), "Ground blocked first movement on slope " + slope);
                foreach (var collider in Physics.OverlapSphere(expected, .09f, ~0, QueryTriggerInteraction.Collide))
                    Check(!(bool)Call(rocket, "IsCollisionTarget", collider), "Launch starts inside an obstruction: " + collider.name);
            }
            ground.transform.rotation = Quaternion.identity;

            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.rotation = player.transform.rotation;
            wall.transform.localScale = new Vector3(2, 2, .02f);
            wall.transform.position = Vector3.Lerp(health.AimPoint, expected, .5f);
            Physics.SyncTransforms();
            Check(Sweep(rocket, health.AimPoint, expected), "Close wall failed to block body-to-launch path.");
            wall.transform.position = expected + player.transform.forward * .3f;
            Physics.SyncTransforms();
            Check(Sweep(rocket, expected, expected + player.transform.forward * .5f), "Thin wall failed to block first movement.");
            wall.transform.position = expected;
            Physics.SyncTransforms();
            Check(Physics.OverlapSphere(expected, .09f).Contains(wall.GetComponent<Collider>()), "Spawn obstruction must be detected.");
            Check((bool)Call(rocket, "IsCollisionTarget", wall.GetComponent<Collider>()), "Spawn obstruction must remain a valid collision.");
            Check(RocketProjectile.FindDamageTarget(player.GetComponentInChildren<Collider>()) == health,
                "Shooter must remain eligible for self splash damage.");
            Log("PASS: shooter collision excluded; flat/sloped ground clear; close wall, thin wall and launch overlap still block; self splash eligibility retained.");

            // Older scene instances without a socket use a body-relative fallback.
            settings.Update();
            settings.FindProperty("m_rocketLaunchSocket").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Check(Vector3.Distance(Origin(owner), player.transform.TransformPoint(new Vector3(0, .9f, .65f))) < .0001f,
                "Missing socket must not fall back to animated hand.");
            settings.FindProperty("m_rocketLaunchSocket").objectReferenceValue = socket;
            settings.ApplyModifiedPropertiesWithoutUndo();
            socket.localPosition += Vector3.right * .1f;
            Check(Vector3.Distance(Origin(owner), socket.position) < .0001f, "Inspector socket customization must be respected.");
            Log("PASS: stable missing-socket fallback and configurable saved socket.");
        }
        finally
        {
            if (wall != null) Object.DestroyImmediate(wall);
            if (ground != null) Object.DestroyImmediate(ground);
            if (projectile != null) Object.DestroyImmediate(projectile);
            Object.DestroyImmediate(player);
        }
    }
}
