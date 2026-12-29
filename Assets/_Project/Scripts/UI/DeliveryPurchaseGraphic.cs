using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Small, flat instrument glyphs and a rounded focus ring. No runtime hierarchy authoring.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeliveryPurchaseGraphic : MaskableGraphic
    {
        public enum Shape { FocusRing, Pointer, Lock, Couch, DownChevron, Toolbox, Truck, Check }
        [SerializeField] private Shape m_shape;
        [SerializeField, Min(0)] private float m_radius = 20;
        [SerializeField, Min(1)] private float m_thickness = 4;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (m_shape == Shape.Check)
            {
                Vector2[] points = {new(0,.43f), new(.15f,.6f), new(.38f,.35f), new(.85f,.91f), new(1,.76f), new(.38f,.04f)};
                foreach (var p in points) vh.AddVert(new Vector2(r.xMin+p.x*r.width,r.yMin+p.y*r.height),color,Vector2.zero);
                Quad(vh,0,1,2,5);
                Quad(vh,2,3,4,5);
                return;
            }
            if (m_shape == Shape.Truck)
            {
                Box(vh,r,0,.2f,1,.48f);Box(vh,r,.06f,.46f,.14f,.86f);
                Box(vh,r,.3f,.46f,.38f,.86f);Box(vh,r,.06f,.78f,.38f,.9f);
                Box(vh,r,.44f,.48f,1,.64f);Box(vh,r,.08f,.02f,.28f,.18f);Box(vh,r,.72f,.02f,.92f,.18f);
                return;
            }
            if (m_shape == Shape.DownChevron)
            {
                Vector2[] points={new(0,.7f),new(.18f,.9f),new(.5f,.45f),new(.82f,.9f),new(1,.7f),new(.5f,.05f)};
                foreach(var p in points)vh.AddVert(new Vector2(r.xMin+p.x*r.width,r.yMin+p.y*r.height),color,Vector2.zero);
                vh.AddTriangle(0,1,2);vh.AddTriangle(0,2,5);vh.AddTriangle(2,3,4);vh.AddTriangle(2,4,5);return;
            }
            if (m_shape == Shape.Toolbox)
            {
                Box(vh,r,0,0,1,.6f);Box(vh,r,.08f,.66f,.92f,.82f);
                Box(vh,r,.27f,.8f,.37f,1);Box(vh,r,.63f,.8f,.73f,1);Box(vh,r,.27f,.92f,.73f,1);return;
            }
            if (m_shape == Shape.FocusRing)
            {
                float radius = Mathf.Min(m_radius, Mathf.Min(r.width, r.height) / 2);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 centre = new Vector2(corner == 0 || corner == 3 ? r.xMax - radius : r.xMin + radius,
                        corner < 2 ? r.yMax - radius : r.yMin + radius);
                    for (int i = 0; i <= 12; i++)
                    {
                        float angle = (corner * 90 + i * 7.5f) * Mathf.Deg2Rad;
                        var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        vh.AddVert(centre + direction * radius, color, Vector2.zero);
                        vh.AddVert(centre + direction * Mathf.Max(0, radius - m_thickness), color, Vector2.zero);
                    }
                }
                int count = vh.currentVertCount;
                for (int i = 0; i < count; i += 2) Quad(vh, i, (i + 2) % count, (i + 3) % count, i + 1);
                return;
            }
            if (m_shape == Shape.Pointer)
            {
                vh.AddVert(new Vector2(r.xMin, r.yMin), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMin, r.yMax), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMax, r.center.y), color, Vector2.zero);
                vh.AddTriangle(0, 1, 2); return;
            }
            if (m_shape == Shape.Lock)
            {
                Box(vh,r,.12f,0,.88f,.6f); Box(vh,r,.25f,.55f,.4f,.88f);
                Box(vh,r,.6f,.55f,.75f,.88f); Box(vh,r,.25f,.82f,.75f,1);
            }
            else
            {
                Box(vh,r,.13f,.4f,.87f,.92f); Box(vh,r,0,.16f,1,.48f);
                Box(vh,r,0,.22f,.16f,.64f); Box(vh,r,.84f,.22f,1,.64f);
                Box(vh,r,.12f,0,.22f,.2f); Box(vh,r,.78f,0,.88f,.2f);
            }
        }
        private void Box(VertexHelper vh, Rect r,float x1,float y1,float x2,float y2)
        {
            int n=vh.currentVertCount;
            vh.AddVert(new Vector2(r.xMin+x1*r.width,r.yMin+y1*r.height),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin+x1*r.width,r.yMin+y2*r.height),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin+x2*r.width,r.yMin+y2*r.height),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin+x2*r.width,r.yMin+y1*r.height),color,Vector2.zero);
            Quad(vh,n,n+1,n+2,n+3);
        }
        private static void Quad(VertexHelper vh,int a,int b,int c,int d) { vh.AddTriangle(a,b,c);vh.AddTriangle(a,c,d); }
    }
}
