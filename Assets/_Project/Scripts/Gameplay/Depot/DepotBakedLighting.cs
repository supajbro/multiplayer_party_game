using System;
using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.Gameplay.Depot
{
    /// <summary>Applies saved lightmap state when the authored depot spawns into a generated map.</summary>
    [DisallowMultipleComponent]
    public sealed class DepotBakedLighting : MonoBehaviour
    {
        [Serializable]
        public struct Surface
        {
            public Renderer Renderer;
            [Min(0)] public int TextureIndex;
            public Vector4 ScaleOffset;
        }

        [SerializeField, Tooltip("Precomputed non-directional lighting. Texture references survive procedural instantiation.")]
        private Texture2D[] m_lightmaps = Array.Empty<Texture2D>();
        [SerializeField, Tooltip("Saved renderer references and UV atlas rectangles; no hierarchy is created at runtime.")]
        private Surface[] m_surfaces = Array.Empty<Surface>();

        public int SurfaceCount => m_surfaces.Length;
        public int TextureCount => m_lightmaps.Length;

        private void OnEnable() => Apply();

        public void Apply()
        {
            if (m_lightmaps.Length == 0) return;
            var maps = new List<LightmapData>(LightmapSettings.lightmaps ?? Array.Empty<LightmapData>());
            var indices = new int[m_lightmaps.Length];
            for (int i = 0; i < m_lightmaps.Length; i++)
            {
                indices[i] = -1;
                if (m_lightmaps[i] == null) continue;
                for (int j = 0; j < maps.Count; j++)
                    if (maps[j].lightmapColor == m_lightmaps[i]) { indices[i] = j; break; }
                if (indices[i] >= 0) continue;
                indices[i] = maps.Count;
                maps.Add(new LightmapData { lightmapColor = m_lightmaps[i] });
            }
            // Do not change the lighting mode of an already lightmapped scene.
            if (LightmapSettings.lightmaps == null || LightmapSettings.lightmaps.Length == 0)
                LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
            LightmapSettings.lightmaps = maps.ToArray();
            foreach (var surface in m_surfaces)
            {
                if (surface.Renderer == null || surface.TextureIndex < 0 ||
                    surface.TextureIndex >= indices.Length || indices[surface.TextureIndex] < 0) continue;
                surface.Renderer.lightmapIndex = indices[surface.TextureIndex];
                surface.Renderer.lightmapScaleOffset = surface.ScaleOffset;
            }
        }
    }
}
