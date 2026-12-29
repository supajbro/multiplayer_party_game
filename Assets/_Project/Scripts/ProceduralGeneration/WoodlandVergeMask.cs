using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    // The same field drives terrain colour, grass, shrubs, and rocks.
    public sealed class WoodlandVergeMask
    {
        private readonly Matrix4x4 m_worldToMap;
        private readonly Rect m_playable;
        private readonly float m_inner, m_outer, m_feather, m_irregularity, m_seed;
        private readonly bool m_summit;
        private readonly float m_rearLimit;
        public Rect LocalScatterBounds { get; }
        public WoodlandVergeMask(Matrix4x4 worldToMap, Rect playable, NeighbourhoodBorderSettings border,
            WoodlandVergeSettings settings, float clearWidth, bool summit, float summitZ, int seed)
        {
            m_worldToMap = worldToMap;
            m_playable = playable;
            m_outer = Mathf.Max(clearWidth + border.BorderWidth, border.HillDepth);
            m_inner = m_outer - border.BorderWidth - settings.InwardBlend;
            m_outer += settings.OutwardBlend;
            m_feather = settings.EdgeFeather;
            m_irregularity = settings.EdgeIrregularity;
            m_seed = (seed & 65535) * 0.037f;
            m_summit = summit;
            m_rearLimit = summit ? summitZ + m_outer : playable.yMax + m_outer;
            LocalScatterBounds = Rect.MinMaxRect(playable.xMin - m_outer - m_irregularity,
                playable.yMin - m_outer - m_irregularity,
                playable.xMax + m_outer + m_irregularity, m_rearLimit + m_irregularity);
        }
        public float Sample(Vector3 world) => Sample(world, out _, out _);

        // Only the approach to the trees gets meadow grass. A low woodland density
        // on the far side of the trees must not start a second meadow.
        public float Sample(Vector3 world, out float dryness, out float meadowCoverage)
        {
            Vector3 local = m_worldToMap.MultiplyPoint3x4(world);
            float noise = (Mathf.PerlinNoise(local.x * 0.055f + m_seed, local.z * 0.055f) - 0.5f) * 2f;
            float side = Mathf.Max(m_playable.xMin - local.x, local.x - m_playable.xMax);
            float front = m_playable.yMin - local.z;
            float d = Mathf.Max(side, front);
            float band = Band(d, noise);
            float end = Smooth(m_rearLimit + m_irregularity, m_rearLimit - m_feather, local.z);
            if (m_summit)
            {
                float rear = Smooth(m_playable.yMax + 20f, m_playable.yMax + 42f, local.z);
                float horizontal = Smooth(m_outer + m_irregularity, m_outer - m_feather, side);
                band = Mathf.Max(band, rear * horizontal * (0.65f + noise * 0.22f));
            }
            else band = Mathf.Max(band, Band(local.z - m_playable.yMax, noise));
            float rearDistance = local.z - m_playable.yMax;
            float rearStart = m_summit ? 20f : m_inner;
            float edge = d - m_inner - noise * m_irregularity;
            float rearEdge = rearDistance - rearStart - noise * m_irregularity;
            dryness = Mathf.Max(Smooth(-Mathf.Clamp(m_inner * .9f, 1f, 44f), m_feather, edge),
                Smooth(-Mathf.Clamp(rearStart * .9f, 1f, 44f), m_feather, rearEdge));
            meadowCoverage = 1f - Mathf.Max(Smooth(-m_feather, m_feather * 1.5f, edge),
                Smooth(-m_feather, m_feather * (m_summit ? 3f : 1.5f), rearEdge));
            return Mathf.Clamp01(band * end);
        }
        private float Band(float distance, float noise)
        {
            float inner = m_inner + noise * m_irregularity;
            float outer = m_outer + noise * m_irregularity;
            return Smooth(inner, inner + m_feather, distance) * Smooth(outer, outer - m_feather, distance);
        }
        public bool IsRearWoodland(Vector3 world)
        {
            Vector3 local = m_worldToMap.MultiplyPoint3x4(world);
            return m_summit && local.z > m_playable.yMax + 20f;
        }
        private static float Smooth(float a, float b, float x)
            => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / (b - a)));
    }
}
