using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace CouchGuys.Integrations
{
    /// <summary>Bounded encoder worker. No Unity APIs, no encoding or disk writes on render/audio threads.</summary>
    public sealed class NativeCaptureSession
    {
        private sealed class Packet { public byte[] video; public float[] audio; public int length; public long ticks; }
        private readonly BlockingCollection<Packet> m_queue = new(96);
        private readonly object m_gate = new();
        private readonly Thread m_thread;
        private readonly string m_path;
        private readonly int m_width, m_height, m_fps, m_bitrate, m_sampleRate, m_channels;
        private readonly bool m_flip;
        private bool m_completing;
        private long m_started;
        private int m_queuedVideo, m_droppedVideo, m_droppedAudio;
        private long m_frames, m_audioSamples;
        private volatile bool m_ready, m_finished;
        private volatile string m_error;
        public bool Ready => m_ready;
        public bool Finished => m_finished;
        public string Error => m_error;
        public long Frames => Interlocked.Read(ref m_frames);
        public long AudioSamples => Interlocked.Read(ref m_audioSamples);
        public int DroppedVideo => m_droppedVideo;
        public int DroppedAudio => m_droppedAudio;
        public bool CanAcceptVideo => !m_finished && m_error == null && Volatile.Read(ref m_queuedVideo) < 4;
        public long StartedTicks => Interlocked.Read(ref m_started);
        public long EncodedBytes { get; private set; }

        public NativeCaptureSession(string path, int width, int height, int fps, int bitrate, int sampleRate, int channels, bool flip)
        {
            m_path = path; m_width = width; m_height = height; m_fps = fps; m_bitrate = bitrate;
            m_sampleRate = sampleRate; m_channels = channels; m_flip = flip;
            m_thread = new Thread(Encode) { IsBackground = true, Name = "Couch Guys video encoder" };
            m_thread.Start();
        }
        public void Begin(long ticks) => Interlocked.Exchange(ref m_started, ticks);
        // Ownership transfers on success; rejected buffers are returned here, too.
        public bool Video(byte[] rgba, int length, long capturedTicks)
        {
            lock (m_gate)
            {
                if (!m_completing && m_error == null && m_queuedVideo < 4 && m_queue.TryAdd(new Packet { video = rgba, length = length, ticks = capturedTicks }))
                { m_queuedVideo++; return true; }
            }
            ArrayPool<byte>.Shared.Return(rgba); Interlocked.Increment(ref m_droppedVideo); return false;
        }
        // Called on Unity's mixer thread. Copies without modifying the audible output.
        public void Audio(float[] data, int channels)
        {
            long started = StartedTicks;
            if (started == 0 || channels != m_channels || m_finished || m_error != null) return;
            float[] copy = ArrayPool<float>.Shared.Rent(data.Length);
            Array.Copy(data, copy, data.Length);
            long ticks = Stopwatch.GetTimestamp() - (long)(data.Length / (double)(m_sampleRate * channels) * Stopwatch.Frequency);
            lock (m_gate)
            {
                if (!m_completing && m_queue.TryAdd(new Packet { audio = copy, length = data.Length, ticks = Math.Max(started, ticks) })) return;
            }
            ArrayPool<float>.Shared.Return(copy); Interlocked.Increment(ref m_droppedAudio);
        }
        public void Complete() { lock (m_gate) { if (m_completing) return; m_completing = true; m_queue.CompleteAdding(); } }
        public bool Wait(int milliseconds) => m_thread.Join(milliseconds);
        private void Encode()
        {
            IntPtr capture = IntPtr.Zero;
            long previousVideoTicks = -1;
            try
            {
                Check(cg_capture_create(m_path, m_width, m_height, m_fps, m_bitrate, m_sampleRate, m_channels, out capture));
                m_ready = true;
                foreach (var packet in m_queue.GetConsumingEnumerable())
                {
                    try
                    {
                        long time = Math.Max(0, (long)((packet.ticks - StartedTicks) * (10000000.0 / Stopwatch.Frequency)));
                        if (packet.video != null)
                        {
                            if (packet.ticks <= previousVideoTicks) { Interlocked.Increment(ref m_droppedVideo); continue; }
                            Check(cg_capture_video(capture, packet.video, packet.length, time, m_flip ? 1 : 0));
                            previousVideoTicks = packet.ticks; Interlocked.Increment(ref m_frames);
                        }
                        else { Check(cg_capture_audio(capture, packet.audio, packet.length, time)); Interlocked.Add(ref m_audioSamples, packet.length / m_channels); }
                    }
                    finally { Release(packet); }
                }
                Check(cg_capture_finish(capture));
                EncodedBytes = new System.IO.FileInfo(m_path).Length;
            }
            catch (Exception e) { m_error = e.GetType().Name + ": " + e.Message; }
            finally
            {
                if (capture != IntPtr.Zero) cg_capture_destroy(capture);
                lock (m_gate) { m_completing = true; m_queue.CompleteAdding(); }
                while (m_queue.TryTake(out var remaining)) Release(remaining);
                m_finished = true;
            }
        }
        private void Release(Packet packet)
        {
            if (packet.video != null) { ArrayPool<byte>.Shared.Return(packet.video); Interlocked.Decrement(ref m_queuedVideo); }
            if (packet.audio != null) ArrayPool<float>.Shared.Return(packet.audio);
        }
        private static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }
        private const string Dll = "CouchGuysCapture";
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)] private static extern int cg_capture_create(string path, int width, int height, int fps, int bitrate, int sampleRate, int channels, out IntPtr capture);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern int cg_capture_video(IntPtr capture, byte[] rgba, int length, long time, int flip);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern int cg_capture_audio(IntPtr capture, float[] samples, int count, long time);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern int cg_capture_finish(IntPtr capture);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] private static extern void cg_capture_destroy(IntPtr capture);
    }
}
