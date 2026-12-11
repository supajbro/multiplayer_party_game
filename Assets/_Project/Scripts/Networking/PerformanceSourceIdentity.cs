using System;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
#endif

namespace CouchGuys.Networking
{
    [Serializable]
    public sealed class PerformanceSourceIdentity
    {
        public string revision = "unknown", project_scripts_sha256 = "unknown", origin = "not supplied";
        public string tracked_changes = "unknown";
        public const string Filename = "CouchGuysPerformanceBuild.json";
        public static PerformanceSourceIdentity Read()
        {
#if UNITY_EDITOR
            return Capture(Path.GetDirectoryName(Application.dataPath));
#else
            try
            {
                string file = Path.Combine(Application.streamingAssetsPath, Filename);
                if (File.Exists(file)) return JsonUtility.FromJson<PerformanceSourceIdentity>(File.ReadAllText(file));
            }
            catch { }
            return new PerformanceSourceIdentity();
#endif
        }
#if UNITY_EDITOR
        // Only at explicit recording start or build. No asset writes, imports, or prefab rebuilding.
        public static PerformanceSourceIdentity Capture(string root)
        {
            var identity = new PerformanceSourceIdentity { origin = "source checkout at capture/build time" };
            try
            {
                using var process = new Process { StartInfo = new ProcessStartInfo("git", "rev-parse HEAD") {
                    WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } };
                process.Start();
                if (process.WaitForExit(1500) && process.ExitCode == 0) identity.revision = process.StandardOutput.ReadToEnd().Trim();
                else if (!process.HasExited) process.Kill();
                process.StartInfo.Arguments = "diff --quiet HEAD -- Assets Packages ProjectSettings";
                process.Start();
                if (process.WaitForExit(1500)) identity.tracked_changes = process.ExitCode == 0 ? "clean tracked files; untracked files not checked" : process.ExitCode == 1 ? "modified tracked files" : "unknown";
                else if (!process.HasExited) process.Kill();
            }
            catch { }
            try
            {
                using var hash = SHA256.Create();
                string scripts = Path.Combine(root, "Assets/_Project/Scripts");
                foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    byte[] name = Encoding.UTF8.GetBytes(file.Substring(scripts.Length).Replace('\\', '/') + "\n");
                    hash.TransformBlock(name, 0, name.Length, name, 0);
                    byte[] bytes = File.ReadAllBytes(file); hash.TransformBlock(bytes, 0, bytes.Length, bytes, 0);
                }
                hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                identity.project_scripts_sha256 = BitConverter.ToString(hash.Hash).Replace("-", "").ToLowerInvariant();
            }
            catch { }
            return identity;
        }
#endif
    }
}
