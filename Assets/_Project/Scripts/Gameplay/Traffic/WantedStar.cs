using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.Gameplay.Traffic
{
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class WantedStar : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float radius = Mathf.Min(rect.width, rect.height) * .5f;
            mesh.AddVert(rect.center, color, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = i * Mathf.PI / 5;
                Vector2 point = new(Mathf.Sin(angle), Mathf.Cos(angle));
                mesh.AddVert(rect.center + point * (i % 2 == 0 ? radius : radius * .52f), color, Vector2.zero);
            }
            for (int i = 0; i < 10; i++) mesh.AddTriangle(0, i + 1, (i + 1) % 10 + 1);
        }
    }
}
