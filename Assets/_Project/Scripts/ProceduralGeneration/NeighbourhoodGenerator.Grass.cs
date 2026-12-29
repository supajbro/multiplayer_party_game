using System;
using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        private const float GrassChunkSize = 24f;
        private const float TuftBaseLift = 0.008f;

        private Material CreateLawnMaterial()
        {
            if (m_grassSettings == null) return null;
            Shader shader = Shader.Find("Couch Guys/Suburbs Mowed Lawn");
            if (shader == null) return null;
            var material = new Material(shader) { name = "Generated Mowed Lawn" };
            material.SetColor("_BaseColor", m_grassSettings.BaseGrassColour);
            material.SetColor("_LightStripeColor", m_grassSettings.LightStripeColour);
            material.SetColor("_DarkStripeColor", m_grassSettings.DarkStripeColour);
            material.SetFloat("_StripeWidth", m_grassSettings.StripeWidth);
            material.SetFloat("_StripeContrast", m_grassSettings.StripeContrast);
            material.SetFloat("_DetailStrength", m_grassSettings.GrassDetailStrength);
            material.SetTexture("_SurfaceDetail", m_grassSettings.SurfaceDetail);
            material.SetFloat("_DetailTileSize", m_grassSettings.DetailTileSize);
            material.SetFloat("_NormalStrength", m_grassSettings.NormalStrength);
            material.SetFloat("_ContactStrength", m_grassSettings.ContactStrength);
            if (m_grassSettings.WoodlandVerge != null)
            {
                material.SetColor("_VergeGreen", m_grassSettings.WoodlandVerge.GroundGreen);
                material.SetColor("_VergeDry", m_grassSettings.WoodlandVerge.GroundDry);
            }
            return material;
        }

        // Runs once after the saved driveway/path modules have been placed.
        private void CreateGrassTufts()
        {
            if (m_grassSettings == null || GeneratedTerrain == null) return;
            var contacts = new List<OrientedFootprint>(m_placedHouseFootprints);
            contacts.AddRange(m_environmentFootprints);
            // Use rendered slabs rather than their wider gameplay reservation, so colour and
            // border grass meet the actual concrete edges while leaving access routes clear.
            foreach (var module in m_generatedRoot.GetComponentsInChildren<GeneratedHouseAccessModule>())
            {
                if (module.Kind != HouseAccessModuleKind.FootpathSlab && module.Kind != HouseAccessModuleKind.DrivewaySlab) continue;
                var renderers = module.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                contacts.Add(new OrientedFootprint(new Vector2(bounds.center.x, bounds.center.z),
                    Vector2.right, Vector2.up, new Vector2(bounds.extents.x, bounds.extents.z)));
            }
            WoodlandVergeMask woodland = null;
            Matrix4x4 mapToWorld = Matrix4x4.TRS(MapLocalToWorld(Vector3.zero),
                Quaternion.LookRotation(MapLocalToWorld(Vector3.forward) - MapLocalToWorld(Vector3.zero)), Vector3.one);
            var vergeSettings = m_grassSettings.WoodlandVerge;
            if (vergeSettings != null && m_borderSettings.Enabled && m_borderSettings.ClusterTrees)
                woodland = new WoodlandVergeMask(mapToWorld.inverse, CalculatePlayableLocalBounds(),
                    m_borderSettings, vergeSettings, m_terrainSettings.MapBorder, HasSummitExit,
                    HasSummitExit ? WorldToMapLocal(SummitExitPortal.WorldPosition).z : 0f, CurrentSeed);
            bool rough = CurrentRegionId == "suburbs" && m_grassSettings.RoughGrass &&
                m_grassSettings.EnableGrassTufts && m_grassSettings.MaximumClusters > 0 &&
                m_sidewalkTerrainHeights != null && SystemInfo.supportsInstancing;
            var exterior = rough ? new Dictionary<Vector2Int, List<Matrix4x4>>() : null;
            BakeLawnMask(contacts, woodland, exterior);
            if (woodland != null)
            {
                if (vergeSettings.FieldPrefab == null)
                    Debug.LogError("Assign the saved woodland verge field prefab in WoodlandVergeSettings.", this);
                else
                {
                    var verge = Instantiate(vergeSettings.FieldPrefab, m_residentialGroundRoot);
                    verge.name = "GeneratedWoodlandVerge";
                    verge.Initialise(this, vergeSettings, woodland, mapToWorld, (world, clearance) =>
                    {
                        if (!IsValidGrassTuftPosition(world, clearance) || !IsHillTreePositionClear(world)) return false;
                        var point = new Vector2(world.x, world.z);
                        foreach (var contact in contacts)
                            if (IsPointInsideFootprint(point, contact, clearance)) return false;
                        return true;
                    });
                }
            }
            if (!m_grassSettings.EnableGrassTufts || m_grassSettings.MaximumClusters <= 0) return;
            if (m_grassSettings.GrassFieldPrefab == null)
            {
                Debug.LogError("Assign the saved grass field prefab in SuburbsGrassSettings.", this);
                return;
            }
            var chunks = new Dictionary<Vector2Int, List<Matrix4x4>>();
            var random = new System.Random(DeriveSeed(CurrentSeed, 0x45A17D2B));
            int accepted = 0, rejected = 0;
            var occupied = new HashSet<Vector2Int>();
            float spacing = Mathf.Max(0.2f, m_grassSettings.EdgeClusterSpacing);
            // Spend the first part of the budget where blades contribute visible edge silhouettes.
            foreach (var footprint in contacts)
            {
                for (int side = 0; side < 4; side++)
                {
                    Vector2 normal = side < 2 ? footprint.Right : footprint.Forward;
                    Vector2 tangent = side < 2 ? footprint.Forward : footprint.Right;
                    float extent = side < 2 ? footprint.HalfSize.x : footprint.HalfSize.y;
                    float length = side < 2 ? footprint.HalfSize.y : footprint.HalfSize.x;
                    normal *= (side % 2 == 0 ? 1 : -1);
                    for (float distance = -length + spacing * 0.35f; distance < length; distance += spacing)
                    {
                        if (random.NextDouble() < 0.30) continue;
                        Vector2 point = footprint.Centre + normal * (extent + 0.26f + (float)random.NextDouble() * 0.22f) +
                            tangent * (distance + ((float)random.NextDouble() - 0.5f) * spacing * 0.6f);
                        Place(new Vector3(point.x, 0, point.y));
                    }
                }
            }
            float openSpacing = Mathf.Sqrt(1f / Mathf.Max(0.0001f, m_grassSettings.GrassTuftDensity));
            Rect playable = CalculatePlayableLocalBounds();
            for (float z = playable.yMin; z < playable.yMax; z += openSpacing)
                for (float x = playable.xMin; x < playable.xMax; x += openSpacing)
                    Place(MapLocalToWorld(new Vector3(x + (float)random.NextDouble() * openSpacing,
                        0, z + (float)random.NextDouble() * openSpacing)));
            var field = Instantiate(m_grassSettings.GrassFieldPrefab, m_residentialGroundRoot);
            field.name = "GeneratedGrassTufts";
            field.Initialise(chunks, rejected, m_grassSettings, exterior, GeneratedTerrain.GetComponent<MeshRenderer>().sharedMaterial);

            void Place(Vector3 world)
            {
                if (accepted >= m_grassSettings.MaximumClusters) return;
                var cell = new Vector2Int(Mathf.FloorToInt(world.x / 0.65f), Mathf.FloorToInt(world.z / 0.65f));
                // Enclose the complete saved art footprint, including maximum wind and scale.
                float clearance = 0.24f * Mathf.Max(m_grassSettings.ClusterScale.x, m_grassSettings.ClusterScale.y) +
                    0.16f * m_grassSettings.WindStrength;
                if (occupied.Contains(cell) || !IsValidGrassTuftPosition(world, clearance)) { rejected++; return; }
                // Footpaths are not part of the driveway exclusion query.
                var point = new Vector2(world.x, world.z);
                foreach (var contact in contacts)
                    if (IsPointInsideFootprint(point, contact, clearance)) { rejected++; return; }
                world.y = SampleTerrainHeight(world) + TuftBaseLift;
                Vector3 normal = SampleGrassSurfaceNormal(world);
                if (Vector3.Angle(normal, Vector3.up) > 34) { rejected++; return; }
                occupied.Add(cell);
                Vector3 local = WorldToMapLocal(world);
                var coordinate = new Vector2Int(Mathf.FloorToInt(local.x / GrassChunkSize), Mathf.FloorToInt(local.z / GrassChunkSize));
                if (!chunks.TryGetValue(coordinate, out var matrices)) chunks.Add(coordinate, matrices = new List<Matrix4x4>());
                float scale = Mathf.Lerp(m_grassSettings.ClusterScale.x, m_grassSettings.ClusterScale.y, (float)random.NextDouble());
                matrices.Add(Matrix4x4.TRS(world, Quaternion.FromToRotation(Vector3.up, normal) *
                    Quaternion.Euler(0, (float)random.NextDouble() * 360, 0), Vector3.one * scale));
                accepted++;
            }
        }

        private void BakeLawnMask(List<OrientedFootprint> contacts, WoodlandVergeMask woodland,
            Dictionary<Vector2Int, List<Matrix4x4>> exterior)
        {
            var renderer = GeneratedTerrain.GetComponent<MeshRenderer>();
            Bounds bounds = renderer.bounds;
            int resolution = m_grassSettings.ContactResolution;
            float stepX = bounds.size.x / resolution, stepZ = bounds.size.z / resolution;
            var pixels = new Color32[resolution * resolution];
            var coverage = exterior != null && woodland != null ? new byte[pixels.Length] : null;
            for (int z = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                {
                    float dryness = 0f, amount = 1f;
                    float density = woodland != null ? woodland.Sample(new Vector3(bounds.min.x + (x + 0.5f) * stepX,
                        0f, bounds.min.z + (z + 0.5f) * stepZ), out dryness, out amount) : 0f;
                    if (coverage != null)
                    {
                        coverage[z * resolution + x] = (byte)Mathf.RoundToInt(amount * 255f);
                        density = Mathf.Max(density, dryness * Mathf.Clamp01(amount * 3f));
                    }
                    pixels[z * resolution + x] = new Color32(0, 0, (byte)Mathf.RoundToInt(density * 255f), 255);
                }
            float width = Mathf.Max(0.1f, m_grassSettings.ContactWidth);
            foreach (var footprint in contacts)
            {
                Vector2 half = new Vector2(Mathf.Abs(footprint.Right.x) * footprint.HalfSize.x + Mathf.Abs(footprint.Forward.x) * footprint.HalfSize.y,
                    Mathf.Abs(footprint.Right.y) * footprint.HalfSize.x + Mathf.Abs(footprint.Forward.y) * footprint.HalfSize.y) + Vector2.one * width;
                int minX = Mathf.Clamp(Mathf.FloorToInt((footprint.Centre.x - half.x - bounds.min.x) / stepX), 0, resolution - 1);
                int maxX = Mathf.Clamp(Mathf.CeilToInt((footprint.Centre.x + half.x - bounds.min.x) / stepX), 0, resolution - 1);
                int minZ = Mathf.Clamp(Mathf.FloorToInt((footprint.Centre.y - half.y - bounds.min.z) / stepZ), 0, resolution - 1);
                int maxZ = Mathf.Clamp(Mathf.CeilToInt((footprint.Centre.y + half.y - bounds.min.z) / stepZ), 0, resolution - 1);
                for (int z = minZ; z <= maxZ; z++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        Vector2 offset = new Vector2(bounds.min.x + (x + 0.5f) * stepX, bounds.min.z + (z + 0.5f) * stepZ) - footprint.Centre;
                        Vector2 q = new Vector2(Mathf.Abs(Vector2.Dot(offset, footprint.Right)), Mathf.Abs(Vector2.Dot(offset, footprint.Forward))) - footprint.HalfSize;
                        float distance = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude;
                        byte contact = (byte)Mathf.RoundToInt(255 * Mathf.Pow(Mathf.Clamp01(1 - distance / width), 1.6f));
                        int index = z * resolution + x;
                        pixels[index].r = Math.Max(pixels[index].r, contact);
                    }
            }
            // Per-property mowing direction/tint; blend back into the surrounding open grass.
            foreach (var property in m_generatedProperties)
            {
                Vector3 centre = property.transform.position;
                const float reach = 26f;
                int minX = Mathf.Clamp((int)((centre.x - reach - bounds.min.x) / stepX), 0, resolution - 1);
                int maxX = Mathf.Clamp((int)((centre.x + reach - bounds.min.x) / stepX), 0, resolution - 1);
                int minZ = Mathf.Clamp((int)((centre.z - reach - bounds.min.z) / stepZ), 0, resolution - 1);
                int maxZ = Mathf.Clamp((int)((centre.z + reach - bounds.min.z) / stepZ), 0, resolution - 1);
                Vector3 direction = property.DrivewayEnd - property.DrivewayStart;
                byte axis = (byte)(Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? 255 : 0);
                for (int z = minZ; z <= maxZ; z++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        int index = z * resolution + x;
                        pixels[index].g = axis;
                    }
            }
            if (exterior != null) ScatterExterior(exterior, pixels, bounds, resolution, woodland, coverage);
            var mask = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true, true)
                { name = "Generated lawn contacts", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            mask.SetPixels32(pixels); mask.Apply(true, true);
            renderer.sharedMaterial.SetTexture("_LawnMask", mask);
            renderer.sharedMaterial.SetVector("_LawnMaskBounds", new Vector4(bounds.min.x, bounds.min.z, 1 / bounds.size.x, 1 / bounds.size.z));
            GeneratedTerrain.OwnSurfaceMask(mask);
        }

        // Rasterise exclusions once instead of querying every fence panel for every blade.
        private void ScatterExterior(Dictionary<Vector2Int, List<Matrix4x4>> chunks,
            Color32[] pixels, Bounds bounds, int size, WoodlandVergeMask woodland, byte[] coverage)
        {
            Vector3 min = bounds.min;
            float dx = bounds.size.x / size, dz = bounds.size.z / size;
            float padding = .5f + .5f * Mathf.Sqrt(dx * dx + dz * dz);
            var blocked = new bool[pixels.Length];
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 0;
            if (m_generatedProperties.Count > 0)
                foreach (var yard in m_mownYards) Stamp(yard, true);
            foreach (var road in m_roadCells)
                Stamp(CreateCellFootprint(road, Mathf.Min(m_terrainSettings.RoadHalfWidth,
                    m_roadTileSize * .5f) + m_sidewalkWidth - m_roadTileSize * .5f), false);
            if (GeneratedStartingArea != null)
            {
                var depot = GeneratedStartingArea.transform;
                Stamp(new OrientedFootprint(XZ(depot.position), XZ(depot.right), XZ(depot.forward),
                    (Vector2)GeneratedStartingArea.GridFootprint * (m_roadTileSize * .5f)), false);
            }
            foreach (var property in m_generatedProperties)
            {
                Vector2 delta = XZ(property.DrivewayEnd - property.DrivewayStart);
                if (delta.sqrMagnitude < .01f) continue;
                Vector2 along = delta.normalized;
                Stamp(new OrientedFootprint(XZ(property.DrivewayStart) + delta * .5f,
                    new Vector2(-along.y, along.x), along,
                    new Vector2(property.ReservedDrivewayWidth * .5f, delta.magnitude * .5f)), false);
            }

            // Keep tunnel mouths clear without running the tree proximity search for every tuft.
            foreach (var portal in m_trafficRoadPortals)
            {
                Vector2 along = XZ(portal.WorldOutward).normalized;
                Stamp(new OrientedFootprint(XZ(portal.WorldPosition), new Vector2(-along.y, along.x),
                    along, new Vector2(GetTunnelOuterHalfWidth(), m_borderSettings.TunnelDepth * .5f)), false);
            }

            if (HasSummitExit && m_borderSettings.SummitGatewayPrefab != null &&
                m_borderSettings.SummitGatewayPrefab.TryGetComponent(out SummitTunnelGeometry tunnel))
            {
                var summit = SummitExitPortal;
                Vector2 along = XZ(summit.WorldOutward).normalized;
                float start = tunnel.EntranceOffset - m_borderSettings.TunnelClearance;
                float end = tunnel.SceneryForwardExtent;
                Stamp(new OrientedFootprint(XZ(summit.WorldPosition) + along * ((start + end) * .5f),
                    new Vector2(-along.y, along.x), along, new Vector2(tunnel.SceneryHalfWidth, (end - start) * .5f)), false);
            }

            var rng = new System.Random(DeriveSeed(CurrentSeed, 0x215A573));
            float spacing = m_grassSettings.RoughSpacing;
            Rect area = woodland != null ? woodland.LocalScatterBounds : CalculatePlayableLocalBounds();
            for (float z = area.yMin; z < area.yMax; z += spacing)
            for (float x = area.xMin; x < area.xMax; x += spacing)
            {
                Vector3 p = MapLocalToWorld(new Vector3(x + (.22f + .56f * Next()) * spacing, 0,
                    z + (.22f + .56f * Next()) * spacing));
                int ix = Mathf.FloorToInt((p.x - min.x) / dx), iz = Mathf.FloorToInt((p.z - min.z) / dz);
                if ((uint)ix >= size || (uint)iz >= size) continue;
                int index = iz * size + ix;
                if (blocked[index] || pixels[index].r > 58 ||
                    (coverage != null && coverage[index] < 255 && Next() * 255 >= coverage[index]) ||
                    IsInCatapultBlock(p) || IsInsideFountainBlock(XZ(p), .5f)) continue;
                float patch = Mathf.PerlinNoise(p.x * .21f + 51f, p.z * .21f + 73f);
                SampleDetailedSidewalkHeight(ref p);
                Vector3 px = p + Vector3.right * .24f, pz = p + Vector3.forward * .24f;
                SampleDetailedSidewalkHeight(ref px);
                SampleDetailedSidewalkHeight(ref pz);
                Vector3 up = Vector3.Cross(pz - p, px - p).normalized;
                if (up.y < .83f) continue;
                p.y += TuftBaseLift - m_sidewalkSurfaceOffset;
                var key = new Vector2Int(Mathf.FloorToInt(x / 8), Mathf.FloorToInt(z / 8));
                if (!chunks.TryGetValue(key, out var list)) chunks.Add(key, list = new List<Matrix4x4>());
                float width = 1.08f + Next() * .20f;
                var scale = new Vector3(width, .67f + patch * .63f + Next() * .24f, width);
                list.Add(Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, up) *
                    Quaternion.Euler(0, Next() * 360, 0), scale));
            }

            float Next() => (float)rng.NextDouble();
            Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
            void Stamp(OrientedFootprint rect, bool yard)
            {
                float reach = rect.HalfSize.magnitude + padding;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((rect.Centre.x - reach - min.x) / dx));
                int x1 = Mathf.Min(size - 1, Mathf.CeilToInt((rect.Centre.x + reach - min.x) / dx));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((rect.Centre.y - reach - min.z) / dz));
                int z1 = Mathf.Min(size - 1, Mathf.CeilToInt((rect.Centre.y + reach - min.z) / dz));
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(min.x + (x + .5f) * dx, min.z + (z + .5f) * dz);
                    if (!IsPointInsideFootprint(p, rect, yard ? .53f : padding)) continue;
                    blocked[z * size + x] = true;
                    if (yard && IsPointInsideFootprint(p, rect, 0)) pixels[z * size + x].a = 255;
                }
            }
        }

        private bool IsValidGrassTuftPosition(Vector3 worldPosition, float clearance)
        {
            if (TrySampleRoadFootprint(worldPosition, out _, out float distanceToRoad) &&
                distanceToRoad <= m_sidewalkWidth + clearance)
            {
                return false;
            }

            CollectNearbyPropertyIndices(worldPosition);
            for (int candidateIndex = 0; candidateIndex < m_propertyQueryScratch.Count; candidateIndex++)
            {
                int index = m_propertyQueryScratch[candidateIndex];
                GeneratedProperty property = m_generatedProperties[index];
                if (property != null && TryGetDrivewayCoordinates(
                        property, worldPosition, out _, out float across, out _) &&
                    Mathf.Abs(across) <= property.ReservedDrivewayWidth * 0.5f + clearance)
                {
                    return false;
                }
            }

            Vector2 point = new Vector2(worldPosition.x, worldPosition.z);
            if (IsInCatapultBlock(worldPosition)) return false;
            if (IsInsideFountainBlock(point, clearance))
                return false;

            for (int index = 0; index < m_placedHouseFootprints.Count; index++)
            {
                if (IsPointInsideFootprint(point, m_placedHouseFootprints[index], clearance))
                {
                    return false;
                }
            }

            if (GeneratedStartingArea != null)
            {
                Vector3 local = GeneratedStartingArea.transform.InverseTransformPoint(worldPosition);
                float halfWidth = GeneratedStartingArea.GridFootprint.x * m_roadTileSize * 0.5f;
                float halfDepth = GeneratedStartingArea.GridFootprint.y * m_roadTileSize * 0.5f;
                if (Mathf.Abs(local.x) <= halfWidth + clearance &&
                    Mathf.Abs(local.z) <= halfDepth + clearance)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsPointInsideFootprint(
            Vector2 point,
            OrientedFootprint footprint,
            float clearance)
        {
            Vector2 offset = point - footprint.Centre;
            return Mathf.Abs(Vector2.Dot(offset, footprint.Right)) <= footprint.HalfSize.x + clearance &&
                   Mathf.Abs(Vector2.Dot(offset, footprint.Forward)) <= footprint.HalfSize.y + clearance;
        }

        private Vector3 SampleGrassSurfaceNormal(Vector3 worldPosition)
        {
            const float epsilon = 0.18f;
            float left = SampleTerrainHeight(worldPosition - Vector3.right * epsilon);
            float right = SampleTerrainHeight(worldPosition + Vector3.right * epsilon);
            float back = SampleTerrainHeight(worldPosition - Vector3.forward * epsilon);
            float front = SampleTerrainHeight(worldPosition + Vector3.forward * epsilon);
            return new Vector3(-(right - left), epsilon * 2f, -(front - back)).normalized;
        }

        private void AddGrassExclusionAxisBoundaries(
            List<float> coordinates,
            float minimum,
            float maximum,
            bool xAxis)
        {
            for (int index = 0; index < m_placedHouseFootprints.Count; index++)
            {
                OrientedFootprint footprint = m_placedHouseFootprints[index];
                Vector2 right = footprint.Right * footprint.HalfSize.x;
                Vector2 forward = footprint.Forward * footprint.HalfSize.y;
                Vector2[] corners =
                {
                    footprint.Centre - right - forward,
                    footprint.Centre + right - forward,
                    footprint.Centre + right + forward,
                    footprint.Centre - right + forward
                };
                float axisMinimum = float.PositiveInfinity;
                float axisMaximum = float.NegativeInfinity;
                for (int cornerIndex = 0; cornerIndex < corners.Length; cornerIndex++)
                {
                    Vector3 mapLocal = WorldToMapLocal(new Vector3(
                        corners[cornerIndex].x,
                        m_gridOrigin.y,
                        corners[cornerIndex].y));
                    float value = (xAxis ? mapLocal.x : mapLocal.z) / m_roadTileSize;
                    axisMinimum = Mathf.Min(axisMinimum, value);
                    axisMaximum = Mathf.Max(axisMaximum, value);
                }

                AddAxisBoundary(coordinates, axisMinimum, minimum, maximum);
                AddAxisBoundary(coordinates, axisMaximum, minimum, maximum);
            }
        }

        private static void DestroyOwnedObject(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
