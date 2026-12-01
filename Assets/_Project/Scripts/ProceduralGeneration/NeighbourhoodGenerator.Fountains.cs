using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        // The scaled fountain is about 16 m across, centred on its ground-level pivot.
        private const float FountainPadHalfWidth = 9.75f;
        private const float FountainBlendWidth = 8.5f;
        private const float FountainApproachHalfWidth = 1.2f;
        private const float FountainMaximumCutOrFill = 1.8f;
        private const float FountainMaximumSlope = 0.32f;
        private const int MinimumFountainCount = 4;
        private const int MaximumFountainCount = 6;
        private const int MinimumFountainBlockSpacing = 3;
        private readonly List<FountainSite> m_fountainSites = new List<FountainSite>(MaximumFountainCount);
        private int m_fountainTargetCount;

        private readonly struct FountainSite
        {
            public readonly Vector3 Position;
            public readonly Vector3 Roadward;
            public readonly OrientedFootprint Pad;
            public readonly OrientedFootprint Approach;
            public readonly OrientedFootprint Block;
            public readonly List<GridCoordinate> BlockCells;
            public readonly Vector2Int BlockCoordinate;

            public FountainSite(Vector3 position, Vector3 roadward, OrientedFootprint pad,
                OrientedFootprint approach, OrientedFootprint block, List<GridCoordinate> blockCells,
                Vector2Int blockCoordinate)
            {
                Position = position;
                Roadward = roadward;
                Pad = pad;
                Approach = approach;
                Block = block;
                BlockCells = blockCells;
                BlockCoordinate = blockCoordinate;
            }
        }

        private void GenerateParkFountains(int seed)
        {
            GameObject prefab = m_environmentSettings.Prefabs.Fountain;
            if (CurrentRegionId != "suburbs" || prefab == null) return;

            var random = new System.Random(DeriveSeed(seed, 0x18C35B07));
            m_fountainTargetCount = random.Next(MinimumFountainCount, MaximumFountainCount + 1);
            var sites = new List<FountainSite>();
            for (int y = 0; y < m_gridHeight; y++)
            {
                for (int x = 0; x < m_gridWidth; x++)
                {
                    int minX = m_minimumLocalX + x * (m_blockWidth + 1) + 1;
                    int minY = y * (m_blockHeight + 1) + 1;
                    int maxX = minX + m_blockWidth - 1;
                    int maxY = minY + m_blockHeight - 1;
                    var blockCells = new List<GridCoordinate>(m_blockWidth * m_blockHeight);
                    for (int cellY = minY; cellY <= maxY; cellY++)
                        for (int cellX = minX; cellX <= maxX; cellX++)
                            blockCells.Add(LocalToGrid(cellX, cellY));
                    if (!CanPlaceProperty(blockCells, minX, maxX, minY, maxY)) continue;

                    Vector3 centre = LocalCoordinatesToWorld((minX + maxX) * .5f, (minY + maxY) * .5f, 0f);
                    Vector3 forward = DirectionVector(m_startDirection);
                    Vector3 right = DirectionVector(TurnRight(m_startDirection));
                    var block = new OrientedFootprint(new Vector2(centre.x, centre.z),
                        new Vector2(right.x, right.z), new Vector2(forward.x, forward.z),
                        new Vector2(m_blockWidth, m_blockHeight) * (m_roadTileSize * .5f));
                    float padReach = FountainPadHalfWidth + FountainBlendWidth;
                    var pad = new OrientedFootprint(block.Centre, Vector2.right, Vector2.up, Vector2.one * padReach);
                    if (!IsPointInsideFootprint(pad.Centre, block, -padReach) ||
                        !CanPlaceEnvironmentFootprint(block) || !CanPlaceRenderedFootprint(pad) ||
                        !TrySampleFountainPad(centre, out float height)) continue;

                    FountainSite chosen = default;
                    float closestRoad = float.PositiveInfinity;
                    foreach (PropertyCandidate frontage in CreatePropertyCandidates(minX, maxX, minY, maxY))
                    {
                        Vector3 road = GridToWorld(frontage.Road);
                        float distance = HorizontalSqrDistance(centre, road);
                        if (distance >= closestRoad || IsTunnelApproachRoad(frontage.Road)) continue;
                        Vector3 roadward = DirectionVector(frontage.PropertyToRoad);
                        Vector3 sidewalk = road - roadward * (m_roadTileSize * .5f + m_sidewalkWidth);
                        if (!TryFindFountainApproach(centre, height, sidewalk, out OrientedFootprint approach)) continue;
                        Vector3 position = centre;
                        position.y = m_gridOrigin.y + height;
                        chosen = new FountainSite(position, roadward, pad, approach, block, blockCells,
                            new Vector2Int(x, y));
                        closestRoad = distance;
                    }
                    if (!float.IsPositiveInfinity(closestRoad)) sites.Add(chosen);
                }
            }

            // Search before instantiating: a greedy first choice can prevent a valid 4-6 site layout.
            // Shuffling keeps selection varied and deterministic for the generation seed.
            Shuffle(sites, random);
            float minimumSpacing = Mathf.Max(m_environmentSettings.Landmarks.MinimumSpacing,
                2f * (FountainPadHalfWidth + FountainBlendWidth));
            float minimumSqrSpacing = minimumSpacing * minimumSpacing;
            var selectedSites = new List<FountainSite>(m_fountainTargetCount);
            while (!TrySelectFountainSites(sites, selectedSites, m_fountainTargetCount, minimumSqrSpacing) &&
                   m_fountainTargetCount > MinimumFountainCount)
                m_fountainTargetCount--;

            // If even four sites cannot fit, existing layout validation requests a repair seed.
            foreach (FountainSite selected in selectedSites)
            {
                var instance = Instantiate(prefab, selected.Position,
                    Quaternion.LookRotation(selected.Roadward, Vector3.up), m_landmarksRoot);
                instance.name = $"Park_Fountain_{m_fountainSites.Count:00}";
                if (instance.TryGetComponent(out ParkFountain fountain))
                    fountain.SetGenerationSeed(seed);
                m_fountainSites.Add(selected);
                foreach (GridCoordinate cell in selected.BlockCells)
                    m_propertyCells.Add(cell);
                GeneratedLandmarkCount++;
            }
        }

        private static bool TrySelectFountainSites(List<FountainSite> candidates, List<FountainSite> selected,
            int targetCount, float minimumSqrSpacing)
        {
            if (selected.Count == targetCount) return true;
            int needed = targetCount - selected.Count;
            for (int i = 0; i <= candidates.Count - needed; i++)
            {
                FountainSite site = candidates[i];
                var remaining = new List<FountainSite>();
                for (int j = i + 1; j < candidates.Count; j++)
                {
                    FountainSite other = candidates[j];
                    // Block coordinates include the intervening street, independently of tile size or map rotation.
                    if ((site.BlockCoordinate - other.BlockCoordinate).sqrMagnitude <
                            MinimumFountainBlockSpacing * MinimumFountainBlockSpacing ||
                        HorizontalSqrDistance(site.Position, other.Position) < minimumSqrSpacing ||
                        FootprintsOverlap(site.Pad, other.Pad, 0f) ||
                        FootprintsOverlap(site.Approach, other.Pad, 0f) ||
                        FootprintsOverlap(site.Pad, other.Approach, 0f) ||
                        FootprintsOverlap(site.Approach, other.Approach, 0f)) continue;
                    remaining.Add(other);
                }
                selected.Add(site);
                if (TrySelectFountainSites(remaining, selected, targetCount, minimumSqrSpacing)) return true;
                selected.RemoveAt(selected.Count - 1);
            }
            return false;
        }

        private bool TrySampleFountainPad(Vector3 centre, out float height)
        {
            float minimum = float.PositiveInfinity;
            float maximum = float.NegativeInfinity;
            float sum = 0f;
            for (int z = -2; z <= 2; z++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    Vector3 point = centre + new Vector3(x, 0f, z) * (FountainPadHalfWidth * .5f);
                    float sample = SampleFountainGround(point);
                    minimum = Mathf.Min(minimum, sample);
                    maximum = Mathf.Max(maximum, sample);
                    sum += sample;
                }
            }
            height = sum / 25f;
            if (height - minimum > FountainMaximumCutOrFill || maximum - height > FountainMaximumCutOrFill)
                return false;

            // Check the grade where the level pad ties into the surrounding block.
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI / 8f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float squareEdge = FountainPadHalfWidth / Mathf.Max(Mathf.Abs(radial.x), Mathf.Abs(radial.z));
                Vector3 point = centre + radial * (squareEdge + FountainBlendWidth * .75f);
                if (Mathf.Abs(SampleFountainGround(point) - height) > 2.4f) return false;
            }
            return true;
        }

        private bool TryFindFountainApproach(Vector3 centre, float height, Vector3 sidewalk,
            out OrientedFootprint approach)
        {
            Vector3 outward = Vector3.ProjectOnPlane(sidewalk - centre, Vector3.up);
            float length = outward.magnitude;
            Vector3 direction = outward / length;
            Vector3 across = Vector3.Cross(Vector3.up, direction);
            Vector3 midpoint = (centre + sidewalk) * .5f;
            approach = new OrientedFootprint(new Vector2(midpoint.x, midpoint.z),
                new Vector2(across.x, across.z), new Vector2(direction.x, direction.z),
                new Vector2(FountainApproachHalfWidth, length * .5f));
            if (!CanPlaceEnvironmentFootprint(approach)) return false;

            int segments = Mathf.CeilToInt(length);
            float step = length / segments;
            for (int track = -1; track <= 1; track++)
            {
                Vector3 start = sidewalk + across * (track * FountainApproachHalfWidth);
                float previous = SampleFountainGround(start);
                for (int i = 1; i <= segments; i++)
                {
                    Vector3 point = start - direction * (step * i);
                    float rawHeight = SampleFountainGround(point);
                    float blended = BlendFountainPad(rawHeight, point, centre, height);
                    if (Mathf.Abs(blended - previous) > FountainMaximumSlope * step) return false;
                    previous = blended;
                }
            }

            return true;
        }

        private float SampleFountainGround(Vector3 point)
        {
            Vector3 local = WorldToMapLocal(point);
            return SampleContinuousTerrainHeight(local.x / m_roadTileSize, local.z / m_roadTileSize, point);
        }

        private float BlendFountainPads(float height, Vector3 point)
        {
            foreach (FountainSite site in m_fountainSites)
                height = BlendFountainPad(height, point, site.Position, site.Position.y - m_gridOrigin.y);
            return height;
        }

        private static float BlendFountainPad(float height, Vector3 point, Vector3 centre, float target)
        {
            float x = Mathf.Max(0f, Mathf.Abs(point.x - centre.x) - FountainPadHalfWidth);
            float z = Mathf.Max(0f, Mathf.Abs(point.z - centre.z) - FountainPadHalfWidth);
            float distanceSquared = x * x + z * z;
            if (distanceSquared >= FountainBlendWidth * FountainBlendWidth) return height;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(distanceSquared) / FountainBlendWidth);
            return Mathf.Lerp(target, height, blend);
        }

        private void AddFountainTerrainBoundaries(List<float> coordinates, float min, float max, bool xAxis)
        {
            foreach (FountainSite site in m_fountainSites)
            {
                Vector3 local = WorldToMapLocal(site.Position);
                float centre = xAxis ? local.x : local.z;
                // Put vertices exactly on the level seating area and subdivide the grade transition.
                for (int side = -1; side <= 1; side += 2)
                    for (int step = 0; step <= 2; step++)
                        AddAxisBoundary(coordinates, (centre + side * (FountainPadHalfWidth + step *
                            FountainBlendWidth * .5f)) / m_roadTileSize, min, max);
            }
        }

        private bool IsInsideFountainBlock(Vector2 point, float clearance)
        {
            foreach (FountainSite site in m_fountainSites)
                if (IsPointInsideFootprint(point, site.Block, clearance))
                    return true;
            return false;
        }

        private bool OverlapsFountainBlock(OrientedFootprint footprint)
        {
            foreach (FountainSite site in m_fountainSites)
                if (FootprintsOverlap(footprint, site.Block, 0f))
                    return true;
            return false;
        }
    }
}
