using CouchGuys.CameraSystem;
using CouchGuys.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CouchGuys.Networking
{
    /// <summary>Local debug UI; world changes are requested through the owned network player.</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerDebugMenu : MonoBehaviour
    {
        private static PlayerDebugMenu s_openMenu;
        public static bool IsOpen => s_openMenu != null;
        private NetworkPlayerOwnership m_owner;
        private PlayerCharacterAppearance m_appearance;
        private string[] m_modelNames;
        private ThirdPersonPlayerController m_player;
        private ThirdPersonCameraController m_camera;
        private CursorLockMode m_previousLock;
        private bool m_previousVisible;
        private int m_tab;
        private string m_currencyAmount = "1000";
        private Vector2 m_scroll;
        [Header("Performance overlay")]
        [SerializeField, Min(0.1f)] private float m_fpsRefreshInterval = 0.25f;
        [SerializeField] private Vector2 m_fpsInset = new(20f, 16f);
        [SerializeField, Min(18)] private int m_fpsFontSize = 24;
        private bool m_showFps;
        private float m_fpsElapsed;
        private int m_fpsFrames;
        private string m_fpsText = "FPS: --";
        private GUIStyle m_fpsStyle;
        private GamePerformanceRecorder m_performanceRecorder;
        private RuntimeVideoRecorder m_videoRecorder;
        private string m_recordingNote = "";
        private string m_performanceNote = "";
        private GUIStyle m_performanceTextStyle;
        private GUIStyle m_performanceStatusStyle;
        private bool CanShowPerformance => m_owner != null && m_owner.IsOwner &&
            m_owner.IsClientInitialized && m_owner.CanUseDebugFeatures;
        private static readonly string[] Tabs = { "Player", "Spawnables", "AI teammates", "Performance", "Recording" };
        private static readonly string[] TeammateNames =
            { "Human Support", "Combat", "Carrier", "Support", "Trolley", "Grabber" };
        private static readonly string[] SpawnNames =
            { "Pistol", "Assault Rifle", "Shotgun", "Truck", "Grapple Gun", "Rocket Launcher", "Baseball Bat", "Magnetic Hoverboard", "Spawn Wheelie Squad", "Jetpack", "Balloon Gun", "Gnome Railgun", "Police Car (Empty)", "Floating Wheelie Head", "Grillnade" };

        private void Awake()
        {
            m_owner = GetComponent<NetworkPlayerOwnership>();
            m_appearance = GetComponent<PlayerCharacterAppearance>();
            m_player = GetComponent<ThirdPersonPlayerController>();
            m_camera = GetComponentInChildren<ThirdPersonCameraController>(true);
            m_performanceRecorder = GetComponent<GamePerformanceRecorder>();
            m_videoRecorder = GetComponent<RuntimeVideoRecorder>();
        }

        private void Update()
        {
            if (m_showFps && CanShowPerformance)
            {
                m_fpsElapsed += Time.unscaledDeltaTime;
                m_fpsFrames++;
                if (m_fpsElapsed >= Mathf.Max(0.1f, m_fpsRefreshInterval))
                {
                    m_fpsText = $"FPS: {m_fpsFrames / m_fpsElapsed:0}";
                    m_fpsElapsed = 0f;
                    m_fpsFrames = 0;
                }
            }
            if (!m_owner.IsOwner || !m_owner.IsClientInitialized || !m_owner.CanUseDebugFeatures || GameplaySessionController.BlocksLocalInput || CouchGuys.UI.DispatcherMenuController.IsLocalInteractionActive)
            {
                Close();
                return;
            }
            if (Keyboard.current?.f2Key.wasPressedThisFrame ?? false)
            {
                if (s_openMenu == this) Close();
                else
                {
                    if (s_openMenu != null) s_openMenu.Close();
                    m_previousLock = Cursor.lockState;
                    m_previousVisible = Cursor.visible;
                    s_openMenu = this;
                }
            }
            if (s_openMenu == this)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void OnDisable() => Close();
        public static void CloseActive()
        {
            if (s_openMenu != null) s_openMenu.Close();
        }

        private void Close()
        {
            if (s_openMenu != this) return;
            s_openMenu = null;
            Cursor.lockState = m_previousLock;
            Cursor.visible = m_previousVisible;
        }

        private void OnGUI()
        {
            if (m_showFps && CanShowPerformance) DrawFpsCounter();
            if (s_openMenu != this) return;
            float menuTop = m_showFps
                ? Mathf.Max(64f, Screen.height - Screen.safeArea.yMax +
                    (Mathf.Max(0f, m_fpsInset.y) + 40f) * Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f) + 8f)
                : 20f;
            float scale = Mathf.Max(0.25f, Mathf.Min(1f, Screen.width / 540f, Screen.height / (menuTop + 560f)));
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect(20f, menuTop, 500f, 540f), "Debug Menu — F2 to close", GUI.skin.window);
            // Two rows preserve readable labels within the existing compact debug window.
            m_tab = GUILayout.SelectionGrid(m_tab, Tabs, 3, GUILayout.Height(64f));
            m_scroll = GUILayout.BeginScrollView(m_scroll);
            if (m_tab == 0) DrawPlayer();
            else if (m_tab == 1)
            {
                GUILayout.Label("Spawn in front of your player (synced to everyone)");
                for (int index = 0; index < SpawnNames.Length; index++)
                    if (GUILayout.Button(SpawnNames[index], GUILayout.Height(38f))) m_owner.DebugSpawnServerRpc(index);
            }
            else if (m_tab == 2)
            {
                GUILayout.Label("Spawn a teammate near your player (synced to everyone)");
                for (int index = 0; index < TeammateNames.Length; index++)
                    if (GUILayout.Button($"Spawn {TeammateNames[index]}", GUILayout.Height(38f)))
                        m_owner.DebugSpawnTeammateServerRpc((AITeammateRole)index);
            }
            else if (m_tab == 3) DrawPerformance();
            else DrawRecording();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }

        private void DrawPerformance()
        {
            bool showFps = GUILayout.Toggle(m_showFps, "Show FPS counter (top left)", GUILayout.Height(38f));
            if (showFps != m_showFps)
            {
                m_showFps = showFps;
                m_fpsElapsed = 0f;
                m_fpsFrames = 0;
                m_fpsText = "FPS: --";
            }
            GUILayout.Label("Stays visible when the debug menu is closed.");
            GUILayout.Space(12f);
            m_performanceTextStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            m_performanceStatusStyle ??= new GUIStyle(GUI.skin.box) { wordWrap = true };
            if (m_performanceRecorder == null)
            {
                GUILayout.Label("Performance recording is unavailable on this player prefab.");
                return;
            }
            GUILayout.Label("Performance recording");
            GUILayout.Label(m_performanceRecorder.Status, m_performanceStatusStyle);
            if (m_performanceRecorder.IsRecording)
            {
                GUILayout.Label($"Elapsed: {m_performanceRecorder.ElapsedSeconds:0}s | F3: mark a hitch");
                m_performanceNote = GUILayout.TextField(m_performanceNote, 256);
                if (GUILayout.Button("Mark problem / add note", GUILayout.Height(34f)))
                    m_performanceRecorder.MarkProblem(m_performanceNote);
                if (GUILayout.Button("Stop and save report", GUILayout.Height(38f)))
                    m_performanceRecorder.StopRecording();
            }
            else
            {
                bool previousEnabled = GUI.enabled;
                GUI.enabled = previousEnabled && !m_performanceRecorder.IsSaving;
                if (GUILayout.Button("Start performance recording", GUILayout.Height(38f)))
                    m_performanceRecorder.StartRecording();
                GUI.enabled = previousEnabled;
            }
            if (GUILayout.Button("Open recordings folder", GUILayout.Height(34f)))
            {
                try
                {
                    System.IO.Directory.CreateDirectory(m_performanceRecorder.RecordingsDirectory);
                    Application.OpenURL(new System.Uri(m_performanceRecorder.RecordingsDirectory + System.IO.Path.DirectorySeparatorChar).AbsoluteUri);
                }
                catch (System.Exception e) { Debug.LogWarning("Cannot open recordings folder: " + e.Message); }
            }
            GUILayout.Label("Share the saved ZIP with an agent and the matching project version. Includes per-frame data, hitches, events and source guidance.", m_performanceTextStyle);
            GUILayout.Label("Select Stop and save report when finished. Recording adds overhead.", m_performanceTextStyle);
        }

        private void DrawFpsCounter()
        {
            if (m_fpsStyle == null)
            {
                m_fpsStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 12, 0, 0)
                };
                m_fpsStyle.normal.textColor = new Color(1f, 0.95f, 0.85f);
            }
            m_fpsStyle.fontSize = Mathf.Max(18, m_fpsFontSize);
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
            Rect safeArea = Screen.safeArea;
            var rect = new Rect(safeArea.xMin + Mathf.Max(0f, m_fpsInset.x) * scale,
                Screen.height - safeArea.yMax + Mathf.Max(0f, m_fpsInset.y) * scale,
                156f * scale, 40f * scale);
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            GUI.color = new Color(0.078f, 0.161f, 0.212f, 0.96f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;
            GUI.matrix = Matrix4x4.TRS(new Vector3(rect.x, rect.y, 0f), Quaternion.identity, Vector3.one * scale);
            GUI.Label(new Rect(0f, 0f, rect.width / scale, rect.height / scale), m_fpsText, m_fpsStyle);
            GUI.matrix = previousMatrix;
        }

        private void DrawRecording()
        {
            m_performanceTextStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            m_performanceStatusStyle ??= new GUIStyle(GUI.skin.box) { wordWrap = true };
            if (m_videoRecorder == null) { GUILayout.Label("Recording is unavailable on this player prefab."); return; }
            GUILayout.Label("Gameplay recording — Windows x64");
            GUILayout.Label(m_videoRecorder.Status, m_performanceStatusStyle);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !m_videoRecorder.IsBusy;
            GUILayout.Label("Resolution (screen aspect ratio preserved)");
            int resolution = GUILayout.Toolbar(m_videoRecorder.ResolutionHeight == 1080 ? 1 : 0, new[] { "720p", "1080p" });
            m_videoRecorder.ResolutionHeight = resolution == 1 ? 1080 : 720;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Frame rate", GUILayout.Width(100));
            m_videoRecorder.FrameRate = GUILayout.Toolbar(m_videoRecorder.FrameRate == 60 ? 1 : 0, new[] { "30 FPS", "60 FPS" }) == 1 ? 60 : 30;
            GUILayout.EndHorizontal();
            m_videoRecorder.Quality = GUILayout.Toolbar(m_videoRecorder.Quality, new[] { "Low quality", "Medium", "High" });
            m_videoRecorder.RecordAudio = GUILayout.Toggle(m_videoRecorder.RecordAudio, "Record game audio", GUILayout.Height(26));
            m_videoRecorder.RecordPerformance = GUILayout.Toggle(m_videoRecorder.RecordPerformance, "Also record performance diagnostics", GUILayout.Height(26));
            GUI.enabled = previousEnabled;
            if (m_videoRecorder.IsRecording || m_videoRecorder.IsStarting)
            {
                GUILayout.Label($"Elapsed: {m_videoRecorder.ElapsedSeconds:0}s | F10: bookmark");
                m_recordingNote = GUILayout.TextField(m_recordingNote, 256);
                GUI.enabled = previousEnabled && m_videoRecorder.IsRecording;
                if (GUILayout.Button("Add bookmark / note", GUILayout.Height(30))) m_videoRecorder.Bookmark(m_recordingNote);
                GUI.enabled = previousEnabled;
                if (GUILayout.Button("Stop and save recording", GUILayout.Height(36))) m_videoRecorder.StopRecording();
            }
            else
            {
                GUI.enabled = previousEnabled && !m_videoRecorder.IsSaving;
                if (GUILayout.Button("Start recording", GUILayout.Height(36))) m_videoRecorder.StartRecording();
                GUI.enabled = previousEnabled;
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open recordings folder", GUILayout.Height(32))) OpenRecordingDirectory(m_videoRecorder.RecordingsDirectory);
            GUI.enabled = previousEnabled && !string.IsNullOrEmpty(m_videoRecorder.LastDirectory);
            if (GUILayout.Button("Open latest file directory", GUILayout.Height(32))) OpenRecordingDirectory(m_videoRecorder.LastDirectory);
            GUI.enabled = previousEnabled;
            GUILayout.EndHorizontal();
            GUILayout.Label("Saves MP4 video and timestamped bookmarks. Recording continues with the menu closed. Select Stop and save recording when finished.", m_performanceTextStyle);
        }

        private static void OpenRecordingDirectory(string path)
        {
            try
            {
                System.IO.Directory.CreateDirectory(path);
                Application.OpenURL(new System.Uri(path + System.IO.Path.DirectorySeparatorChar).AbsoluteUri);
            }
            catch (System.Exception e) { Debug.LogWarning("Cannot open recording directory: " + e.Message); }
        }

        private void DrawPlayer()
        {
            DrawPlayerModel();
            if (m_player != null)
            {
                m_player.WalkSpeed = Slider("Walk speed", m_player.WalkSpeed, 0f, 30f);
                m_player.RunSpeed = Slider("Run speed", m_player.RunSpeed, 0f, 50f);
                m_player.JumpHeight = Slider("Jump height", m_player.JumpHeight, 0f, 15f);
            }
            if (m_camera != null) m_camera.VerticalAngle = Slider("Camera angle", m_camera.VerticalAngle, -35f, 65f);
            Camera camera = m_owner.PlayerCamera;
            if (camera != null) camera.fieldOfView = Slider("Field of view", camera.fieldOfView, 30f, 120f);
            GUILayout.Space(12f);
            var delivery = FindFirstObjectByType<CouchGuys.Gameplay.Delivery.DeliveryManager>();
            GUILayout.Label($"Shared currency: {(delivery != null ? delivery.CurrentCurrency : 0)}");
            GUILayout.BeginHorizontal();
            m_currencyAmount = GUILayout.TextField(m_currencyAmount, 6, GUILayout.Width(180f));
            bool validAmount = int.TryParse(m_currencyAmount, out int amount) && amount > 0 && amount <= 100000;
            GUI.enabled = validAmount && delivery != null;
            if (GUILayout.Button("Add currency", GUILayout.Height(28f))) m_owner.DebugAddCurrencyServerRpc(amount);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("Amount: 1–100,000");
        }

        private void DrawPlayerModel()
        {
            var catalog = m_appearance != null ? m_appearance.Catalog : null;
            if (catalog == null || catalog.Count < 2) return;
            if (m_modelNames == null || m_modelNames.Length != catalog.Count)
            {
                m_modelNames = new string[catalog.Count];
                for (int i = 0; i < catalog.Count; i++)
                    m_modelNames[i] = catalog[i]?.DisplayName ?? "Unavailable";
            }

            int current = catalog.FindIndex(m_appearance.CharacterId);
            GUILayout.Label("Player model (temporary, visible to everyone)");
            int selected = GUILayout.SelectionGrid(current, m_modelNames, Mathf.Min(3, catalog.Count),
                GUILayout.Height(36f * ((catalog.Count + 2) / 3)));
            if (selected != current) m_owner.DebugSetPlayerModelServerRpc(selected);
            GUILayout.Space(8f);
        }

        private static float Slider(string label, float value, float minimum, float maximum)
        {
            GUILayout.Label($"{label}: {value:0.0}");
            return GUILayout.HorizontalSlider(value, minimum, maximum, GUILayout.Height(22f));
        }
    }
}
