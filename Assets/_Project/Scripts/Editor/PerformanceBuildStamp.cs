using System.IO;
using CouchGuys.Networking;
using UnityEditor.Build;
using UnityEngine;

namespace CouchGuys.Editor
{
    // Adds metadata to build output without editing source assets or saved prefabs.
    public sealed class PerformanceBuildStamp : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
        {
            string directory = Path.GetFullPath("Temp/PerformanceBuildStamp");
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, PerformanceSourceIdentity.Filename);
            File.WriteAllText(file, JsonUtility.ToJson(PerformanceSourceIdentity.Capture(Path.GetDirectoryName(Application.dataPath)), true));
            buildPlayerContext.AddAdditionalPathToStreamingAssets(file, PerformanceSourceIdentity.Filename);
        }
    }
}
