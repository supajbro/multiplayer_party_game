using System;
using System.Buffers;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using CouchGuys.Integrations;

static class CaptureEncoderSmokeTests
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS: " + message); }
    static void Main(string[] args)
    {
        string dll = Path.GetFullPath(args[0]); string output = Path.GetFullPath(args[1]); Directory.CreateDirectory(output);
        NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, _, _) => name == "CouchGuysCapture" ? NativeLibrary.Load(dll) : IntPtr.Zero);
        var session = new NativeCaptureSession(Path.Combine(output, "EncoderTest.mp4"), 320, 180, 30, 1000000, 48000, 2, true);
        var wait = Stopwatch.StartNew();
        while (!session.Ready && !session.Finished && wait.ElapsedMilliseconds < 10000) Thread.Sleep(5);
        Check(session.Ready && session.Error == null, "Native H.264/AAC encoder initializes: " + session.Error);
        long start = Stopwatch.GetTimestamp(); session.Begin(start);
        var audio = new float[1600 * 2];
        for (int frame = 0; frame < 60; frame++)
        {
            byte[] rgba = ArrayPool<byte>.Shared.Rent(320 * 180 * 4);
            for (int y = 0; y < 180; y++) for (int x = 0; x < 320; x++)
            {
                int i = (y * 320 + x) * 4;
                // Raw bottom-up frame: bottom blue, top red, with a moving green stripe.
                rgba[i] = y >= 90 ? (byte)255 : (byte)0;
                rgba[i+1] = x >= frame * 4 && x < frame * 4 + 8 ? (byte)255 : (byte)0;
                rgba[i+2] = y < 90 ? (byte)255 : (byte)0; rgba[i+3] = 255;
            }
            Check(session.Video(rgba, 320 * 180 * 4, start + (long)(frame / 30.0 * Stopwatch.Frequency)), "Frame " + frame + " accepted");
            for (int i = 0; i < 1600; i++) audio[i*2] = audio[i*2+1] = (float)(.2 * Math.Sin(2 * Math.PI * 440 * (frame * 1600 + i) / 48000));
            session.Audio(audio, 2);
            while (Stopwatch.GetTimestamp() < start + (long)((frame + 1) / 30.0 * Stopwatch.Frequency)) Thread.Sleep(1);
        }
        session.Complete(); Check(session.Wait(15000), "Encoder finishes asynchronously");
        Check(session.Error == null && session.Frames == 60 && session.AudioSamples == 96000, "60 video frames and 2 seconds stereo audio encoded: " + session.Error);
        Check(new FileInfo(Path.Combine(output, "EncoderTest.mp4")).Length > 1000, "Non-empty MP4 produced");
        var invalid = new NativeCaptureSession(Path.Combine(output, "Invalid.mp4"), 319, 180, 30, 1000000, 48000, 0, true);
        Check(invalid.Wait(5000) && invalid.Error != null, "Invalid dimensions report a managed error");
        var empty = new NativeCaptureSession(Path.Combine(output, "Empty.mp4"), 320, 180, 30, 1000000, 48000, 0, true);
        empty.Complete(); empty.Wait(10000); Check(empty.Error != null, "Recording with no frames is not falsely reported complete");
    }
}
