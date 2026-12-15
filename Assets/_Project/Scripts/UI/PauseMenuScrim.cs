using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Inspector-authored horizontal contrast gradient with no texture or material allocation.</summary>
    [AddComponentMenu("Couch Guys/UI/Pause Menu Scrim")]
    public sealed class PauseMenuScrim : MaskableGraphic
    {
        [SerializeField] private Gradient m_gradient = new Gradient();
        [SerializeField, Range(2, 64)] private int m_segments = 32;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            int count = Mathf.Clamp(m_segments, 2, 64);
            for (int i = 0; i <= count; i++)
            {
                float t = (float)i / count;
                Color c = m_gradient.Evaluate(t) * color;
                float x = Mathf.Lerp(r.xMin, r.xMax, t);
                mesh.AddVert(new Vector3(x, r.yMin), c, new Vector2(t, 0));
                mesh.AddVert(new Vector3(x, r.yMax), c, new Vector2(t, 1));
                if (i == 0) continue;
                int v = i * 2;
                mesh.AddTriangle(v - 2, v - 1, v);
                mesh.AddTriangle(v, v - 1, v + 1);
            }
        }
    }
}
