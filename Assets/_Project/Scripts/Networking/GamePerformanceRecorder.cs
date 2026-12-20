using System;
using System.Diagnostics;
using System.IO;
using CouchGuys.Gameplay.Delivery;
using CouchGuys.Player;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace CouchGuys.Networking
{
    /// <summary>Local, opt-in recording. Saved component; never creates UI or gameplay objects.</summary>
    [DefaultExecutionOrder(-32000), DisallowMultipleComponent]
    public sealed class GamePerformanceRecorder : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Zero disables the time limit.")] private float m_maxDurationSeconds;
        [SerializeField, Min(0), Tooltip("Zero disables the frame limit.")] private int m_maxFrames;
        [SerializeField, Min(0), Tooltip("Zero disables the output size limit.")] private int m_maxOutputMegabytes;
        [SerializeField, Min(16f)] private float m_hitchThresholdMs = 50f;
        [Tooltip("Optional matching source revision for packaged builds. Build GUID is always recorded.")]
        [SerializeField] private string m_sourceRevision = "unknown";
        private static GamePerformanceRecorder s_active;
        private NetworkPlayerOwnership m_owner;
        private PerformanceReportWriter m_writer;
        private PerformanceReportWriter.Frame[] m_buffer;
        private int m_bufferCount, m_frameCount, m_previousFrame, m_gcCount, m_logCount, m_suppressedLogs;
        private long m_started, m_previousTimestamp;
        private double m_nextContext, m_nextFlush, m_previousOverhead, m_logWindow, m_lastGpuTimestamp;
        private string m_lastContext;
        private DeliveryManager m_delivery;
        private bool m_skipPartialFrame;
        private bool m_gpuTimingEnabled;
        private bool m_exportReported;
        private string m_indicator;
        private int m_indicatorSecond = -1;
        private readonly FrameTiming[] m_gpu = new FrameTiming[1];
        private Counter[] m_counters;
        public bool IsRecording { get; private set; }
        public bool IsSaving => !IsRecording && m_writer != null && !m_writer.Finished;
        public string Status { get; private set; } = "Ready to record";
        public string LastDirectory => m_writer?.DirectoryPath;
        /// <summary>For background export coordination. Does not call Unity APIs.</summary>
        internal bool WaitForExport(int milliseconds) => m_writer == null || m_writer.Wait(milliseconds);
        public string RecordingsDirectory => Path.Combine(Application.persistentDataPath, "PerformanceRecordings");
        public double ElapsedSeconds => IsRecording ? (Stopwatch.GetTimestamp() - m_started) / (double)Stopwatch.Frequency : 0;

        private sealed class Counter : IDisposable
        {
            public string name, unit, status;
            public ProfilerRecorder recorder;
            public Counter(ProfilerCategory category, string counterName, string units)
            {
                name = counterName; unit = units;
                try { recorder = ProfilerRecorder.StartNew(category, name, 1); status = recorder.Valid ? "available; blank until first completed sample" : "unavailable in this build/platform"; }
                catch (Exception e) { status = "unavailable: " + e.GetType().Name; }
            }
            public long Value => recorder.Valid && recorder.Count > 0 ? recorder.LastValue : -1;
            public void Dispose() => recorder.Dispose();
        }
        [Serializable] private sealed class Session
        {
            public int schema_version = 1;
            public string utc_start, product, application_version, build_guid, unity_version, source_revision, platform, operating_system, cpu, gpu, graphics_api, scene, initial_network_role;
            public bool editor, development_build, frame_timing_stats_enabled;
            public int cpu_cores, system_memory_mb, gpu_memory_mb, width, height, quality_index, target_fps, vsync_count, max_frames, max_output_mb;
            public float max_duration_s, hitch_threshold_ms, fixed_delta_s, maximum_delta_s;
            public string[] counter_availability;
            public PerformanceSourceIdentity source_identity;
        }
        [Serializable] private sealed class ReportEvent
        {
            public double elapsed_s;
            public int observed_frame;
            public string type, message, stack;
            public Context context;
        }
        [Serializable] private sealed class Context
        {
            public string scene, role, quality;
            public int width, height, target_fps, vsync, players, ai_teammates, stage, active_deliveries;
            public bool focused, debug_menu_open, active_delivery;
            public float time_scale, player_x, player_y, player_z;
        }
        private void Awake() => m_owner = GetComponent<NetworkPlayerOwnership>();
        private bool Authorized => m_owner != null && m_owner.IsOwner && m_owner.IsClientInitialized && m_owner.CanUseDebugFeatures;
        private string Role => m_owner == null ? "unknown" : m_owner.IsServerInitialized ? "host" : "client";
        public void StartRecording()
        {
            if (IsRecording || IsSaving) return;
            if (!Authorized) { Status = "Recording requires the local debug-enabled player."; return; }
            if (s_active != null) { Status = "A performance recording is already active."; return; }
            try
            {
                m_counters = new[] {
                    new Counter(ProfilerCategory.Internal, "Main Thread", "nanoseconds"),
                    new Counter(ProfilerCategory.Internal, "Render Thread", "nanoseconds"),
                    new Counter(ProfilerCategory.Memory, "GC Allocated In Frame", "bytes"),
                    new Counter(ProfilerCategory.Memory, "Total Used Memory", "bytes"),
                    new Counter(ProfilerCategory.Memory, "GC Used Memory", "bytes"),
                    new Counter(ProfilerCategory.Render, "Draw Calls Count", "count"),
                    new Counter(ProfilerCategory.Render, "Batches Count", "count"),
                    new Counter(ProfilerCategory.Render, "Triangles Count", "count") };
                string[] availability = new string[m_counters.Length];
                for (int i = 0; i < availability.Length; i++) availability[i] = m_counters[i].name + " [" + m_counters[i].unit + "]: " + m_counters[i].status;
                var utc = DateTime.UtcNow;
                m_gpuTimingEnabled = FrameTimingManager.IsFeatureEnabled();
                var session = new Session {
                    utc_start = utc.ToString("O"), product = Application.productName, application_version = Application.version,
                    build_guid = Application.buildGUID, unity_version = Application.unityVersion, source_revision = m_sourceRevision,
                    platform = Application.platform.ToString(), operating_system = SystemInfo.operatingSystem,
                    cpu = SystemInfo.processorType, cpu_cores = SystemInfo.processorCount, gpu = SystemInfo.graphicsDeviceName,
                    graphics_api = SystemInfo.graphicsDeviceType.ToString(), system_memory_mb = SystemInfo.systemMemorySize,
                    gpu_memory_mb = SystemInfo.graphicsMemorySize, width = Screen.width, height = Screen.height,
                    quality_index = QualitySettings.GetQualityLevel(), target_fps = Application.targetFrameRate, vsync_count = QualitySettings.vSyncCount,
                    editor = Application.isEditor, development_build = UnityEngine.Debug.isDebugBuild,
                    frame_timing_stats_enabled = m_gpuTimingEnabled, scene = SceneManager.GetActiveScene().path,
                    initial_network_role = Role, counter_availability = availability, source_identity = PerformanceSourceIdentity.Read(), max_duration_s = m_maxDurationSeconds,
                    max_frames = m_maxFrames, max_output_mb = m_maxOutputMegabytes,
                    hitch_threshold_ms = Mathf.Max(16f, m_hitchThresholdMs), fixed_delta_s = Time.fixedDeltaTime, maximum_delta_s = Time.maximumDeltaTime };
                string directory = Path.Combine(RecordingsDirectory, utc.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                m_writer = new PerformanceReportWriter(directory, JsonUtility.ToJson(session, true), session.hitch_threshold_ms, session.max_output_mb * 1024L * 1024L);
                m_exportReported = false;
                m_indicatorSecond = -1;
                m_buffer = new PerformanceReportWriter.Frame[128];
                m_bufferCount = m_frameCount = m_logCount = m_suppressedLogs = 0;
                m_started = m_previousTimestamp = Stopwatch.GetTimestamp();
                m_previousFrame = Time.frameCount;
                m_gcCount = GC.CollectionCount(0);
                m_nextContext = m_nextFlush = m_previousOverhead = m_logWindow = m_lastGpuTimestamp = 0;
                m_lastContext = null;
                m_skipPartialFrame = true;
                PerformanceWorkload.Reset(); PerformanceWorkload.Active = true;
                s_active = this; IsRecording = true;
                Application.logMessageReceived += OnLog;
                SceneManager.activeSceneChanged += OnSceneChanged;
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
                Status = "Recording...";
                AddEvent("recording_started", "Local process only; source revision: " + m_sourceRevision);
                CaptureContext();
            }
            catch (Exception e)
            {
                StopRecording("Initialization failed");
                ReleaseCounters();
                Status = "Could not start recording: " + e.Message;
            }
        }
        private void Update()
        {
            if (!IsRecording)
            {
                if (m_writer != null && m_writer.Finished && !m_exportReported)
                {
                    m_exportReported = true;
                    Status = m_writer.Error == null ? "Saved report and ZIP: " + Path.GetFileName(m_writer.DirectoryPath) : "Export failed; partial files retained: " + m_writer.Error;
                }
                return;
            }
            if (!Authorized) { StopRecording("Local ownership, connection or debug access ended"); return; }
            if (m_writer.Error != null) { StopRecording("Writer failed: " + m_writer.Error); return; }
            if (m_writer.LimitReached) { StopRecording("Output size limit reached"); return; }
            if (Keyboard.current?.f3Key.wasPressedThisFrame ?? false) MarkProblem("F3: player noticed a problem");
            long started = Stopwatch.GetTimestamp();
            if (Time.frameCount == m_previousFrame) return;
            if (m_skipPartialFrame)
            {
                m_skipPartialFrame = false; m_previousTimestamp = started; m_previousFrame = Time.frameCount;
                PerformanceWorkload.Take(Time.frameCount - 1);
                return;
            }
            double seconds = (started - m_started) / (double)Stopwatch.Frequency;
            if (m_gpuTimingEnabled) FrameTimingManager.CaptureFrameTimings();
            double gpuMs = -1, gpuStamp = -1;
            if (m_gpuTimingEnabled && FrameTimingManager.GetLatestTimings(1, m_gpu) > 0 && m_gpu[0].frameStartTimestamp != m_lastGpuTimestamp)
            {
                m_lastGpuTimestamp = m_gpu[0].frameStartTimestamp;
                if (m_gpu[0].gpuFrameTime > 0) { gpuMs = m_gpu[0].gpuFrameTime; gpuStamp = m_gpu[0].frameStartTimestamp; }
            }
            int gc = GC.CollectionCount(0);
            var sample = new PerformanceReportWriter.Frame {
                frame = m_previousFrame, observedFrame = Time.frameCount, seconds = seconds,
                frameMs = (started - m_previousTimestamp) * 1000.0 / Stopwatch.Frequency,
                mainMs = Milliseconds(m_counters[0].Value), renderMs = Milliseconds(m_counters[1].Value),
                gpuMs = gpuMs, gpuTimestamp = gpuStamp, gcBytes = m_counters[2].Value,
                usedBytes = m_counters[3].Value, managedBytes = m_counters[4].Value,
                drawCalls = m_counters[5].Value, batches = m_counters[6].Value, triangles = m_counters[7].Value,
                gcCollections = Math.Max(0, gc - m_gcCount), focused = Application.isFocused, timeScale = Time.timeScale,
                menuOpen = PlayerDebugMenu.IsOpen, recorderMs = m_previousOverhead, systems = PerformanceWorkload.Take(m_previousFrame) };
            m_previousFrame = Time.frameCount; m_previousTimestamp = started; m_gcCount = gc;
            m_buffer[m_bufferCount++] = sample; m_frameCount++;
            if (m_bufferCount == m_buffer.Length || seconds >= m_nextFlush) { Flush(); m_nextFlush = seconds + 1; }
            if (seconds >= m_nextContext) { CaptureContext(); m_nextContext = seconds + 1; }
            m_previousOverhead = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (m_maxDurationSeconds > 0 && seconds >= m_maxDurationSeconds) StopRecording("Duration limit reached");
            else if (m_maxFrames > 0 && m_frameCount >= m_maxFrames) StopRecording("Frame limit reached");
        }
        private void OnGUI()
        {
            if (!IsRecording && !IsSaving) return;
            int seconds = (int)ElapsedSeconds;
            if (seconds != m_indicatorSecond || !IsRecording)
            {
                m_indicatorSecond = seconds;
                m_indicator = IsRecording ? $"REC {seconds / 60:00}:{seconds % 60:00} | F3: mark problem" : "Saving performance report...";
            }
            Rect safe = Screen.safeArea;
            GUI.Box(new Rect(Mathf.Max(safe.xMin, safe.xMax - 268f), Screen.height - safe.yMax + 16f, 252f, 34f), m_indicator);
        }
        private static double Milliseconds(long ns) => ns < 0 ? -1 : ns / 1000000.0;
        private void Flush()
        {
            if (m_bufferCount == 0) return;
            m_writer.Submit(m_buffer, m_bufferCount);
            m_buffer = new PerformanceReportWriter.Frame[128]; m_bufferCount = 0;
        }
        public void StopRecording(string reason = "Stopped by player")
        {
            if (!IsRecording) return;
            AddEvent("recording_stopped", reason + "; suppressed log events=" + m_suppressedLogs);
            IsRecording = false;
            if (s_active == this) { s_active = null; PerformanceWorkload.Active = false; PerformanceWorkload.Reset(); }
            Application.logMessageReceived -= OnLog;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            if (m_delivery != null)
            {
                m_delivery.DeliveriesChanged -= OnDeliveriesChanged;
                m_delivery.StateChanged -= OnDeliveryStateChanged;
            }
            m_delivery = null;
            Flush(); m_writer.Complete(reason + "; suppressed warning/error events=" + m_suppressedLogs); ReleaseCounters();
            Status = "Saving report and ZIP...";
        }
        private void ReleaseCounters()
        {
            if (m_counters == null) return;
            foreach (var counter in m_counters) counter.Dispose();
            m_counters = null;
        }
        public void MarkProblem(string note)
        {
            if (!IsRecording) return;
            CaptureContext();
            AddEvent("player_annotation", string.IsNullOrWhiteSpace(note) ? "Player noticed a performance problem" : note);
        }
        public static void RecordEvent(string type, string message) { if (s_active != null) s_active.AddEvent(type, message); }
        private void AddEvent(string type, string message, string stack = null)
        {
            if (!IsRecording) return;
            m_writer.Event(JsonUtility.ToJson(new ReportEvent { elapsed_s = ElapsedSeconds, observed_frame = Time.frameCount,
                type = type, message = Clip(message, 4096), stack = Clip(stack, 8192) }));
        }
        private static string Clip(string text, int max) => text == null || text.Length <= max ? text : text.Substring(0, max) + " [truncated]";
        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            double now = ElapsedSeconds;
            if (now - m_logWindow >= 1) { m_logWindow = now; m_logCount = 0; }
            if (++m_logCount > 10) { m_suppressedLogs++; return; }
            AddEvent("unity_" + type.ToString().ToLowerInvariant(), message, stack);
        }
        private void OnSceneChanged(Scene oldScene, Scene next) => AddEvent("active_scene_changed", oldScene.path + " -> " + next.path);
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddEvent("scene_loaded", scene.path + "; " + mode);
        private void OnSceneUnloaded(Scene scene) => AddEvent("scene_unloaded", scene.path);
        private void OnDeliveriesChanged() => AddEvent("deliveries_changed", "Active deliveries: " + (m_delivery != null ? m_delivery.Deliveries.Count : 0));
        private void OnDeliveryStateChanged(DeliveryState state) => AddEvent("delivery_state", state.ToString());
        private void OnApplicationPause(bool paused) => AddEvent("application_pause", paused.ToString());
        private void OnApplicationFocus(bool focused) => AddEvent("application_focus", focused.ToString());
        private void CaptureContext()
        {
            if (m_delivery == null)
            {
                m_delivery = FindFirstObjectByType<DeliveryManager>();
                if (m_delivery != null)
                {
                    m_delivery.DeliveriesChanged += OnDeliveriesChanged;
                    m_delivery.StateChanged += OnDeliveryStateChanged;
                }
            }
            int players = 0, bots = 0;
            foreach (var health in PlayerHealth.Instances)
                if (health != null && health.IsSpawned) { if (health.IsAiTeammate) bots++; else players++; }
            Vector3 p = transform.position;
            var context = new Context { scene = SceneManager.GetActiveScene().path, role = Role, width = Screen.width, height = Screen.height,
                quality = QualitySettings.names[QualitySettings.GetQualityLevel()], target_fps = Application.targetFrameRate, vsync = QualitySettings.vSyncCount,
                players = players, ai_teammates = bots, focused = Application.isFocused, time_scale = Time.timeScale,
                debug_menu_open = PlayerDebugMenu.IsOpen, active_delivery = m_delivery != null && m_delivery.HasActiveDelivery,
                stage = m_delivery != null ? m_delivery.ActiveStageIndex : -1, active_deliveries = m_delivery != null ? m_delivery.Deliveries.Count : 0,
                player_x = p.x, player_y = p.y, player_z = p.z };
            string json = JsonUtility.ToJson(context);
            // Position is included, so this is normally one context event per second while moving.
            if (json != m_lastContext)
            {
                m_writer.Event(JsonUtility.ToJson(new ReportEvent { elapsed_s = ElapsedSeconds,
                    observed_frame = Time.frameCount, type = "context", context = context }));
                m_lastContext = json;
            }
        }
        private void OnDisable() => StopRecording("Recorder disabled or local player despawned");
        private void OnApplicationQuit() { StopRecording("Application quit"); m_writer?.Wait(2000); }
    }
}
