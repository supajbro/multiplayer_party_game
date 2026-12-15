using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class CaptureCurrentPauseMenu
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/PauseMenu.prefab");
            if (!prefab) throw new Exception("Saved pause menu missing");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            root.SetActive(true);
            var camera = new GameObject("Capture Camera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f,.15f,.19f);
            camera.orthographic = true;
            var target = new RenderTexture(1920,1080,24);
            camera.targetTexture = target;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            foreach(var text in root.GetComponentsInChildren<Text>()) text.Rebuild(CanvasUpdate.PreRender);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1920,1080,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1920,1080),0,0);
            image.Apply();
            string output = Path.GetFullPath("../../Artifacts/PauseMenu/CurrentPauseMenu.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllBytes(output,image.EncodeToPNG());
            Debug.Log("Captured current saved pause menu: " + output);
            EditorApplication.Exit(0);
        }
        catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
