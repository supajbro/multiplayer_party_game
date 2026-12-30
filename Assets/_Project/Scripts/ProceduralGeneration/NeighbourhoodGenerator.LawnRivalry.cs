using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        // Pick one pair before scattering garden props. Keep both displays or neither.
        private void CreateLawnRivalry()
        {
            if (CurrentRegionId != "suburbs" || m_selectedRegion == null || GeneratedTerrain == null) return;
            float best = float.PositiveInfinity;
            int winner = -1, rival = -1;
            OrientedFootprint cup = default, crate = default;
            Vector3 a = default, b = default;
            for (int i = 0; i < m_generatedProperties.Count; i++)
            for (int j = 0; j < m_generatedProperties.Count; j++)
            {
                if (i == j) continue;
                var first = m_placedHouseFootprints[i];
                var second = m_placedHouseFootprints[j];
                // Side-by-side lots or opposite frontages sharing a stretch of road.
                float alignment = Vector2.Dot(first.Forward, second.Forward);
                if (Mathf.Abs(alignment) < .99f) continue;
                var roadDelta = GridToWorld(m_generatedProperties[j].RoadCoordinate)
                              - GridToWorld(m_generatedProperties[i].RoadCoordinate);
                if (Mathf.Abs(Vector3.Dot(roadDelta, m_generatedProperties[i].FrontageDirection)) > .5f) continue;
                var delta = second.Centre - first.Centre;
                float along = Vector2.Dot(delta, first.Right);
                if (alignment < 0 && Vector2.Dot(delta, first.Forward) <= 0) continue;
                // The current Suburbs grid has one home per block.
                float block = m_roadTileSize * (Mathf.Max(m_blockWidth, m_blockHeight) + 1);
                if (Mathf.Abs(along) > (alignment < 0 ? m_roadTileSize : block + 1f)) continue;
                float side = Mathf.Sign(along);
                if (!TryLawnDisplay(i, side, .85f, out var left, out var p) ||
                    !TryLawnDisplay(j, alignment < 0 ? side : -side, 2.04f, out var right, out var q) ||
                    FootprintsOverlap(left, right, .5f)) continue;
                float distance = (p - q).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                winner = i;
                rival = j;
                cup = left;
                crate = right;
                a = p;
                b = q;
            }
            if (winner < 0) return;
            var champion = Resources.Load<GameObject>("LawnRivalry/Champion");
            var challenger = Resources.Load<GameObject>("LawnRivalry/Challenger");
            if (!champion || !challenger) return;
            var facing = Quaternion.LookRotation(m_generatedProperties[winner].FrontageDirection);
            Instantiate(champion, a, facing, m_residentialDecorationsRoot);
            Instantiate(challenger, b, Quaternion.LookRotation(m_generatedProperties[rival].FrontageDirection), m_residentialDecorationsRoot);
            m_environmentFootprints.Add(cup);
            m_environmentFootprints.Add(crate);

            // The generated terrain owns this material, so the stripes reset with the map.
            var lawn = GeneratedTerrain.GetComponent<MeshRenderer>().sharedMaterial;
            if (!lawn || !lawn.HasProperty("_ChampionYard")) return;
            var h = m_placedHouseFootprints[winner];
            lawn.SetVector("_ChampionYard", new Vector4(h.Centre.x, h.Centre.y,
                h.HalfSize.x + m_selectedRegion.YardMargin, LawnFrontEdge(winner)));
            lawn.SetVector("_ChampionFacing", new Vector4(h.Forward.x, h.Forward.y, h.HalfSize.y, 0));
        }

        private float LawnFrontEdge(int index)
        {
            var h = m_placedHouseFootprints[index];
            var house = m_generatedProperties[index];
            var centre = new Vector3(h.Centre.x, 0, h.Centre.y);
            float edge = Vector3.Dot(GridToWorld(house.RoadCoordinate) - centre, house.FrontageDirection.normalized)
                - Mathf.Min(m_terrainSettings.RoadHalfWidth, m_roadTileSize * .5f) - m_sidewalkWidth - .55f;
            return Mathf.Min(edge, h.HalfSize.y + m_selectedRegion.FrontYardDepth);
        }

        private bool TryLawnDisplay(int index, float side, float radius, out OrientedFootprint site, out Vector3 point)
        {
            site = default;
            point = default;
            var house = m_generatedProperties[index];
            if (house.GetComponent<GeneratedLot>()?.LotType != LotType.Residential ||
                !house.TryGetComponent(out HouseExteriorModuleSet modules) || !modules.IsConfigured) return false;
            var h = m_placedHouseFootprints[index];
            var path = modules.FootpathAnchor.position;
            float gate = Vector2.Dot(new Vector2(path.x, path.z) - h.Centre, h.Right);
            float limit = h.HalfSize.x + m_selectedRegion.YardMargin - radius - .55f;
            float edge = LawnFrontEdge(index);
            for (float z = edge - 1.45f; z >= h.HalfSize.y + 1.15f; z -= .55f)
            for (float x = limit; x >= -limit; x -= .5f)
            {
                if (Mathf.Abs(x * side - gate) < radius + m_selectedRegion.GateWidth * .5f) continue;
                var pos = h.Centre + h.Right * (x * side) + h.Forward * z;
                site = new OrientedFootprint(pos, h.Right, h.Forward, new Vector2(radius, .84f));
                if (!CanPlaceEnvironmentFootprint(site) || OverlapsFountainBlock(site) || OverlapsCatapultBlock(site)) continue;
                point = new Vector3(pos.x, 0, pos.y);
                if (!TrySampleGeneratedTerrain(point, out var hit)) continue;
                point.y = hit.point.y;
                bool level = true;
                for (int k = 0; k < 4; k++)
                {
                    var d = h.Right * ((k % 2 == 0 ? 1 : -1) * radius) + h.Forward * (k < 2 ? .7f : -.7f);
                    if (!TrySampleGeneratedTerrain(point + new Vector3(d.x, 0, d.y), out var ground) ||
                        Mathf.Abs(ground.point.y - point.y) > .1f) { level = false; break; }
                }
                if (level) return true;
            }
            return false;
        }
    }
}

