using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        internal readonly List<PicketFencePanel> FencePanels = new();

        private readonly List<OrientedFootprint> m_mownYards = new();

        private void CreateYardFences()
        {
            m_mownYards.Clear();
            if (m_selectedRegion == null || m_selectedRegion.FencePanel == null) return;
            var prefab = m_selectedRegion.FencePanel;
            float width = Mathf.Max(1f, prefab.Width);
            var sync = GetComponent<NeighbourhoodSeedSynchroniser>();
            var reserved = new List<OrientedFootprint>();
            for (int i = 0; i < m_generatedProperties.Count; i++)
            {
                var house = m_generatedProperties[i];
                if (!house.TryGetComponent(out HouseExteriorModuleSet modules) || !modules.IsConfigured) continue;
                var bounds = m_placedHouseFootprints[i];
                Vector3 centre = new(bounds.Centre.x, 0, bounds.Centre.y);
                Vector3 front = house.FrontageDirection.normalized;
                Vector3 right = Vector3.Cross(Vector3.up, front);
                float half = bounds.HalfSize.x + m_selectedRegion.YardMargin;
                float back = -bounds.HalfSize.y - m_selectedRegion.YardMargin;
                float edge = Vector3.Dot(GridToWorld(house.RoadCoordinate) - centre, front)
                    - Mathf.Min(m_terrainSettings.RoadHalfWidth, m_roadTileSize * .5f) - m_sidewalkWidth - .55f;
                edge = Mathf.Min(edge, bounds.HalfSize.y + m_selectedRegion.FrontYardDepth);
                if (edge < bounds.HalfSize.y + .25f) continue;

                // Keep the entire plot maintained, including gate openings and broken panels.
                Vector3 yard = centre + front * ((edge + back) * .5f);
                m_mownYards.Add(new OrientedFootprint(new Vector2(yard.x, yard.z),
                    new Vector2(right.x, right.z), new Vector2(front.x, front.z),
                    new Vector2(half, (edge - back) * .5f)));

                Vector3 origin = centre + front * edge;
                float path = Vector3.Dot(modules.FootpathAnchor.position - origin, right);
                float gate = m_selectedRegion.GateWidth * .5f;
                float drive = Vector3.Dot(house.DrivewayStart - origin, right);
                float garage = Vector3.Dot(modules.DrivewayAnchor.position - origin, right);
                float clearance = house.ReservedDrivewayWidth * .5f + house.DrivewayClearance + .3f;
                float left = Mathf.Min(garage, drive) - clearance;
                float end = Mathf.Max(garage, drive) + clearance;
                // Subtract both entrances, including overlapping or reversed layouts.
                FrontRun(-half, Mathf.Min(left, path - gate));
                if (end < path - gate) FrontRun(end, path - gate);
                if (path + gate < left) FrontRun(path + gate, left);
                FrontRun(Mathf.Max(end, path + gate), half);
                Run(origin - right * half, -front, edge - back);
                Run(origin + right * half, -front, edge - back);
                Run(centre + front * back - right * half, right, half * 2f);
                m_environmentFootprints.AddRange(reserved);
                reserved.Clear();

                void FrontRun(float start, float stop)
                {
                    start = Mathf.Max(-half, start);
                    Run(origin + right * start, right, Mathf.Min(half, stop) - start);
                }

                void Run(Vector3 start, Vector3 axis, float length)
                {
                    if (length < width * .48f) return;
                    int count = Mathf.Max(1, Mathf.RoundToInt(length / width));
                    float step = length / count;
                    Vector3 a = start;
                    a.y = SampleGeneratedTerrainHeight(a);
                    for (int j = 0; j < count; j++)
                    {
                        Vector3 b = start + axis * (step * (j + 1));
                        b.y = SampleGeneratedTerrainHeight(b);
                        Vector3 mid = (a + b) * .5f;
                        Vector3 span = b - a;
                        a = b;
                        Vector2 along = new(axis.x, axis.z);
                        var footprint = new OrientedFootprint(new Vector2(mid.x, mid.z), along,
                            new Vector2(-along.y, along.x), new Vector2(step * .5f, .13f));
                        if (!CanPlaceEnvironmentFootprint(footprint) || OverlapsFountainBlock(footprint) ||
                            OverlapsCatapultBlock(footprint) || Mathf.Abs(span.y) > step * .65f) continue;
                        GridCoordinate cell = WorldToGrid(mid);
                        bool onRoad = false;
                        for (int x = -1; x <= 1; x++)
                        for (int z = -1; z <= 1; z++)
                        {
                            var road = cell + new GridCoordinate(x, z);
                            if (m_roadCells.Contains(road) && FootprintsOverlap(footprint,
                                CreateCellFootprint(road, m_terrainSettings.RoadHalfWidth + m_sidewalkWidth - m_roadTileSize * .5f), 0))
                                onRoad = true;
                        }
                        if (onRoad) continue;
                        Quaternion pose = Quaternion.LookRotation(Vector3.Cross(axis, Vector3.up), Vector3.up)
                            * Quaternion.AngleAxis(Mathf.Atan2(span.y, step) * Mathf.Rad2Deg, Vector3.forward);
                        var panel = Instantiate(prefab, mid, pose, m_residentialDecorationsRoot);
                        panel.transform.localScale = new Vector3(span.magnitude / width, 1, 1);
                        panel.Bind(sync, FencePanels.Count);
                        FencePanels.Add(panel);
                        reserved.Add(footprint);
                    }
                }
            }
        }
    }
}
