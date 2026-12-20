using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CouchGuys.Integrations;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CouchGuys.Networking
{
    /// <summary>Opt-in Windows x64 screen/audio capture, usable in non-development players.</summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeVideoRecorder : MonoBehaviour
    {
        [SerializeField] private int m_resolutionHeight = 720;
        [SerializeField] private int m_frameRate = 30;
        [SerializeField, Range(0, 2)] private int m_quality = 1;
        [SerializeField] private bool m_recordAudio = true;
        [SerializeField] private bool m_recordPerformance;
        [SerializeField, Min(0f), Tooltip("Zero disables the time limit.")] private float m_maxDurationSeconds;
        [SerializeField, Min(0), Tooltip("Zero disables the file size limit.")] private int m_maxFileMegabytes;
        [Tooltip("Leave off for the tested Windows D3D11 path. Enable only if another graphics backend produces inverted frames.")]
        [SerializeField] private bool m_flipVertically;
        private static RuntimeVideoRecorder s_active;
        private static volatile NativeCaptureSession s_audioSink;
        private NetworkPlayerOwnership m_owner;
        private GamePerformanceRecorder m_performance;
        private NativeCaptureSession m_encoder;
        private Metadata m_metadata;
        private RenderTexture m_screen, m_scaled;
        private Coroutine m_routine;
        private long m_started;
        private int m_screenWidth, m_screenHeight, m_pending, m_droppedReadbacks, m_generation;
        private double m_nextCapture, m_nextSnapshot;
        private bool m_stopping, m_exportStarted, m_exportReported, m_ownsPerformance;
        private Task<string> m_export;
        private string m_directory, m_sidecar, m_indicator, m_captureError;
        private int m_indicatorSecond = -1;
        private readonly Dictionary<string, double> m_highlightTimes = new();
        public bool IsStarting { get; private set; }
        public bool IsRecording { get; private set; }
        public bool IsSaving => m_stopping && (m_export == null || !m_export.IsCompleted);
        public bool IsBusy => IsStarting || IsRecording || IsSaving;
        public string Status { get; private set; } = "Ready — Windows x64 MP4 recording";
        public string LastDirectory => m_directory;
        public string RecordingsDirectory => Path.Combine(Application.persistentDataPath, "VideoRecordings");
        public double ElapsedSeconds => m_started == 0 ? 0 : (Stopwatch.GetTimestamp() - m_started) / (double)Stopwatch.Frequency;
        public int ResolutionHeight { get => m_resolutionHeight; set { if (!IsBusy) m_resolutionHeight = value == 1080 ? 1080 : 720; } }
        public int FrameRate { get => m_frameRate; set { if (!IsBusy) m_frameRate = value == 60 ? 60 : 30; } }
        public int Quality { get => m_quality; set { if (!IsBusy) m_quality = Mathf.Clamp(value, 0, 2); } }
        public bool RecordAudio { get => m_recordAudio; set { if (!IsBusy) m_recordAudio = value; } }
        public bool RecordPerformance { get => m_recordPerformance; set { if (!IsBusy) m_recordPerformance = value; } }

        [Serializable] public sealed class Marker
        {
            public string id, label, category, priority, description, source;
            public double timestampSeconds;
            public long frame;
        }
        [Serializable] public sealed class Metadata
        {
            public int schemaVersion = 1;
            public string recordingId, recordingFilename, startedAtUtc, endedAtUtc, state, stopReason;
            public string timebase = "real-time; timestamps are monotonic seconds since video start; OS encoder may resample frame cadence";
            public string encoder = "Windows Media Foundation H.264/AAC";
            public string frameReference = "Bookmarks use real-time timestampSeconds; frame is the last accepted input frame, or -1 before any input; not an exact file-frame index.";
            public string frameCountMeaning = "Accepted video input samples; OS codec output can contain additional duplicated frames.";
            public int width, height, frameRate, sampleRate, channels, droppedVideoFrames, droppedAudioBlocks;
            public long frameCount, audioSampleFrames;
            public double durationSeconds, performanceClockOffsetSeconds;
            public bool editor, developmentBuild;
            public string unityVersion, buildGuid, performanceReportDirectory, performanceReportFile, performanceError, error;
            public List<Marker> highlights = new();
        }
        private void Awake() { m_owner = GetComponent<NetworkPlayerOwnership>(); m_performance = GetComponent<GamePerformanceRecorder>(); }
        private bool Authorized => m_owner != null && m_owner.IsOwner && m_owner.IsClientInitialized && m_owner.CanUseDebugFeatures;
        public void StartRecording()
        {
            if (IsBusy) return;
            if (!Authorized) { Status = "Recording requires the local debug-enabled player."; return; }
            if (s_active != null || CaptureAndPromote.CaptureHighlight.IsCapturing) { Status = "Stop the other active video recording first."; return; }
            if ((Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) || IntPtr.Size != 8)
            { Status = "Video recording currently requires Windows x64."; return; }
            if (!SystemInfo.supportsAsyncGPUReadback || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            { Status = "Recording needs a graphics device with asynchronous GPU readback."; return; }
            try
            {
                int channels = !m_recordAudio ? 0 : AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : AudioSettings.speakerMode == AudioSpeakerMode.Stereo ? 2 : -1;
                if (channels < 0 || (channels > 0 && AudioSettings.outputSampleRate != 44100 && AudioSettings.outputSampleRate != 48000))
                    throw new InvalidOperationException("Audio recording supports Mono/Stereo at 44.1 or 48 kHz. Disable game audio or use those output settings.");
                m_screenWidth = Screen.width; m_screenHeight = Screen.height;
                int height = m_resolutionHeight == 1080 ? 1080 : 720;
                int width = Mathf.Max(16, Mathf.RoundToInt(height * m_screenWidth / (float)m_screenHeight / 2) * 2);
                if (width > 3840) { width = 3840; height = Mathf.Max(16, Mathf.RoundToInt(width * m_screenHeight / (float)m_screenWidth / 2) * 2); }
                int fps = m_frameRate == 60 ? 60 : 30;
                int bitrate = Mathf.Clamp((int)(width * (double)height * fps * new[] { .08, .14, .22 }[Mathf.Clamp(m_quality, 0, 2)]), 1000000, 40000000);
                var utc = DateTime.UtcNow;
                m_directory = Path.Combine(RecordingsDirectory, utc.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(m_directory);
                File.WriteAllText(Path.Combine(m_directory, "Readme.txt"), "Gameplay.mp4 is a real-time Windows Media Foundation H.264/AAC recording. Gameplay.mp4.capture.json contains bookmarks, recording state, dropped-frame counts and timing. timestampSeconds is authoritative; frame is the last accepted input frame observed at bookmark time (not an exact file-frame index). A state other than complete indicates an unfinished/failed capture. The recorder includes the rendered game UI, but not the OS cursor, desktop audio or microphone. Screen-resolution changes stop the current recording. PerformanceReport.zip is included when this recording started its own diagnostics session and export succeeded. If diagnostics were already running, they remain independently controlled and performanceReportDirectory points to them. Map video time to diagnostic time with: diagnostic_elapsed_s = video_elapsed_s + performanceClockOffsetSeconds. Recording and encoding add CPU/GPU/I/O load; do not use a video-recorded run alone as an uninstrumented performance baseline.\n");
                string media = Path.Combine(m_directory, "Gameplay.mp4"); m_sidecar = media + ".capture.json";
                m_encoder = null;
                m_metadata = new Metadata { recordingId = Guid.NewGuid().ToString("N"), recordingFilename = "Gameplay.mp4", state = "starting",
                    startedAtUtc = utc.ToString("O"), width = width, height = height, frameRate = fps, sampleRate = AudioSettings.outputSampleRate, channels = channels,
                    editor = Application.isEditor, developmentBuild = UnityEngine.Debug.isDebugBuild, unityVersion = Application.unityVersion, buildGuid = Application.buildGUID };
                SaveSnapshot();
                m_screen = new RenderTexture(m_screenWidth, m_screenHeight, 0, RenderTextureFormat.ARGB32);
                m_scaled = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                if (!m_screen.Create() || !m_scaled.Create()) throw new InvalidOperationException("Could not allocate video capture textures.");
                m_encoder = new NativeCaptureSession(media, width, height, fps, bitrate, AudioSettings.outputSampleRate, channels, m_flipVertically);
                m_started = 0; m_pending = m_droppedReadbacks = 0; m_generation++;
                m_nextCapture = m_nextSnapshot = 0; m_indicatorSecond = -1; m_highlightTimes.Clear();
                m_stopping = m_exportStarted = m_exportReported = m_ownsPerformance = false; m_export = null;
                m_captureError = null;
                IsStarting = true; s_active = this; Status = "Starting video encoder...";
                CaptureAndPromote.CaptureHighlight.RuntimeReceiver += OnPluginHighlight;
                CaptureAndPromoteEvents.RuntimeReceiver += OnGameHighlight;
            }
            catch (Exception e) { Status = "Could not start recording: " + e.Message; ReleaseTextures(); }
        }
        private void Update()
        {
            if (IsStarting && m_encoder.Finished) { StopRecording("Encoder could not start: " + m_encoder.Error); }
            else if (IsStarting && m_encoder.Ready)
            {
                m_started = Stopwatch.GetTimestamp(); m_encoder.Begin(m_started);
                IsStarting = false; IsRecording = true;
                m_indicatorSecond = -1;
                if (m_metadata.channels > 0) s_audioSink = m_encoder;
                m_metadata.state = "recording"; m_metadata.startedAtUtc = DateTime.UtcNow.ToString("O");
                if (m_recordPerformance && m_performance != null)
                {
                    bool alreadyRecording = m_performance.IsRecording;
                    m_performance.StartRecording();
                    m_ownsPerformance = !alreadyRecording && m_performance.IsRecording;
                    if (m_performance.IsRecording)
                    {
                        m_metadata.performanceReportDirectory = m_performance.LastDirectory;
                        m_metadata.performanceClockOffsetSeconds = m_performance.ElapsedSeconds - ElapsedSeconds;
                        GamePerformanceRecorder.RecordEvent("video_clock_anchor", "recording_id=" + m_metadata.recordingId + "; video_elapsed_s=" + ElapsedSeconds.ToString("0.000000", CultureInfo.InvariantCulture));
                    }
                    else m_metadata.performanceError = m_performance.Status;
                }
                else if (m_recordPerformance) m_metadata.performanceError = "No performance recorder on this player.";
                Status = string.IsNullOrEmpty(m_metadata.performanceError) ? "Recording video — F10 adds a bookmark" : "Recording video; diagnostics unavailable: " + m_metadata.performanceError;
                m_routine = StartCoroutine(CaptureFrames()); SaveSnapshot();
            }
            if ((IsRecording || IsStarting) && !Authorized) StopRecording("Local ownership, connection or debug access ended");
            if (IsRecording)
            {
                if (Keyboard.current?.f10Key.wasPressedThisFrame ?? false) Bookmark("Manual bookmark");
                if (m_captureError != null) StopRecording(m_captureError);
                else if (m_encoder.Error != null) StopRecording("Encoder failed: " + m_encoder.Error);
                else if (Screen.width != m_screenWidth || Screen.height != m_screenHeight) StopRecording("Screen resolution changed; start a new recording");
                else if (m_maxDurationSeconds > 0 && ElapsedSeconds >= m_maxDurationSeconds) StopRecording("Recording duration limit reached");
                else if (ElapsedSeconds >= m_nextSnapshot)
                {
                    m_nextSnapshot = ElapsedSeconds + 1; SaveSnapshot();
                    try { if (m_maxFileMegabytes > 0 && new FileInfo(Path.Combine(m_directory, "Gameplay.mp4")).Length >= m_maxFileMegabytes * 1024L * 1024L) StopRecording("Recording file size limit reached"); }
                    catch (IOException) { }
                }
            }
            PollExport();
        }
        private IEnumerator CaptureFrames()
        {
            var end = new WaitForEndOfFrame();
            while (IsRecording)
            {
                yield return end;
                if (!IsRecording || ElapsedSeconds < m_nextCapture) continue;
                m_nextCapture = ElapsedSeconds + 1.0 / m_metadata.frameRate;
                if (m_pending >= 2 || !m_encoder.CanAcceptVideo) { m_droppedReadbacks++; continue; }
                RenderTexture previous = RenderTexture.active;
                try { ScreenCapture.CaptureScreenshotIntoRenderTexture(m_screen); Graphics.Blit(m_screen, m_scaled); }
                catch (Exception e) { m_captureError = "Screen capture failed: " + e.Message; continue; }
                finally { RenderTexture.active = previous; }
                long captured = Stopwatch.GetTimestamp(); int generation = m_generation;
                m_pending++;
                try { AsyncGPUReadback.Request(m_scaled, 0, TextureFormat.RGBA32, request =>
                {
                    m_pending--;
                    if (generation != m_generation || (!IsRecording && !m_stopping)) return;
                    if (request.hasError) { m_droppedReadbacks++; m_captureError = "GPU readback failed; recording stopped. Try a supported graphics API."; return; }
                    var data = request.GetData<byte>();
                    byte[] copy = ArrayPool<byte>.Shared.Rent(data.Length);
                    NativeArray<byte>.Copy(data, 0, copy, 0, data.Length);
                    m_encoder.Video(copy, data.Length, captured);
                }); }
                catch (Exception e) { m_pending--; m_captureError = "Could not request GPU readback: " + e.Message; }
            }
        }
        public void StopRecording(string reason = "Stopped by player")
        {
            if (!IsRecording && !IsStarting) return;
            IsRecording = IsStarting = false; m_stopping = true;
            if (s_active == this) s_active = null;
            if (ReferenceEquals(s_audioSink, m_encoder)) s_audioSink = null;
            CaptureAndPromote.CaptureHighlight.RuntimeReceiver -= OnPluginHighlight;
            CaptureAndPromoteEvents.RuntimeReceiver -= OnGameHighlight;
            if (m_routine != null) { StopCoroutine(m_routine); m_routine = null; }
            if (m_pending > 0) AsyncGPUReadback.WaitAllRequests();
            ReleaseTextures(); m_encoder.Complete();
            m_metadata.durationSeconds = ElapsedSeconds;
            m_metadata.stopReason = reason; m_metadata.endedAtUtc = DateTime.UtcNow.ToString("O"); m_metadata.state = "finalizing";
            if (m_ownsPerformance) m_performance.StopRecording("Stopped with video " + m_metadata.recordingId);
            Status = "Finalizing MP4 and bookmarks..."; SaveSnapshot();
            BeginExport();
        }
        private void BeginExport()
        {
            if (m_exportStarted) return;
            m_exportStarted = true;
            // Capture plain managed references/paths now; export survives player despawn.
            var encoder = m_encoder; var metadata = m_metadata;
            var performance = m_ownsPerformance ? m_performance : null;
            string performanceZip = performance != null ? performance.LastDirectory + ".zip" : null;
            string sidecar = m_sidecar, directory = m_directory, captureError = m_captureError; int dropped = m_droppedReadbacks;
            m_export = Task.Run(() =>
            {
                try
                {
                    bool finished = encoder.Wait(30000);
                    metadata.frameCount = encoder.Frames; metadata.audioSampleFrames = encoder.AudioSamples;
                    metadata.droppedVideoFrames = encoder.DroppedVideo + dropped; metadata.droppedAudioBlocks = encoder.DroppedAudio;
                    metadata.error = captureError ?? (finished ? encoder.Error : "Encoder finalization timed out; preserve the partial MP4.");
                    if (metadata.channels > 0 && metadata.audioSampleFrames == 0) metadata.error = (metadata.error ?? "") + " No game audio was received from the listener.";
                    metadata.state = string.IsNullOrEmpty(metadata.error) ? "complete" : "interrupted";
                    if (!ReferenceEquals(performance, null) && !performance.WaitForExport(30000)) metadata.performanceError = "Performance report export timed out; inspect its original directory.";
                    if (performanceZip != null && File.Exists(performanceZip))
                    { File.Copy(performanceZip, Path.Combine(directory, "PerformanceReport.zip"), false); metadata.performanceReportFile = "PerformanceReport.zip"; }
                    else if (performanceZip != null) metadata.performanceError = "Performance report archive unavailable; inspect its original directory for partial data.";
                    AtomicWrite(sidecar, JsonUtility.ToJson(metadata, true)); return null;
                }
                catch (Exception e)
                {
                    metadata.state = "interrupted"; metadata.error = "Export failed: " + e.Message;
                    try { AtomicWrite(sidecar, JsonUtility.ToJson(metadata, true)); } catch { }
                    return e.Message;
                }
            });
        }
        private void PollExport()
        {
            if (!m_stopping || m_exportReported) return;
            if (m_export != null && m_export.IsCompleted)
            {
                m_exportReported = true;
                Status = m_export.Result != null ? "Could not finish metadata export: " + m_export.Result : m_metadata.state == "complete" ? "Saved Gameplay.mp4 and bookmarks." : "Recording incomplete: " + m_metadata.error;
            }
        }
        public void Bookmark(string note) => AddMarker(string.IsNullOrWhiteSpace(note) ? "Manual bookmark" : note, "Manual", "Medium", "manual", "");
        private void OnPluginHighlight(string label, CaptureAndPromote.HighlightPriority priority, string category, string description) => AddMarker(label, category, priority.ToString(), "gameplay", description);
        private void OnGameHighlight(string label, string category) => AddMarker(label, category, "High", "gameplay", "");
        private void AddMarker(string label, string category, string priority, string source, string description)
        {
            if (!IsRecording || m_metadata.highlights.Count >= 10000) return;
            double time = ElapsedSeconds;
            string key = label + "\n" + category;
            if (source != "manual" && m_highlightTimes.TryGetValue(key, out double previous) && time - previous < 1) return;
            if (m_highlightTimes.Count < 10000) m_highlightTimes[key] = time;
            m_metadata.highlights.Add(new Marker { id = Guid.NewGuid().ToString("N"), timestampSeconds = time, frame = m_encoder.Frames - 1,
                label = Clip(label, 256), category = Clip(category, 128), priority = priority, description = Clip(description, 2048), source = source });
            GamePerformanceRecorder.RecordEvent("video_bookmark", "recording_id=" + m_metadata.recordingId + "; video_elapsed_s=" + time.ToString("0.000000", CultureInfo.InvariantCulture) + "; " + Clip(label, 256));
            SaveSnapshot();
        }
        private static string Clip(string s, int max) => s == null ? "" : s.Length > max ? s.Substring(0, max) : s;
        private void SaveSnapshot()
        {
            if (m_metadata == null || m_sidecar == null) return;
            if (m_encoder != null) { m_metadata.frameCount = m_encoder.Frames; m_metadata.audioSampleFrames = m_encoder.AudioSamples; }
            try { AtomicWrite(m_sidecar, JsonUtility.ToJson(m_metadata, true)); }
            catch (Exception e) { Status = "Cannot write recording metadata: " + e.Message; if (IsRecording) StopRecording("Metadata write failed"); }
        }
        private static void AtomicWrite(string path, string text)
        {
            string temp = path + ".tmp"; File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak"); else File.Move(temp, path);
        }
        private void ReleaseTextures()
        {
            if (m_screen != null) { m_screen.Release(); Destroy(m_screen); m_screen = null; }
            if (m_scaled != null) { m_scaled.Release(); Destroy(m_scaled); m_scaled = null; }
        }
        public static void CaptureAudio(float[] data, int channels) { var sink = s_audioSink; sink?.Audio(data, channels); }
        private void OnGUI()
        {
            if (!IsRecording && !IsStarting && !IsSaving) return;
            int second = (int)ElapsedSeconds;
            if (m_indicatorSecond != second || !IsRecording)
            { m_indicatorSecond = second; m_indicator = IsRecording ? $"VIDEO REC {second / 60:00}:{second % 60:00} | F10 bookmark" : IsStarting ? "Starting video..." : "Saving video..."; }
            Rect safe = Screen.safeArea;
            GUI.Box(new Rect(Mathf.Max(safe.xMin, safe.xMax - 300), Screen.height - safe.yMax + 58, 284, 34), m_indicator);
        }
        private void OnDisable() => StopRecording("Player disabled or despawned");
        private void OnApplicationQuit()
        {
            StopRecording("Application quit");
            if (m_encoder != null) m_encoder.Wait(3000);
            PollExport(); if (m_export != null) m_export.Wait(1000);
        }
    }
}
