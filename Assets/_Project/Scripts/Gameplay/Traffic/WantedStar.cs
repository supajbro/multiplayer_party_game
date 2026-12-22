using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Traffic
{
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class WantedStar : MaskableGraphic
    {
        [SerializeField] private Color m_outline = new(.04f, .10f, .16f);
        [SerializeField, Min(0)] private float m_border = 4f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            DrawStar(mesh, rect.center, radius, m_outline);
            DrawStar(mesh, rect.center, Mathf.Max(0f, radius - m_border), color);
        }

        private static void DrawStar(VertexHelper mesh, Vector2 centre, float radius, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(centre, tint, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = i * Mathf.PI / 5;
                Vector2 point = new(Mathf.Sin(angle), Mathf.Cos(angle));
                mesh.AddVert(centre + point * (i % 2 == 0 ? radius : radius * .52f), tint, Vector2.zero);
            }
            for (int i = 0; i < 10; i++) mesh.AddTriangle(start, start + i + 1, start + (i + 1) % 10 + 1);
        }
    }
}
