using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace CouchGuys.ProceduralGeneration
{
    public sealed partial class NeighbourhoodGenerator
    {
        private sealed class SidewalkTemplate
        {
            public Vector3[] Vertices;
            public Color[] Colours;
            public int[] Triangles;
        }

        private sealed class SidewalkChunkData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<int> Triangles = new List<int>();
        }

        private readonly Dictionary<GameObject, SidewalkTemplate> m_sidewalkTemplates = new Dictionary<GameObject, SidewalkTemplate>();
        private readonly Dictionary<Vector2Int, SidewalkChunkData> m_sidewalkChunks = new Dictionary<Vector2Int, SidewalkChunkData>();
        private readonly Dictionary<Vector2Int, float> m_sidewalkHeights = new Dictionary<Vector2Int, float>();
        private SuburbsSidewalkSettings m_activeSidewalkDetail;
        private List<float> m_sidewalkTerrainX, m_sidewalkTerrainZ;
        private float[] m_sidewalkTerrainHeights;
        private struct SidewalkClipVertex
        {
            public Vector3 Position; // terrain-grid X/Z, decorative height in metres
            public Color Colour;
            public SidewalkClipVertex(Vector3 position, Color colour) { Position=position; Colour=colour; }
        }
        private SidewalkClipVertex[] m_sidewalkMappedVertices = new SidewalkClipVertex[256];
        private readonly List<SidewalkClipVertex> m_sidewalkPolygonA = new List<SidewalkClipVertex>(10);
        private readonly List<SidewalkClipVertex> m_sidewalkPolygonB = new List<SidewalkClipVertex>(10);
        private Vector3 m_sidewalkFaceOrigin;
        private float m_sidewalkFaceGradientX, m_sidewalkFaceGradientZ;
        private bool m_sidewalkFaceNeedsSplit;

        private void AddConformingSidewalkTriangle(SidewalkChunkData chunk, int a, int b, int c,
            SidewalkClipVertex pa, SidewalkClipVertex pb, SidewalkClipVertex pc)
        {
            if (m_sidewalkTerrainHeights == null)
            {
                chunk.Triangles.Add(a); chunk.Triangles.Add(b); chunk.Triangles.Add(c); return;
            }
            float minX=Mathf.Min(pa.Position.x,Mathf.Min(pb.Position.x,pc.Position.x));
            float maxX=Mathf.Max(pa.Position.x,Mathf.Max(pb.Position.x,pc.Position.x));
            float minZ=Mathf.Min(pa.Position.z,Mathf.Min(pb.Position.z,pc.Position.z));
            float maxZ=Mathf.Max(pa.Position.z,Mathf.Max(pb.Position.z,pc.Position.z));
            int x0=FindInterval(m_sidewalkTerrainX,minX+0.000001f),x1=FindInterval(m_sidewalkTerrainX,maxX-0.000001f);
            int z0=FindInterval(m_sidewalkTerrainZ,minZ+0.000001f),z1=FindInterval(m_sidewalkTerrainZ,maxZ-0.000001f);
            if(x0==x1 && z0==z1)
            {
                float da=Diagonal(pa.Position,x0,z0),db=Diagonal(pb.Position,x0,z0),dc=Diagonal(pc.Position,x0,z0);
                if((da>=-0.00001f && db>=-0.00001f && dc>=-0.00001f) ||
                   (da<=0.00001f && db<=0.00001f && dc<=0.00001f))
                {
                    chunk.Triangles.Add(a);chunk.Triangles.Add(b);chunk.Triangles.Add(c);return;
                }
            }
            // Split only faces crossing terrain cell edges/diagonals. Every resulting
            // triangle lies on one actual terrain plane, including sharp hill transitions.
            int originalVertexCount=chunk.Vertices.Count, originalTriangleCount=chunk.Triangles.Count;
            float ha=m_sidewalksRoot.TransformPoint(chunk.Vertices[a]).y;
            float hb=m_sidewalksRoot.TransformPoint(chunk.Vertices[b]).y;
            float hc=m_sidewalksRoot.TransformPoint(chunk.Vertices[c]).y;
            float dx1=pb.Position.x-pa.Position.x,dz1=pb.Position.z-pa.Position.z;
            float dx2=pc.Position.x-pa.Position.x,dz2=pc.Position.z-pa.Position.z;
            float determinant=dx1*dz2-dx2*dz1;
            if(Mathf.Abs(determinant)<0.0000000001f)return;
            // Cheap conservative clearance test over the bounding terrain cells. A
            // terrain plane minus this face's ground plane reaches its maximum at a
            // cell vertex, so clear bounds need no polygon clipping or extra samples.
            float groundA=ha-pa.Position.y,groundB=hb-pb.Position.y,groundC=hc-pc.Position.y;
            float groundGradientX=((groundB-groundA)*dz2-(groundC-groundA)*dz1)/determinant;
            float groundGradientZ=(dx1*(groundC-groundA)-dx2*(groundB-groundA))/determinant;
            bool potentiallyClips=false;
            for(int z=z0;z<=z1+1 && !potentiallyClips;z++)for(int x=x0;x<=x1+1;x++)
            {
                float plane=groundA+groundGradientX*(m_sidewalkTerrainX[x]-pa.Position.x)+
                    groundGradientZ*(m_sidewalkTerrainZ[z]-pa.Position.z);
                if(m_sidewalkTerrainHeights[z*m_sidewalkTerrainX.Count+x]>plane-.008f)
                { potentiallyClips=true;break; }
            }
            if(!potentiallyClips)
            {
                chunk.Triangles.Add(a);chunk.Triangles.Add(b);chunk.Triangles.Add(c);return;
            }
            m_sidewalkFaceOrigin=new Vector3(pa.Position.x,ha,pa.Position.z);
            m_sidewalkFaceGradientX=((hb-ha)*dz2-(hc-ha)*dz1)/determinant;
            m_sidewalkFaceGradientZ=(dx1*(hc-ha)-dx2*(hb-ha))/determinant;
            m_sidewalkFaceNeedsSplit=false;
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                m_sidewalkPolygonA.Clear();m_sidewalkPolygonA.Add(pa);m_sidewalkPolygonA.Add(pb);m_sidewalkPolygonA.Add(pc);
                ClipSidewalkPolygon(m_sidewalkPolygonA,m_sidewalkPolygonB,0,m_sidewalkTerrainX[x],true,x,z);
                ClipSidewalkPolygon(m_sidewalkPolygonB,m_sidewalkPolygonA,0,m_sidewalkTerrainX[x+1],false,x,z);
                ClipSidewalkPolygon(m_sidewalkPolygonA,m_sidewalkPolygonB,1,m_sidewalkTerrainZ[z],true,x,z);
                ClipSidewalkPolygon(m_sidewalkPolygonB,m_sidewalkPolygonA,1,m_sidewalkTerrainZ[z+1],false,x,z);
                if(m_sidewalkPolygonA.Count<3)continue;
                ClipSidewalkPolygon(m_sidewalkPolygonA,m_sidewalkPolygonB,2,0,true,x,z);
                AppendSidewalkPolygon(chunk,m_sidewalkPolygonB);
                ClipSidewalkPolygon(m_sidewalkPolygonA,m_sidewalkPolygonB,2,0,false,x,z);
                AppendSidewalkPolygon(chunk,m_sidewalkPolygonB);
            }
            // Piecewise-linear height differences reach their extrema at the clipped
            // polygon vertices. If the original face clears every one, retain its cheap
            // original geometry rather than tessellating flat/gentle ground unnecessarily.
            if(!m_sidewalkFaceNeedsSplit)
            {
                chunk.Vertices.RemoveRange(originalVertexCount,chunk.Vertices.Count-originalVertexCount);
                chunk.Colours.RemoveRange(originalVertexCount,chunk.Colours.Count-originalVertexCount);
                chunk.Triangles.RemoveRange(originalTriangleCount,chunk.Triangles.Count-originalTriangleCount);
                chunk.Triangles.Add(a);chunk.Triangles.Add(b);chunk.Triangles.Add(c);
            }
        }

        private float Diagonal(Vector3 point,int x,int z) =>
            (point.x-m_sidewalkTerrainX[x])/(m_sidewalkTerrainX[x+1]-m_sidewalkTerrainX[x]) -
            (point.z-m_sidewalkTerrainZ[z])/(m_sidewalkTerrainZ[z+1]-m_sidewalkTerrainZ[z]);

        private void ClipSidewalkPolygon(List<SidewalkClipVertex> input,List<SidewalkClipVertex> output,
            int axis,float bound,bool positive,int x,int z)
        {
            output.Clear();if(input.Count==0)return;
            var previous=input[input.Count-1];float previousDistance=Distance(previous.Position);
            foreach(var current in input)
            {
                float currentDistance=Distance(current.Position);
                bool previousInside=previousDistance>=0,currentInside=currentDistance>=0;
                if(previousInside!=currentInside)
                {
                    float t=previousDistance/(previousDistance-currentDistance);
                    output.Add(new SidewalkClipVertex(Vector3.LerpUnclamped(previous.Position,current.Position,t),
                        Color.LerpUnclamped(previous.Colour,current.Colour,t)));
                }
                if(currentInside)output.Add(current);
                previous=current;previousDistance=currentDistance;
            }
            float Distance(Vector3 p)
            {
                float d=axis==0?p.x-bound:axis==1?p.z-bound:Diagonal(p,x,z);
                return positive?d:-d;
            }
        }

        private void AppendSidewalkPolygon(SidewalkChunkData chunk,List<SidewalkClipVertex> polygon)
        {
            if(polygon.Count<3)return;
            int offset=chunk.Vertices.Count;
            foreach(var vertex in polygon)
            {
                Vector3 world=LocalCoordinatesToWorld(vertex.Position.x,vertex.Position.z,0);
                SampleDetailedSidewalkHeight(ref world);world.y+=vertex.Position.y;
                float originalFaceHeight=m_sidewalkFaceOrigin.y+
                    m_sidewalkFaceGradientX*(vertex.Position.x-m_sidewalkFaceOrigin.x)+
                    m_sidewalkFaceGradientZ*(vertex.Position.z-m_sidewalkFaceOrigin.z);
                if(originalFaceHeight < world.y-vertex.Position.y-m_sidewalkSurfaceOffset+0.008f)
                    m_sidewalkFaceNeedsSplit=true;
                chunk.Vertices.Add(m_sidewalksRoot.InverseTransformPoint(world));chunk.Colours.Add(vertex.Colour);
            }
            for(int i=1;i<polygon.Count-1;i++)
            {
                if(Vector3.Cross(chunk.Vertices[offset+i]-chunk.Vertices[offset],
                    chunk.Vertices[offset+i+1]-chunk.Vertices[offset]).sqrMagnitude<0.000000000001f)continue;
                chunk.Triangles.Add(offset);chunk.Triangles.Add(offset+i);chunk.Triangles.Add(offset+i+1);
            }
        }

        private void SampleDetailedSidewalkHeight(ref Vector3 point)
        {
            if (m_sidewalkTerrainHeights == null)
            {
                SetSidewalkHeight(ref point);
                return;
            }
            // The final terrain already includes driveway grading. Sampling that mesh
            // avoids the analytical driveway's discontinuity at its reservation edge.
            Vector3 local = WorldToMapLocal(point) / m_roadTileSize;
            int x = FindInterval(m_sidewalkTerrainX, local.x), z = FindInterval(m_sidewalkTerrainZ, local.z);
            float tx = Mathf.InverseLerp(m_sidewalkTerrainX[x], m_sidewalkTerrainX[x+1], local.x);
            float tz = Mathf.InverseLerp(m_sidewalkTerrainZ[z], m_sidewalkTerrainZ[z+1], local.z);
            int i = z*m_sidewalkTerrainX.Count+x;
            float h00=m_sidewalkTerrainHeights[i], h10=m_sidewalkTerrainHeights[i+1];
            float h01=m_sidewalkTerrainHeights[i+m_sidewalkTerrainX.Count], h11=m_sidewalkTerrainHeights[i+m_sidewalkTerrainX.Count+1];
            // Same diagonal and barycentric interpolation as ContinuousTerrain's triangles.
            point.y = (tx > tz ? h00+(h10-h00)*tx+(h11-h10)*tz :
                h00+(h11-h01)*tx+(h01-h00)*tz) + m_sidewalkSurfaceOffset;
        }

        private static int FindInterval(List<float> axis, float value)
        {
            int index = axis.BinarySearch(value);
            if (index < 0) index = ~index-1;
            return Mathf.Clamp(index, 0, axis.Count-2);
        }

        private void BeginSidewalkDetail()
        {
            m_sidewalkTemplates.Clear();
            m_sidewalkChunks.Clear();
            m_sidewalkHeights.Clear();
            m_activeSidewalkDetail = m_selectedRegion != null ? m_selectedRegion.Sidewalks : null;
            // Region assets select the detailed kit; other regions retain the legacy path.
            if (m_activeSidewalkDetail == null ||
                m_activeSidewalkDetail.ChunkPrefab == null || m_activeSidewalkDetail.StraightPrefab == null)
                m_activeSidewalkDetail = null;
        }

        private void AddDetailedSidewalk(Vector3 first, Vector3 second, Vector3 third, Vector3 fourth,
            int pieceIndex, bool corner, bool rampStart, bool rampEnd)
        {
            var settings = m_activeSidewalkDetail;
            float length = Mathf.Max(Vector3.ProjectOnPlane(second-first, Vector3.up).magnitude,
                Vector3.ProjectOnPlane(third-fourth, Vector3.up).magnitude);
            int count = corner ? 1 : Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.5f, settings.SlabLength)));
            for (int slab = 0; slab < count; slab++)
            {
                uint hash = unchecked((uint)(CurrentSeed * 397 ^ pieceIndex * 73856093 ^ slab * 19349663));
                hash ^= hash >> 16;
                bool ramp = (slab == 0 && rampStart) || (slab == count-1 && rampEnd);
                GameObject prefab = corner ? settings.CornerPrefab : ramp ? settings.RampPrefab :
                    hash % 37 == 0 ? settings.UtilityPrefab : hash % 9 == 0 ? settings.WornPrefab : settings.StraightPrefab;
                if (prefab == null) prefab = settings.StraightPrefab;
                if (!m_sidewalkTemplates.TryGetValue(prefab, out var template))
                {
                    // Read each saved module once; no module GameObjects are created per slab.
                    Mesh mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
                    template = new SidewalkTemplate { Vertices = mesh.vertices, Colours = mesh.colors, Triangles = mesh.triangles };
                    m_sidewalkTemplates.Add(prefab, template);
                }
                float start = slab / (float)count, end = (slab+1f) / count;
                Vector3 centre = Vector3.Lerp((first+fourth)*0.5f, (second+third)*0.5f, (start+end)*0.5f);
                Vector3 localCentre = m_sidewalksRoot.InverseTransformPoint(centre);
                var key = new Vector2Int(Mathf.FloorToInt(localCentre.x / Mathf.Max(10, settings.ChunkSize)),
                    Mathf.FloorToInt(localCentre.z / Mathf.Max(10, settings.ChunkSize)));
                if (!m_sidewalkChunks.TryGetValue(key, out var chunk))
                {
                    chunk = new SidewalkChunkData();
                    m_sidewalkChunks.Add(key, chunk);
                }
                int offset = chunk.Vertices.Count;
                float tone = 1 + ((hash % 101) / 50f - 1) * settings.ToneVariation;
                bool reverse = ramp && slab == count-1 && rampEnd;
                if(m_sidewalkMappedVertices.Length<template.Vertices.Length)
                    m_sidewalkMappedVertices=new SidewalkClipVertex[template.Vertices.Length];
                int mappedIndex=0;
                foreach (Vector3 vertex in template.Vertices)
                {
                    float x = reverse ? 1-vertex.x : vertex.x;
                    float t = Mathf.Lerp(start, end, x);
                    Vector3 point = Vector3.Lerp(Vector3.Lerp(first, second, t), Vector3.Lerp(fourth, third, t), vertex.z);
                    Vector3 map=WorldToMapLocal(point)/m_roadTileSize;map.y=vertex.y;
                    m_sidewalkMappedVertices[mappedIndex++].Position=map;
                    var sampleKey = new Vector2Int(Mathf.RoundToInt(point.x*10000), Mathf.RoundToInt(point.z*10000));
                    if (!m_sidewalkHeights.TryGetValue(sampleKey, out float height))
                    {
                        SampleDetailedSidewalkHeight(ref point);
                        height = point.y;
                        m_sidewalkHeights.Add(sampleKey, height);
                    }
                    point.y = height + vertex.y;
                    chunk.Vertices.Add(m_sidewalksRoot.InverseTransformPoint(point));
                }
                for (int i = 0; i < template.Vertices.Length; i++)
                {
                    Color colour = template.Colours.Length == template.Vertices.Length ? template.Colours[i] : Color.white;
                    colour.r *= tone; colour.g *= tone; colour.b *= tone;
                    chunk.Colours.Add(colour);
                    m_sidewalkMappedVertices[i].Colour=colour;
                }
                for (int i = 0; i < template.Triangles.Length; i += 3)
                {
                    // The footprint's X/Z basis reflects the saved Unity X/Z mesh.
                    int a=template.Triangles[i],b=template.Triangles[i+(reverse?1:2)],c=template.Triangles[i+(reverse?2:1)];
                    AddConformingSidewalkTriangle(chunk,offset+a,offset+b,offset+c,
                        m_sidewalkMappedVertices[a],m_sidewalkMappedVertices[b],m_sidewalkMappedVertices[c]);
                }
            }
        }

        private IEnumerator FinishSidewalkDetail(Stopwatch frameBudget)
        {
            if (m_activeSidewalkDetail == null) yield break;
            foreach (var entry in m_sidewalkChunks)
            {
                if (GenerationBudgetSpent(frameBudget))
                {
                    yield return null;
                    frameBudget.Restart();
                }
                var chunk = entry.Value;
                // Clipped faces can leave unused template corners. Compact those out
                // before uploading, while retaining the bevels' separate normals.
                var remap = new int[chunk.Vertices.Count];
                System.Array.Fill(remap, -1);
                var usedVertices = new List<Vector3>(chunk.Vertices.Count);
                var usedColours = new List<Color>(chunk.Colours.Count);
                for (int i=0;i<chunk.Triangles.Count;i++)
                {
                    int original=chunk.Triangles[i];
                    if(remap[original]<0)
                    {
                        remap[original]=usedVertices.Count;
                        usedVertices.Add(chunk.Vertices[original]);usedColours.Add(chunk.Colours[original]);
                    }
                    chunk.Triangles[i]=remap[original];
                }
                GameObject instance = Instantiate(m_activeSidewalkDetail.ChunkPrefab, m_sidewalksRoot, false);
                instance.name = $"SidewalkChunk_{entry.Key.x}_{entry.Key.y}";
                var mesh = new Mesh { name = instance.name,
                    indexFormat = usedVertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(usedVertices); mesh.SetColors(usedColours); mesh.SetTriangles(chunk.Triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                instance.GetComponent<MeshFilter>().sharedMesh = mesh;
                instance.GetComponent<GeneratedTerrainMesh>().Initialise(mesh, null);
            }
            // No per-frame sidewalk work or retained CPU template/height copies.
            m_sidewalkChunks.Clear(); m_sidewalkTemplates.Clear(); m_sidewalkHeights.Clear();
            m_activeSidewalkDetail = null;
        }
    }
}
