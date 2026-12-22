using System.Collections.Generic;
using CouchGuys.Gameplay.Depot;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    /// <summary>Distance-parametrized centreline, using this generation's road elevations.</summary>
    public sealed class FlameCouchRoute
    {
        private readonly List<Vector3> m_points = new();
        private readonly List<float> m_distances = new();
        public float JoinDistance { get; private set; }
        private Vector3 m_departureForward = Vector3.forward;
        public float Length => m_distances.Count > 0 ? m_distances[m_distances.Count - 1] : 0f;
        public IReadOnlyList<Vector3> Points => m_points;

        public void Add(Vector3 point)
        {
            float previous = Length;
            if (m_points.Count > 0)
            {
                float distance = Vector3.Distance(m_points[m_points.Count - 1], point);
                if (distance < .001f) return;
                previous += distance;
            }
            m_points.Add(point);
            m_distances.Add(previous);
        }

        public void MarkRoadJoin() => JoinDistance = Length;

        public Quaternion Rotation(float distance)
        {
            Sample(distance, out _, out var forward);
            // Garage floor/marker height differences must never pitch or roll the couch.
            // Follow road grade only after joining the main road.
            if (distance <= JoinDistance + .001f) forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (forward.sqrMagnitude < .000001f) forward = m_departureForward;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        public void Sample(float distance, out Vector3 position, out Vector3 forward)
        {
            if (m_points.Count < 2) { position = m_points.Count == 0 ? Vector3.zero : m_points[0]; forward = Vector3.forward; return; }
            distance = Mathf.Clamp(distance, 0f, Length);
            int lo = 1, hi = m_points.Count - 1;
            while (lo < hi)
            {
                int middle = (lo + hi) / 2;
                if (m_distances[middle] < distance) lo = middle + 1; else hi = middle;
            }
            float t = Mathf.InverseLerp(m_distances[lo - 1], m_distances[lo], distance);
            position = Vector3.Lerp(m_points[lo - 1], m_points[lo], t);
            forward = (m_points[lo] - m_points[lo - 1]).normalized;
        }

        public static bool TryBuild(NeighbourhoodGenerator generator, DepotController depot, Vector3 start,
            FlameCouchSettings settings, out FlameCouchRoute route)
        {
            route = null;
            if (generator == null || !generator.IsGenerationReady || !generator.HasSummitExit ||
                generator.GeneratedStartingArea == null || depot == null || settings == null) return false;
            var spine = new List<Vector3>();
            foreach (var road in generator.GeneratedRoads)
            {
                if (road == null) continue;
                Vector3 world = generator.GridToWorld(road.Coordinate);
                Vector3 local = generator.WorldToMapLocal(world);
                // This is the guaranteed central spine, including the unique summit extension.
                if (Mathf.Abs(local.x) < generator.TileSize * .25f && local.z >= -.01f)
                    spine.Add(world + Vector3.up * settings.HoverClearance);
            }
            spine.Sort((a, b) => generator.WorldToMapLocal(a).z.CompareTo(generator.WorldToMapLocal(b).z));
            if (spine.Count < 2) return false;
            Vector3 summit = generator.SummitExitPortal.WorldPosition + Vector3.up * settings.HoverClearance;
            int join = 0;
            while (join < spine.Count - 2 && generator.WorldToMapLocal(spine[join]).z < settings.RoadJoinDistance) join++;
            Vector3 roadForward = (spine[join + 1] - spine[join]).normalized;
            var result = new FlameCouchRoute { m_departureForward = Vector3.ProjectOnPlane(roadForward, Vector3.up).normalized }; result.Add(start);
            Vector3 outside, outward;
            if (settings.DepartureLocalWaypoints != null && settings.DepartureLocalWaypoints.Length > 0)
            {
                foreach (var point in settings.DepartureLocalWaypoints) result.Add(depot.transform.TransformPoint(point));
                outside = result.m_points[result.m_points.Count - 1];
                outward = result.m_points.Count > 1 ? (outside - result.m_points[result.m_points.Count - 2]).normalized : roadForward;
            }
            else
            {
                var door = depot.VehicleGarageSafetyVolume;
                if (door == null) return false; // Never take a shortcut through an unknown building.
                Vector3 centre = door.bounds.center;
                centre.y = depot.VehicleSpawnSurface != null ? depot.VehicleSpawnSurface.bounds.max.y + settings.HoverClearance : start.y;
                Vector3 toRoad = Vector3.ProjectOnPlane(spine[join] - centre, Vector3.up);
                outward = Vector3.ProjectOnPlane(door.transform.forward, Vector3.up).normalized;
                if (Vector3.Dot(outward, toRoad) < 0f) outward = -outward;
                Vector3 inside = centre - outward * settings.GarageInsideDistance;
                outside = centre + outward * settings.GarageOutsideDistance;
                // Align inside the garage, cross the actual opening, then turn outside.
                Vector3 across = Vector3.Cross(Vector3.up, outward);
                result.Add(start + across * Vector3.Dot(inside - start, across));
                result.Add(inside); result.Add(centre); result.Add(outside);
            }
            Vector3 end = spine[join];
            float radius = Mathf.Min(settings.TurnRadius, Vector3.Distance(outside, end) * .45f);
            Vector3 p1 = outside + outward * radius, p2 = end - roadForward * radius;
            int steps = Mathf.Max(8, Mathf.CeilToInt(Vector3.Distance(outside, end)));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                result.Add(u*u*u*outside + 3f*u*u*t*p1 + 3f*u*t*t*p2 + t*t*t*end);
            }
            result.MarkRoadJoin();
            for (int i = join + 1; i < spine.Count; i++)
            {
                // Do not follow any road extension beyond the top-of-hill portal.
                if (generator.WorldToMapLocal(spine[i]).z > generator.WorldToMapLocal(summit).z + .01f) break;
                result.Add(spine[i]);
            }
            result.Add(summit);
            // The portal is the tunnel origin. Follow the same grade as its authored floor.
            var tunnel = NeighbourhoodBorderGenerator.TunnelPose(generator, generator.SummitExitPortal);
            if (generator.SummitTunnelForwardExtent > 0f)
            {
                Vector3 tunnelOrigin = tunnel.position + Vector3.up * settings.HoverClearance;
                result.Add(tunnelOrigin);
                result.Add(tunnelOrigin + tunnel.forward * generator.SummitTunnelForwardExtent);
            }
            if (result.Length <= result.JoinDistance + .1f) return false;
            route = result; return true;
        }
    }
}
