using CouchGuys.ProceduralGeneration;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CouchGuys.EditorTools
{
    /// <summary>
    /// Generated editor previews are replaced at runtime. Exclude them from the build's
    /// scene copy so every peer loads only the authored scene and builds one world.
    /// The saved scene and its Inspector configuration remain untouched.
    /// </summary>
    public sealed class GameplayLoadingBuildProcessor : IProcessSceneWithReport
    {
        // Strip before networking processors assign IDs to the remaining scene objects.
        public int callbackOrder => -10000;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // IProcessSceneWithReport also runs when entering Play mode. Only change
            // the temporary scene copy created by the player build pipeline.
            if (!BuildPipeline.isBuildingPlayer) return;
            int removed = StripGeneratedPreviews(scene);
            if (removed > 0)
                Debug.Log($"Excluded {removed} generated neighbourhood preview(s) from build scene '{scene.name}'.");
        }

        public static int StripGeneratedPreviews(Scene scene)
        {
            int removed = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (NeighbourhoodGenerator generator in root.GetComponentsInChildren<NeighbourhoodGenerator>(true))
            {
                if (generator == null) continue;
                if (generator.GetComponent<CouchGuys.UI.MainMenuEnvironment>() != null) continue;
                var settings = new SerializedObject(generator);
                if (!settings.FindProperty("m_generateOnStart").boolValue &&
                    generator.GetComponent<NeighbourhoodSeedSynchroniser>() == null) continue;

                foreach (GeneratedNeighbourhoodRoot preview in generator.GetComponentsInChildren<GeneratedNeighbourhoodRoot>(true))
                {
                    if (preview == null || preview.transform.parent != generator.transform) continue;
                    Object.DestroyImmediate(preview.gameObject);
                    removed++;
                }

                // A preview navigation mesh is also replaced by the runtime bake.
                var surface = settings.FindProperty("m_navMeshSurface").objectReferenceValue as NavMeshSurface;
                if (surface != null && surface.gameObject.scene == scene &&
                    (generator.SelectedRegion == null || generator.SelectedRegion.BuildNavMesh))
                {
                    surface.RemoveData();
                    surface.navMeshData = null;
                }
            }
            return removed;
        }
    }
}
