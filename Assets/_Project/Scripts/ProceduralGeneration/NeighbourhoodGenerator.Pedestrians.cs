using System.Collections.Generic;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        private readonly List<Rect> m_pedestrianSidewalks = new List<Rect>();
        public IReadOnlyList<Rect> PedestrianSidewalks => m_pedestrianSidewalks;

        public Vector3 SamplePedestrianSidewalk(Vector3 position)
        {
            SetSidewalkHeight(ref position);
            return position;
        }

        private void RecordPedestrianSidewalk(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth)
        {
            if (!ClipSidewalkPieceToPlayableBounds(ref first, ref second, ref third, ref fourth)) return;
            float x0 = Mathf.Min(first.x, second.x, third.x, fourth.x);
            float z0 = Mathf.Min(first.z, second.z, third.z, fourth.z);
            float x1 = Mathf.Max(first.x, second.x, third.x, fourth.x);
            float z1 = Mathf.Max(first.z, second.z, third.z, fourth.z);
            if (x1 - x0 > 0.1f && z1 - z0 > 0.1f)
                m_pedestrianSidewalks.Add(Rect.MinMaxRect(x0, z0, x1, z1));
        }

        private void CreateYardBreaks()
        {
            if (!m_createDeliveryNpc || CurrentRegionId != "suburbs" || !LastValidationSucceeded ||
                m_generatedRoot == null || GetComponent<CouchGuys.UI.MainMenuEnvironment>() != null) return;
            var jobs = GetComponent<CouchGuys.Gameplay.Delivery.DeliveryManager>();
            if (jobs == null) return;
            var sites = new List<YardBreak.Site>();
            var random = new System.Random(DeriveSeed(CurrentSeed, 0x4A7123B));
            for (int i = 0; i < m_generatedProperties.Count; i++)
            {
                var property = m_generatedProperties[i];
                if (!property.TryGetComponent(out CouchGuys.Gameplay.Delivery.DeliveryDestination destination) ||
                    !property.TryGetComponent(out HouseExteriorModuleSet modules) || !modules.IsConfigured ||
                    property.GetComponent<GeneratedLot>()?.LotType != LotType.Residential) continue;
                var h = m_placedHouseFootprints[i];
                float side = random.Next(2) == 0 ? 1 : -1;
                Vector3 path = modules.FootpathAnchor.position;
                float gate = Vector2.Dot(new Vector2(path.x, path.z) - h.Centre, h.Right);
                float edge = LawnFrontEdge(i);
                // Keep the entire conversation, including gestures, behind the fence and clear of gates.
                for (float x = h.HalfSize.x + m_selectedRegion.YardMargin - 1.8f; x >= 0; x -= .75f)
                {
                    if (Mathf.Abs(side * x - gate) < 1.4f + m_selectedRegion.GateWidth * .5f) continue;
                    if (edge < h.HalfSize.y + 3f) break;
                    var centre = h.Centre + h.Right * (x * side) + h.Forward * (edge - 1.85f);
                    var area = new OrientedFootprint(centre, h.Right, h.Forward, new Vector2(1.42f, .91f));
                    if (!CanPlaceEnvironmentFootprint(area) || OverlapsFountainBlock(area) || OverlapsCatapultBlock(area)) continue;
                    Vector3 mid = new(centre.x, 0, centre.y);
                    Vector3 forward = property.FrontageDirection.normalized;
                    Vector3 gap = Vector3.Cross(Vector3.up, forward) * .73f;
                    if (!TrySampleGeneratedTerrain(mid, out var solo) ||
                        !TrySampleGeneratedTerrain(mid - gap, out var left) ||
                        !TrySampleGeneratedTerrain(mid + gap, out var right) ||
                        Mathf.Min(left.normal.y, right.normal.y, solo.normal.y) < .985f) continue;
                    sites.Add(new YardBreak.Site(destination, solo.point, left.point, right.point, forward));
                    break;
                }
            }
            if (sites.Count == 0) return;
            Shuffle(sites, random);
            m_generatedRoot.gameObject.AddComponent<YardBreak>().Setup(jobs, sites, CurrentSeed);
        }

        private void EnsurePedestrians()
        {
            if (Application.isPlaying) CreateYardBreaks();
            if (GetComponent<CouchGuys.UI.MainMenuEnvironment>() == null &&
                GetComponent<CouchGuys.Gameplay.Enemies.JetpackFlyerSpawner>() == null)
                gameObject.AddComponent<CouchGuys.Gameplay.Enemies.JetpackFlyerSpawner>();
            if (m_createDeliveryNpc && GetComponent<CouchGuys.Gameplay.Pedestrians.PedestrianManager>() == null)
                gameObject.AddComponent<CouchGuys.Gameplay.Pedestrians.PedestrianManager>();
        }
    }
}
