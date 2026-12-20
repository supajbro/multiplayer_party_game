using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CouchGuys.Networking
{
    // Worker-side code deliberately has no Unity API dependency. CSV always uses invariant units.
    public sealed class PerformanceReportWriter
    {
        public struct Frame
        {
            public int frame, observedFrame, gcCollections;
            public double seconds, frameMs, mainMs, renderMs, gpuMs, gpuTimestamp, recorderMs;
            public long gcBytes, usedBytes, managedBytes, drawCalls, batches, triangles;
            public bool focused, menuOpen;
            public float timeScale;
            public PerformanceWorkload.Totals systems;
        }
        private sealed class Packet { public Frame[] frames; public int count; public string json; }
        private readonly BlockingCollection<Packet> m_queue = new(32);
        private readonly double m_hitchMs;
        private readonly long m_maxBytes;
        private readonly Task m_task;
        private int m_droppedFrames, m_droppedEvents;
        private volatile string m_error;
        private volatile bool m_limitReached;
        private string m_stopReason = "Interrupted; no explicit stop reason received";
        public readonly string DirectoryPath;
        public string ZipPath => DirectoryPath + ".zip";
        public string Error => m_error;
        public bool LimitReached => m_limitReached;
        public bool Finished => m_task.IsCompleted;
        public int DroppedFrames => m_droppedFrames;

        public PerformanceReportWriter(string directory, string sessionJson, double hitchMs, long maxBytes)
        {
            DirectoryPath = directory;
            m_hitchMs = hitchMs;
            m_maxBytes = maxBytes;
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "session.json"), sessionJson, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(directory, "READ_ME_FIRST.txt"), Instructions, new UTF8Encoding(false));
            m_task = Task.Run(Write);
        }
        public bool Submit(Frame[] frames, int count)
        {
            if (!m_queue.IsAddingCompleted && m_queue.TryAdd(new Packet { frames = frames, count = count })) return true;
            Interlocked.Add(ref m_droppedFrames, count);
            return false;
        }
        public void Event(string json)
        {
            if (m_queue.IsAddingCompleted || !m_queue.TryAdd(new Packet { json = json })) Interlocked.Increment(ref m_droppedEvents);
        }
        public void Complete(string reason) { m_stopReason = reason; m_queue.CompleteAdding(); }
        public bool Wait(int milliseconds) => m_task.Wait(milliseconds);
        private static string N(double value) => double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? "" : value.ToString("0.######", CultureInfo.InvariantCulture);
        private static string L(long value) => value < 0 ? "" : value.ToString(CultureInfo.InvariantCulture);
        private static StreamWriter Open(string path) => new(path, false, new UTF8Encoding(false), 65536);
        private const string FrameHeader = "workload_frame,observed_frame,elapsed_s,frame_ms,main_thread_ms,render_thread_ms,recent_gpu_ms,gpu_frame_start_timestamp,gc_allocated_bytes,total_used_bytes,managed_used_bytes,gc_gen0_collection_count_delta,draw_calls,batches,triangles,focused,time_scale,debug_menu_open,previous_recorder_update_ms";
        private static string Row(Frame f) => string.Join(",", f.frame.ToString(CultureInfo.InvariantCulture), f.observedFrame.ToString(CultureInfo.InvariantCulture), N(f.seconds), N(f.frameMs), N(f.mainMs), N(f.renderMs), N(f.gpuMs), N(f.gpuTimestamp), L(f.gcBytes), L(f.usedBytes), L(f.managedBytes), f.gcCollections.ToString(CultureInfo.InvariantCulture), L(f.drawCalls), L(f.batches), L(f.triangles), f.focused ? "1" : "0", N(f.timeScale), f.menuOpen ? "1" : "0", N(f.recorderMs));
        private void Write()
        {
            try
            {
                var durations = new List<double>();
                var worst = new List<Frame>();
                double totalMs = 0, maxMs = 0, overheadMs = 0;
                int hitchCount = 0, unfocused = 0, paused = 0, menus = 0, cpuSamples = 0, gpuSamples = 0, gcSamples = 0;
                long peakMemory = -1, totalGc = 0;
                double windowStart = 0, windowEnd = 0, windowMs = 0, windowMax = 0;
                int windowCount = 0;
                using (var frames = Open(Path.Combine(DirectoryPath, "frames.csv")))
                using (var events = Open(Path.Combine(DirectoryPath, "events.jsonl")))
                using (var systems = Open(Path.Combine(DirectoryPath, "systems.csv")))
                using (var hitches = Open(Path.Combine(DirectoryPath, "hitches.csv")))
                using (var samples = Open(Path.Combine(DirectoryPath, "samples.csv")))
                {
                    frames.WriteLine(FrameHeader); hitches.WriteLine(FrameHeader);
                    systems.WriteLine("workload_frame,elapsed_s,teammate_ai_ms,ai_calls,delivery_update_ms,delivery_update_calls,delivery_physics_ms,delivery_physics_calls,teammate_spawn_ms,teammate_spawn_calls");
                    samples.WriteLine("window_start_s,window_end_s,frame_count,average_fps,average_frame_ms,worst_frame_ms");
                    foreach (var packet in m_queue.GetConsumingEnumerable())
                    {
                        if (m_limitReached) { if (packet.frames != null) Interlocked.Add(ref m_droppedFrames, packet.count); else Interlocked.Increment(ref m_droppedEvents); continue; }
                        if (packet.json != null) events.WriteLine(packet.json);
                        for (int i = 0; i < packet.count; i++)
                        {
                            Frame f = packet.frames[i];
                            string row = Row(f);
                            frames.WriteLine(row);
                            var s = f.systems;
                            systems.WriteLine(string.Join(",", f.frame.ToString(CultureInfo.InvariantCulture), N(f.seconds), N(s.aiMs), s.aiCalls.ToString(CultureInfo.InvariantCulture), N(s.deliveryMs), s.deliveryCalls.ToString(CultureInfo.InvariantCulture), N(s.deliveryPhysicsMs), s.deliveryPhysicsCalls.ToString(CultureInfo.InvariantCulture), N(s.spawnMs), s.spawnCalls.ToString(CultureInfo.InvariantCulture)));
                            durations.Add(f.frameMs); totalMs += f.frameMs; overheadMs += f.recorderMs;
                            maxMs = Math.Max(maxMs, f.frameMs); peakMemory = Math.Max(peakMemory, f.usedBytes);
                            totalGc += Math.Max(0, f.gcBytes);
                            if (f.mainMs >= 0) cpuSamples++; if (f.gpuMs >= 0) gpuSamples++; if (f.gcBytes >= 0) gcSamples++;
                            if (!f.focused) unfocused++; if (f.timeScale == 0) paused++; if (f.menuOpen) menus++;
                            if (f.frameMs >= m_hitchMs) { hitches.WriteLine(row); hitchCount++; }
                            worst.Add(f); worst.Sort((a, b) => b.frameMs.CompareTo(a.frameMs)); if (worst.Count > 20) worst.RemoveAt(20);
                            windowEnd = f.seconds; windowMs += f.frameMs; windowMax = Math.Max(windowMax, f.frameMs); windowCount++;
                            if (f.seconds - windowStart >= 1)
                            {
                                samples.WriteLine(Window(windowStart, f.seconds, windowCount, windowMs, windowMax));
                                windowStart = f.seconds; windowCount = 0; windowMs = windowMax = 0;
                            }
                        }
                        // Flush approximately once per submitted frame batch; retains readable data on interruption.
                        frames.Flush(); systems.Flush(); events.Flush(); hitches.Flush(); samples.Flush();
                        long bytes = frames.BaseStream.Position + systems.BaseStream.Position + events.BaseStream.Position + hitches.BaseStream.Position + samples.BaseStream.Position;
                        if (m_maxBytes > 0 && bytes >= m_maxBytes) m_limitReached = true;
                    }
                    if (windowCount > 0) samples.WriteLine(Window(windowStart, windowEnd, windowCount, windowMs, windowMax));
                }
                durations.Sort();
                double Percentile(double p) => durations.Count == 0 ? double.NaN : durations[Math.Max(0, (int)Math.Ceiling(p * durations.Count) - 1)];
                var report = new StringBuilder();
                report.AppendLine("COUCH GUYS PERFORMANCE REPORT — schema 1");
                report.AppendLine("Stop reason: " + m_stopReason);
                report.AppendLine("Recorded frames: " + durations.Count + "; dropped frames: " + m_droppedFrames + "; dropped events: " + m_droppedEvents);
                report.AppendLine("Output limit reached: " + m_limitReached);
                report.AppendLine("Average FPS: " + N(totalMs > 0 ? durations.Count * 1000 / totalMs : double.NaN));
                report.AppendLine("Frame time ms: p50=" + N(Percentile(.50)) + ", p95=" + N(Percentile(.95)) + ", p99=" + N(Percentile(.99)) + ", worst=" + N(maxMs));
                report.AppendLine("Hitches >= " + N(m_hitchMs) + " ms: " + hitchCount);
                report.AppendLine("Peak total used bytes (blank if unavailable): " + L(peakMemory));
                report.AppendLine("Observed GC allocation bytes (available samples only): " + totalGc);
                report.AppendLine("Measurement coverage (available frames / recorded frames): Main Thread=" + cpuSamples + "/" + durations.Count + ", recent GPU=" + gpuSamples + "/" + durations.Count + ", GC allocations=" + gcSamples + "/" + durations.Count);
                report.AppendLine("Frames unfocused=" + unfocused + ", paused=" + paused + ", debug menu open=" + menus);
                report.AppendLine("Mean recorder main-thread Update ms (excludes worker, initialization, stop, compression): " + N(durations.Count > 0 ? overheadMs / durations.Count : double.NaN));
                report.AppendLine("\nWorst frames: join workload_frame with systems.csv; correlate elapsed_s with events.jsonl.");
                report.AppendLine(FrameHeader);
                foreach (var frame in worst)
                {
                    report.AppendLine(Row(frame));
                    var s = frame.systems;
                    report.AppendLine("  Inclusive local system ms/calls: AI=" + N(s.aiMs) + "/" + s.aiCalls + ", delivery=" + N(s.deliveryMs) + "/" + s.deliveryCalls + ", delivery physics=" + N(s.deliveryPhysicsMs) + "/" + s.deliveryPhysicsCalls + ", teammate spawn=" + N(s.spawnMs) + "/" + s.spawnCalls);
                }
                report.AppendLine("\nThese are measured observations, not automatic root-cause diagnoses. Read READ_ME_FIRST.txt before attributing cost.");
                File.WriteAllText(Path.Combine(DirectoryPath, "summary.txt"), report.ToString(), new UTF8Encoding(false));
                // Originals are retained even when compression fails, and can be read without unpacking.
                ZipFile.CreateFromDirectory(DirectoryPath, ZipPath, CompressionLevel.Fastest, false);
            }
            catch (Exception e)
            {
                m_error = e.GetType().Name + ": " + e.Message;
                try { File.WriteAllText(Path.Combine(DirectoryPath, "INCOMPLETE.txt"), "Recording/export failed: " + m_error + "\nReadable partial files may remain. Do not treat these as a complete session."); } catch { }
            }
        }
        private static string Window(double start, double end, int count, double ms, double max) => string.Join(",", N(start), N(end), count.ToString(CultureInfo.InvariantCulture), N(ms > 0 ? count * 1000 / ms : double.NaN), N(ms / count), N(max));

        public const string Instructions = @"READ THIS FIRST — COUCH GUYS PERFORMANCE CAPTURE (schema 1)
Start with session.json and summary.txt. Files use UTF-8, decimal '.', seconds and milliseconds as named. Empty numeric CSV cells mean unavailable, never zero. No external dependencies are needed to parse them with Python csv/json.
frames.csv contains EVERY accepted frame, not a once-per-second sample. samples.csv is a compact one-second overview. hitches.csv duplicates frames exceeding the configured hitch threshold. systems.csv joins frames.csv by workload_frame. events.jsonl is one JSON object per line, including annotations, scene/session context and warning/error stack traces.
elapsed_s is monotonic time since recording began, anchored to utc_start in session.json. workload_frame is the previous Unity frame observed at the beginning of observed_frame. frame_ms uses a monotonic clock between recorder Updates (not Time.deltaTime, which Unity may clamp). Counters use the latest completed profiler frame, where supported. The first partial frame is excluded.
Focus, time_scale and debug_menu_open are observations at observed_frame; transitions can differ from the workload frame. GC collection delta uses generation 0's collection count, rather than summing generations and double-counting collections. Main-thread warning/error callbacks are captured; background-thread logs are not subscribed.
GPU timing is the latest available completed GPU sample and may lag CPU frames; gpu_frame_start_timestamp is Unity's platform timestamp. Do NOT assume it corresponds to workload_frame. Repeated GPU timestamps are exported as unavailable. CPU thread markers include waits, frame pacing and profiler overhead; high Main Thread duration alone does not prove CPU saturation. Record VSync and frame caps before diagnosing idle waits.
Systems use inclusive Stopwatch elapsed time on the MAIN THREAD, aggregated across ALL local instances and all fixed steps between recorder Updates. They are wall-clock scopes, not exclusive CPU execution. Nested systems may overlap. Zero with zero calls means not executed locally, not missing instrumentation. No timings of remote machines are present. Record host and clients separately to investigate multiplayer.
Source map:
teammate_ai_ms -> Assets/_Project/Scripts/Player/DebugCouchBotController.cs :: Update (includes role/path/weapon work called there)
delivery_update_ms -> Assets/_Project/Scripts/Gameplay/Delivery/DeliveryManager.cs :: Update
delivery_physics_ms -> same file :: FixedUpdate (includes all fixed steps)
teammate_spawn_ms -> Assets/_Project/Scripts/Networking/NeighbourhoodPlayerSpawner.cs :: TrySpawnDebugTeammateServer
Instrumentation is selective: unmeasured code, Unity physics/rendering, jobs and GPU work need follow-up profiling. Do not subtract overlapping scopes or claim an exact method is responsible without source inspection and a repeatable experiment.
Context events are roughly once per second; counts/positions describe that instant, not every frame. Scene/spawn event timestamps describe the moment observed. Warning/error text is bounded and rate-limited; dropped counts are explicit. Logs can include application-specific details: inspect before sharing.
Zero in session.json disables the corresponding duration, frame or output size limit. The byte limit is checked at batch boundaries (a batch can exceed it); originals plus ZIP require additional disk space. Frames/events can be dropped if the bounded writer queue is saturated; see summary. Missing summary.txt, or the presence of INCOMPLETE.txt, indicates interruption/failure; CSV/JSONL may contain only partial data. Buffers are flushed periodically, not synchronously each frame. Abrupt process termination can lose the last buffered frames.
Prefer a standalone build for representative measurements. Editor/development builds and recording itself affect timings. previous_recorder_update_ms measures only recorder main-thread sampling work, not background I/O/ZIP or start/stop. Record an equivalent baseline without recording to measure total impact. Default recording does not enable Deep Profiling.
Early frames can include counter/font/UI warm-up caused by starting recording. Inspect the first seconds separately before attributing a startup hitch to gameplay. A graphics-enabled batch validation session is not a representative gameplay benchmark.
Agent workflow: verify session/build identity and counter availability; inspect p95/p99 and worst frames; join systems by workload_frame; examine events near those elapsed_s timestamps; separate paused/unfocused/menu-open frames; distinguish correlation from causation; inspect named source methods; propose a targeted reproduction and compare the same scene/settings before and after a fix. Missing measurements must be acknowledged. Never claim a log proves a memory leak from a single increase.
session.json includes build GUID/version, optional Inspector source_revision and source_identity captured from the source checkout in Editor or stamped into StreamingAssets at build time. source_identity.revision is Git HEAD, tracked_changes warns about tracked local changes, and project_scripts_sha256 fingerprints all project script bytes (including untracked scripts). This hash does not cover assets or third-party packages and is sensitive to line endings. The stamp may be unavailable on platforms without file-based StreamingAssets. If revision is unknown or source has changed, request the matching source checkout; do not assume the newest commit matches. ZIP and original files contain the same readable data. No binary profiler is required for this report.
";
    }
}
