using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using CouchGuys.Integrations;
using CouchGuys.Networking;
using FishNet.Managing;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Included only in the isolated non-development test player, never in the source game's build.
public sealed class RuntimeCaptureValidation : MonoBehaviour
{
    public GameObject bootstrapPrefab;
    public NetworkObject playerPrefab;
    string output;
    RuntimeVideoRecorder recorder;
    PlayerDebugMenu menu;
    NetworkManager host;
    int renderedFrames, guiFrames;
    static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    [StructLayout(LayoutKind.Sequential)] struct WindowRect { public int left, top, right, bottom; }
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out WindowRect rect);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out WindowRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    void Check(bool passed, string message)
    {
        File.AppendAllText(Path.Combine(output, "Results.txt"), (passed ? "PASS: " : "FAIL: ") + message + "\n");
        if (!passed) throw new Exception(message);
    }
    IEnumerator Start()
    {
        output = Arg("--output", Path.GetFullPath("CaptureValidation")); Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "Results.txt"), "Standalone release video validation\n");
        Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
        // Catch coroutine assertions so failures exit instead of leaving a hidden player running.
        var probe = Probe();
        while (true)
        {
            object current;
            try { if (!probe.MoveNext()) break; current = probe.Current; }
            catch (Exception e) { File.AppendAllText(Path.Combine(output, "Results.txt"), e + "\n"); recorder?.StopRecording("Validation failed"); Application.Quit(1); yield break; }
            yield return current;
        }
        Application.Quit(0);
    }
    IEnumerator Probe()
    {
        Check(!Debug.isDebugBuild && !Application.isEditor, "Running a non-development standalone build");
        int requestedWidth = int.Parse(Arg("-screen-width", "1920")), requestedHeight = int.Parse(Arg("-screen-height", "1080"));
        if (Screen.width != requestedWidth || Screen.height != requestedHeight)
        {
            // This process runs only on the private validation desktop. Resize its own window
            // beyond the physical monitor width to exercise a genuine ultrawide backbuffer.
            IntPtr window = GetActiveWindow();
            if (window == IntPtr.Zero) window = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
            if (GetWindowRect(window, out var outer) && GetClientRect(window, out var client))
                SetWindowPos(window, IntPtr.Zero, 0, 0, requestedWidth + outer.right - outer.left - client.right,
                    requestedHeight + outer.bottom - outer.top - client.bottom, 0x16);
            yield return new WaitForSecondsRealtime(.3f);
        }
        Check(Screen.width == requestedWidth && Screen.height == requestedHeight, "Actual render resolution " + Screen.width + "x" + Screen.height);
        foreach (var existing in Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None)) Destroy(existing.gameObject);
        yield return null;
        var boot = Instantiate(bootstrapPrefab); host = boot.GetComponent<NetworkManager>();
        host.TransportManager.Transport.SetPort(7803); host.ServerManager.StartConnection(); host.ClientManager.StartConnection();
        double until = Time.realtimeSinceStartupAsDouble + 15;
        while ((!host.IsClientStarted || host.ServerManager.Clients.Count == 0) && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(host.IsClientStarted && host.ServerManager.Clients.Count > 0, "Loopback host connected");
        var connection = host.ServerManager.Clients.Values.First(); host.SceneManager.AddConnectionToScene(connection, SceneManager.GetActiveScene());
        var player = Instantiate(playerPrefab, Vector3.zero, Quaternion.identity);
        recorder = player.GetComponent<RuntimeVideoRecorder>(); menu = player.GetComponent<PlayerDebugMenu>();
        recorder.StartRecording(); Check(!recorder.IsRecording && !recorder.IsStarting, "Uninitialized player cannot start recording");
        host.ServerManager.Spawn(player, connection);
        var owner = player.GetComponent<NetworkPlayerOwnership>();
        until = Time.realtimeSinceStartupAsDouble + 10;
        while ((!owner.IsOwner || !owner.IsClientInitialized) && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(owner.IsOwner && owner.IsClientInitialized, "Local ownership initialized");
        recorder.StartRecording(); Check(!recorder.IsStarting, "Release debug restrictions preserved for ordinary player name");
        typeof(NetworkPlayerOwnership).GetMethod("SetDisplayNameServerRpc", Private).Invoke(owner, new object[] { "supajbro" });
        until = Time.realtimeSinceStartupAsDouble + 5;
        while (!owner.CanUseDebugFeatures && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(owner.CanUseDebugFeatures, "Existing authorized release identity can access recording");
        foreach (var b in player.GetComponentsInChildren<MonoBehaviour>())
            if (b.GetType().Name == "ThirdPersonPlayerController" || b.GetType().Name == "ThirdPersonCameraController") b.enabled = false;
        owner.PlayerCamera.cullingMask = 0; owner.PlayerCamera.clearFlags = CameraClearFlags.SolidColor; owner.PlayerCamera.backgroundColor = new Color(.078f,.161f,.212f);
        Camera.onPostRender += _ => renderedFrames++;
        yield return new WaitForSecondsRealtime(.3f);
        Check(owner.PlayerCamera.enabled && owner.PlayerCamera.gameObject.activeInHierarchy, "Player camera is active");
        Check(renderedFrames > 0 && guiFrames > 0, "Camera and GUI are rendering: camera=" + renderedFrames + ", GUI=" + guiFrames);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "Baseline.png"));
        yield return new WaitForSecondsRealtime(.2f);
        var source = gameObject.AddComponent<AudioSource>();
        source.spatialBlend = 0; source.loop = true;
        var clip = AudioClip.Create("validation tone", 48000, 1, 48000, false);
        float[] samples = new float[48000]; for (int i = 0; i < samples.Length; i++) samples[i] = (float)(Math.Sin(i * 2 * Math.PI * 440 / 48000) * .2);
        clip.SetData(samples, 0); source.clip = clip; source.Play();
        recorder.RecordAudio = true; recorder.RecordPerformance = true; recorder.ResolutionHeight = 720; recorder.FrameRate = 30;
        recorder.StartRecording();
        until = Time.realtimeSinceStartupAsDouble + 10;
        while (recorder.IsStarting && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(recorder.IsRecording, "Runtime screen/audio capture starts: " + recorder.Status);
        string directory = recorder.LastDirectory;
        recorder.StartRecording(); Check(recorder.LastDirectory == directory, "Repeated start preserves one session");
        recorder.Bookmark("Release note: café, comma, \"quote\"");
        CaptureAndPromoteEvents.Report("Validation incident", "Test");
        CaptureAndPromote.CaptureHighlight.Mark("Plugin runtime marker", CaptureAndPromote.HighlightPriority.High);
        Time.timeScale = 0;
        typeof(PlayerDebugMenu).GetField("m_tab", Private).SetValue(menu, 4);
        typeof(PlayerDebugMenu).GetField("s_openMenu", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, menu);
        yield return new WaitForSecondsRealtime(1);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "Recording-Active.png"));
        yield return new WaitForSecondsRealtime(.5f);
        PlayerDebugMenu.CloseActive(); Check(recorder.IsRecording, "Recording survives menu closure and paused time scale");
        Time.timeScale = 1; yield return new WaitForSecondsRealtime(1.5f);
        recorder.StopRecording(); recorder.StopRecording();
        until = Time.realtimeSinceStartupAsDouble + 30;
        while (recorder.IsSaving && Time.realtimeSinceStartupAsDouble < until) yield return null;
        yield return null;
        Check(!recorder.IsSaving, "MP4 finalization completes");
        string sidecar = Path.Combine(directory, "Gameplay.mp4.capture.json");
        var metadata = JsonUtility.FromJson<RuntimeVideoRecorder.Metadata>(File.ReadAllText(sidecar));
        Check(metadata.state == "complete", "Video metadata complete: " + metadata.error);
        Check(metadata.frameCount > 10 && metadata.audioSampleFrames > 1000, "Video frames and mixed game audio captured");
        Check(metadata.highlights.Count >= 3, "Manual, project-event and plugin bookmarks exported");
        Check(File.Exists(Path.Combine(directory, "PerformanceReport.zip")), "Accompanying performance report saved alongside MP4");
        File.Copy(Path.Combine(directory, "Gameplay.mp4"), Path.Combine(output, "Gameplay.mp4"), true);
        File.Copy(sidecar, Path.Combine(output, "Gameplay.mp4.capture.json"), true);
        File.Copy(Path.Combine(directory, "PerformanceReport.zip"), Path.Combine(output, "PerformanceReport.zip"), true);
        typeof(PlayerDebugMenu).GetField("s_openMenu", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, menu);
        yield return new WaitForSecondsRealtime(.2f);
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "Recording-Saved.png"));
        yield return new WaitForSecondsRealtime(.3f);
        recorder.RecordPerformance = false; recorder.RecordAudio = false; recorder.StartRecording();
        until = Time.realtimeSinceStartupAsDouble + 10;
        while (recorder.IsStarting && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(recorder.IsRecording, "A second video-only session starts");
        yield return new WaitForSecondsRealtime(.4f);
        string second = recorder.LastDirectory;
        recorder.enabled = false;
        until = Time.realtimeSinceStartupAsDouble + 15;
        while (recorder.IsSaving && Time.realtimeSinceStartupAsDouble < until) yield return null;
        Check(JsonUtility.FromJson<RuntimeVideoRecorder.Metadata>(File.ReadAllText(Path.Combine(second, "Gameplay.mp4.capture.json"))).state == "complete", "Disabled recorder still finalizes its video and metadata");
        File.AppendAllText(Path.Combine(output, "Results.txt"), "COMPLETE\n");
    }
    void OnGUI()
    {
        if (Event.current.type == EventType.Repaint) guiFrames++;
        GUI.color = Color.red; GUI.DrawTexture(new Rect(Screen.width - 140, 120, 100, 80), Texture2D.whiteTexture);
        GUI.color = Color.blue; GUI.DrawTexture(new Rect(Screen.width - 140, Screen.height - 100, 100, 80), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
    static string Arg(string name, string fallback) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i+1] : fallback; }
}
