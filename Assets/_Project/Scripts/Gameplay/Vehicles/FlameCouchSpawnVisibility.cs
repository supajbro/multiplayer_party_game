using FishNet.Object;
using System.Collections.Generic;
using CouchGuys.ProceduralGeneration;
using UnityEngine;

namespace CouchGuys.Gameplay.Vehicles
{
    internal static class FlameCouchSpawnVisibility
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[64];
        private static readonly List<Material> Materials = new();

        internal static bool IsStaticWorld(Collider collider)
        {
            if (collider == null || collider.attachedRigidbody != null) return false;
            var owner = collider.GetComponentInParent<NetworkObject>();
            // DeliveryManager's networked root owns the generated terrain/roads.
            // A networked world is static geometry; spawned actors beneath their
            // own NetworkObjects must still be excluded as ground/occluders.
            return owner == null || owner.GetComponent<NeighbourhoodGenerator>() != null;
        }

        private static bool IsOpaqueWorld(Collider collider)
        {
            if (collider is TerrainCollider) return true;
            var renderer = collider.GetComponent<Renderer>() ?? collider.GetComponentInParent<Renderer>();
            if (renderer == null || !renderer.enabled) return false;
            Materials.Clear(); renderer.GetSharedMaterials(Materials);
            if (Materials.Count == 0) return false;
            foreach (var material in Materials)
                if (material == null || material.renderQueue >= 2450 || material.GetTag("RenderType", false, "Opaque") != "Opaque") return false;
            return true;
        }

        internal static Plane[] Frustum(Vector3 position, Quaternion rotation, float fov, float aspect, float farClip, float padding = 16f)
        {
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            return GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(
                Mathf.Clamp(fov + padding, 10f, 165f), Mathf.Clamp(aspect, .3f, 5f), .01f, Mathf.Clamp(farClip, 100f, 5000f)) * view);
        }

        // A candidate is hidden only if its entire bounds lie outside the padded
        // frustum, or permanent world geometry blocks every sampled extremity.
        internal static bool IsVisible(Bounds bounds, Vector3 eye, Plane[] frustum)
        {
            if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) return false;
            if (bounds.Contains(eye)) return true;
            for (int i = 0; i < 9; i++)
            {
                Vector3 point = i == 8 ? bounds.center : bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 delta = point - eye; float distance = delta.magnitude;
                if (distance < .01f) return true;
                int count = Physics.RaycastNonAlloc(eye, delta / distance, Hits, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                // Saturated queries cannot prove occlusion; defer the spawn.
                if (count == Hits.Length) return true;
                for (int h = 0; h < count; h++)
                {
                    var collider = Hits[h].collider;
                    if (!IsStaticWorld(collider) || !IsOpaqueWorld(collider)) continue;
                    blocked = true; break;
                }
                if (!blocked) return true;
            }
            return false;
        }
    }
}
