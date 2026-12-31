using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Resolution-independent marks on the saved crew controls.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CrewSymbol : MaskableGraphic
    {
        public enum Shape { Crown, Arrow, Swap, Envelope, Beam, Shadow, Globe }
        public Shape Symbol;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            void Point(float x, float y, float alpha = 1)
            {
                var tint = color;
                tint.a *= alpha;
                mesh.AddVert(new Vector2(r.xMin + x * r.width, r.yMin + y * r.height), tint, Vector2.zero);
            }
            void Quad(float x, float y, float u, float v, float a, float b, float c, float d)
            {
                int n = mesh.currentVertCount;
                Point(x,y); Point(u,v); Point(a,b); Point(c,d);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n,n+2,n+3);
            }
            void Arrow(float x, float y, float w, float h)
            {
                Quad(x,y-h*.12f,x,y+h*.12f,x+w*.77f,y+h*.12f,x+w*.77f,y-h*.12f);
                Quad(x+w*.45f,y+h*.32f,x+w*.61f,y+h*.48f,x+w*1.08f,y,x+w*.76f,y);
                Quad(x+w*.45f,y-h*.32f,x+w*.61f,y-h*.48f,x+w*1.08f,y,x+w*.76f,y);
            }
            switch (Symbol)
            {
                case Shape.Globe:
                    for (int i = 0; i < 32; i++)
                    {
                        float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16;
                        for (int ring = 0; ring < 2; ring++)
                        {
                            float x = ring == 0 ? .5f : .24f;
                            Quad(.5f + x * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a),
                                 .5f + x * Mathf.Cos(b), .5f + .5f * Mathf.Sin(b),
                                 .5f + (x - .07f) * Mathf.Cos(b), .5f + .43f * Mathf.Sin(b),
                                 .5f + (x - .07f) * Mathf.Cos(a), .5f + .43f * Mathf.Sin(a));
                        }
                    }
                    Quad(0,.46f,1,.46f,1,.54f,0,.54f);
                    break;
                case Shape.Crown:
                    Quad(0,.84f,.15f,.28f,.85f,.28f,.32f,.56f);
                    Quad(1,.84f,.85f,.28f,.15f,.28f,.68f,.56f);
                    Quad(.22f,.42f,.5f,1,.78f,.42f,.5f,.32f);
                    Quad(.15f,.18f,.85f,.18f,.85f,.04f,.15f,.04f);
                    break;
                case Shape.Arrow: Arrow(.02f,.5f,.9f,.98f); break;
                case Shape.Swap:
                    Arrow(.05f,.72f,.83f,.58f);
                    Arrow(.95f,.28f,-.83f,-.58f);
                    break;
                case Shape.Envelope:
                    Quad(0,.76f,.5f,.35f,.5f,.1f,0,.1f);
                    Quad(1,.76f,.5f,.35f,.5f,.1f,1,.1f);
                    Quad(0,.91f,1,.91f,.5f,.51f,.5f,.51f);
                    break;
                case Shape.Beam:
                    // Fade across the beam as well as up, so the robot silhouette stays clear.
                    for (int i = 0; i <= 16; i++)
                    {
                        float u = i / 16f;
                        Point(.12f + .76f * u,0,Mathf.Sin(Mathf.PI * u));
                        Point(.12f + .76f * u,1,0);
                        if (i == 0) continue;
                        int n = 2 * i;
                        mesh.AddTriangle(n-2,n-1,n);
                        mesh.AddTriangle(n,n-1,n+1);
                    }
                    break;
                case Shape.Shadow:
                    Point(.5f,.5f);
                    for (int i = 0; i <= 48; i++)
                    {
                        float a = i * Mathf.PI / 24;
                        Point(.5f + .5f * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a), 0);
                        if (i > 0) mesh.AddTriangle(0,i,i+1);
                    }
                    break;
            }
        }
    }
}
