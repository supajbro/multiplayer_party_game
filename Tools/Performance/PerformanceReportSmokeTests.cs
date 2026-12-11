using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using CouchGuys.Networking;

// Standalone .NET harness: links the actual writer and timing accumulator, no Unity/license required.
public static class PerformanceReportSmokeTests
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS: " + message); }
    public static void Main(string[] args)
    {
        string root = Path.Combine(Path.GetFullPath(args[0]), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        PerformanceWorkload.Active = true; PerformanceWorkload.Reset();
        using (PerformanceWorkload.Measure(PerformanceWorkload.SystemId.TeammateAI, 100)) { }
        using (PerformanceWorkload.Measure(PerformanceWorkload.SystemId.DeliveryPhysics, 101)) { }
        using (PerformanceWorkload.Measure(PerformanceWorkload.SystemId.DeliveryPhysics, 101)) { }
        Check(PerformanceWorkload.Take(100).aiCalls == 1, "Current fixed-step timing does not overwrite preceding Update frame");
        Check(PerformanceWorkload.Take(101).deliveryPhysicsCalls == 2, "Multiple fixed steps accumulate in the correct frame");
        PerformanceWorkload.Active = false;
        using (PerformanceWorkload.Measure(PerformanceWorkload.SystemId.TeammateAI, 102)) { }
        Check(PerformanceWorkload.Take(102).aiCalls == 0, "Disabled instrumentation records nothing");

        var writer = new PerformanceReportWriter(Path.Combine(root, "normal"), "{\"schema_version\":1}", 50, 1024 * 1024);
        var frames = new PerformanceReportWriter.Frame[100];
        for (int i = 0; i < frames.Length; i++) frames[i] = new PerformanceReportWriter.Frame {
            frame = i + 1000, observedFrame = i + 1001, seconds = (i + 1) / 10.0, frameMs = i + 1,
            mainMs = -1, renderMs = -1, gpuMs = -1, gpuTimestamp = -1, gcBytes = -1, usedBytes = -1, managedBytes = -1,
            drawCalls = -1, batches = -1, triangles = -1, focused = true, timeScale = 1,
            systems = new PerformanceWorkload.Totals { aiMs = i / 10.0, aiCalls = 2 } };
        Check(writer.Submit(frames, frames.Length), "Frame batch accepted");
        writer.Event("{\"type\":\"player_annotation\",\"message\":\"Unicode: café \\n line\",\"elapsed_s\":1.25}");
        writer.Complete("Test complete"); Check(writer.Wait(10000), "Background export completes");
        Check(writer.Error == null && File.Exists(writer.ZipPath), "ZIP created without errors");
        string summary = File.ReadAllText(Path.Combine(writer.DirectoryPath, "summary.txt"));
        Check(summary.Contains("p50=50, p95=95, p99=99, worst=100"), "Known frame-time percentiles are correct");
        Check(summary.Contains("ms: 51"), "Hitch threshold is inclusive");
        string[] csv = File.ReadAllLines(Path.Combine(writer.DirectoryPath, "frames.csv"));
        Check(csv.Length == 101 && csv[1].Split(',')[6] == "", "Every frame retained; unavailable GPU is blank");
        Check(csv[1].Split(',')[2] == "0.1", "CSV decimal separator independent of German locale");
        using (ZipArchive zip = ZipFile.OpenRead(writer.ZipPath))
            Check(new[] { "READ_ME_FIRST.txt", "session.json", "summary.txt", "frames.csv", "systems.csv", "samples.csv", "hitches.csv", "events.jsonl" }.All(name => zip.GetEntry(name) != null), "ZIP contains all eight readable files");
        foreach (string line in File.ReadLines(Path.Combine(writer.DirectoryPath, "events.jsonl"))) using (JsonDocument.Parse(line)) { }
        Check(true, "Event JSONL parses including escaped newline and Unicode");

        var limited = new PerformanceReportWriter(Path.Combine(root, "limited"), "{}", 50, 1);
        limited.Submit(frames, frames.Length); limited.Complete("Limit test"); limited.Wait(10000);
        Check(limited.LimitReached && limited.Error == null, "Output limit is reported and still produces readable report");
        var failed = new PerformanceReportWriter(Path.Combine(root, "failed"), "{}", 50, 100000);
        // Existing ZIP forces export failure while preserving original report files.
        File.WriteAllText(failed.ZipPath, "existing");
        failed.Submit(frames, 1); failed.Complete("Failure test"); failed.Wait(10000);
        Check(failed.Error != null && File.Exists(Path.Combine(failed.DirectoryPath, "INCOMPLETE.txt")) && File.Exists(Path.Combine(failed.DirectoryPath, "frames.csv")), "Export failure preserves partial data and reports failure");
        var saturated = new PerformanceReportWriter(Path.Combine(root, "saturated"), "{}", 50, 100000000);
        for (int i = 0; i < 2000; i++) saturated.Submit(frames, frames.Length);
        saturated.Complete("Queue saturation test"); saturated.Wait(30000);
        Check(saturated.DroppedFrames > 0 && saturated.Error == null, "Bounded queue reports dropped frames instead of blocking gameplay");
        var empty = new PerformanceReportWriter(Path.Combine(root, "empty"), "{}", 50, 100000);
        empty.Complete("Immediate stop"); empty.Wait(10000);
        Check(empty.Error == null && File.Exists(empty.ZipPath), "Immediate stop exports a valid empty session");
    }
}
