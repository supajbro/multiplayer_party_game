using System;
using System.IO;
using CouchGuys.Gameplay.Vehicles;
using UnityEditor;
using UnityEngine;

public static class ValidateHoverboardBoarding
{
    public static void Run()
    {
        GameObject armed = null, original = null, player = null;
        try
        {
            armed = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Vehicles/ArmedMagneticHoverboard.prefab");
            original = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Vehicles/MagneticHoverboard.prefab");
            player = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Players/Player.prefab");
            var board = armed.GetComponent<MagneticHoverboardController>();
            var capsule = player.GetComponent<CharacterController>();
            // Current robot root lies below its physical soles. Test grounded roots,
            // outside the board's chassis/deck/gun colliders, rather than deck poses.
            float rootY = -(capsule.center.y - capsule.height * .5f) - board.Settings.HoverHeight;
            var report = new System.Text.StringBuilder();
            void Check(bool ok, string message)
            {
                if (!ok) throw new Exception(message);
                report.AppendLine("PASS: " + message);
            }
            Check(board.Settings.UseBoardingArea, "Armed board enables independent boarding volume");
            Vector3 anchor = board.DriverAnchor.localPosition;
            foreach (float yaw in new[] { 0f, 93f })
            {
                armed.transform.SetPositionAndRotation(new Vector3(20, board.Settings.HoverHeight, -15), Quaternion.Euler(0, yaw, 0));
                foreach (Vector3 local in new[] {
                    new Vector3(-1.4f, rootY, .1f), new Vector3(1.4f, rootY, .1f),
                    new Vector3(0, rootY, 2.9f), new Vector3(0, rootY, -2.9f) })
                    Check(board.IsInMountRange(armed.transform.TransformPoint(local)), "Grounded boarding at " + local + " yaw=" + yaw);
                foreach (Vector3 local in new[] {
                    new Vector3(2f, rootY, 0), new Vector3(0, rootY, 3.6f),
                    new Vector3(0, 3f, 0), new Vector3(0, -3f, 0) })
                    Check(!board.IsInMountRange(armed.transform.TransformPoint(local)), "Reject distant root " + local + " yaw=" + yaw);
            }
            Check(!board.IsInMountRange(new Vector3(float.NaN, 0, 0)), "Reject invalid network coordinates");
            Check(board.DriverAnchor.localPosition == anchor && board.Settings.DriverPositionOffset == anchor, "Driver standing position preserved");
            var oldBoard = original.GetComponent<MagneticHoverboardController>();
            Check(!oldBoard.Settings.UseBoardingArea, "Original magnetic board retains spherical interaction");
            Check(oldBoard.IsInMountRange(oldBoard.MountPosition + Vector3.right * 1.7f), "Original board accepts nearby root");
            Check(!oldBoard.IsInMountRange(oldBoard.MountPosition + Vector3.right * 1.9f), "Original board rejects distant root");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/hoverboard-boarding-validation.txt", report.ToString());
            Debug.Log(report.ToString());
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        finally
        {
            if (armed != null) PrefabUtility.UnloadPrefabContents(armed);
            if (original != null) PrefabUtility.UnloadPrefabContents(original);
            if (player != null) PrefabUtility.UnloadPrefabContents(player);
        }
    }
}
