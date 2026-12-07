using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public struct FieldSource
{
    public Vector3 center;
    public Vector3 velocity;
    public float radius;
    public Color color;
}

public sealed class IsoSurface
{
    // All cubes use the same body diagonal so neighbors agree on shared faces.
    static readonly int[,] Tets =
    {
        {0, 1, 3, 7}, {0, 3, 2, 7}, {0, 2, 6, 7},
        {0, 6, 4, 7}, {0, 4, 5, 7}, {0, 5, 1, 7}
    };
    readonly int side;
    readonly float extent;
    readonly Vector3[] points;
    readonly float[] values;
    readonly int[] cube = new int[8];
    readonly int[] inside = new int[4];
    readonly int[] outside = new int[4];
    readonly Dictionary<ulong, int> crossing = new Dictionary<ulong, int>(18000);
    readonly List<Vector3> vertices = new List<Vector3>(18000);
    readonly List<Vector3> normals = new List<Vector3>(18000);
    readonly List<Color> colors = new List<Color>(18000);
    readonly List<int> triangles = new List<int>(54000);
    readonly List<int> lines = new List<int>(54000);
    readonly HashSet<ulong> edges = new HashSet<ulong>();
    IReadOnlyList<FieldSource> sources;
    float level;

    public int TriangleCount => triangles.Count / 3;

    public IsoSurface(int cells, float extent)
    {
        side = cells + 1;
        this.extent = extent;
        points = new Vector3[side * side * side];
        values = new float[points.Length];
        float step = 2 * extent / cells;
        for (int z = 0; z < side; z++)
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    points[Offset(x,y,z)] = new Vector3(x*step-extent,y*step-extent,z*step-extent);
    }

    int Offset(int x,int y,int z) => x + side*(y + side*z);

    float Sample(Vector3 p)
    {
        float field = 0f;
        for (int i = 0; i < sources.Count; i++)
        {
            FieldSource ball = sources[i];
            float u = 1 - (p - ball.center).sqrMagnitude / (ball.radius * ball.radius);
            if (u > 0) field += u*u*u;
        }
        return field;
    }

    void Appearance(Vector3 p, out Vector3 normal, out Color tint)
    {
        normal = Vector3.zero;
        tint = Color.clear;
        float total = 0f;
        for (int i = 0; i < sources.Count; i++)
        {
            FieldSource ball = sources[i];
            Vector3 delta = p - ball.center;
            float rr = ball.radius * ball.radius;
            float u = 1 - delta.sqrMagnitude / rr;
            if (u <= 0) continue;
            normal += delta * (u*u / rr); // Outward direction is minus the gradient.
            float weight = u*u*u;
            tint += ball.color * weight;
            total += weight;
        }
        normal.Normalize();
        tint = total > 0 ? tint / total : Color.white;
        tint.a = 1;
    }

    static ulong EdgeKey(int a, int b) =>
        ((ulong)(uint)Mathf.Min(a,b) << 32) | (uint)Mathf.Max(a,b);

    int Intersect(int a, int b)
    {
        ulong id = EdgeKey(a,b);
        if (crossing.TryGetValue(id,out int cached)) return cached;
        float t = (level - values[a]) / (values[b] - values[a]);
        Vector3 p = Vector3.LerpUnclamped(points[a],points[b],t);
        int next = vertices.Count;
        vertices.Add(p);
        Appearance(p,out Vector3 normal,out Color color);
        normals.Add(normal);
        colors.Add(color);
        crossing.Add(id,next);
        return next;
    }

    void AddTriangle(int a, int b, int c)
    {
        Vector3 face = Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
        if (face.sqrMagnitude < 1e-14f) return;
        if (Vector3.Dot(face,normals[a]+normals[b]+normals[c]) < 0)
            (b,c) = (c,b);
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    void CutTet(int row)
    {
        int ni = 0, no = 0;
        for (int j=0; j<4; j++)
        {
            int index = cube[Tets[row,j]];
            if (values[index] >= level) inside[ni++] = index;
            else outside[no++] = index;
        }
        if (ni == 0 || no == 0) return;
        if (ni == 2)
        {
            int a = Intersect(inside[0],outside[0]), b = Intersect(inside[0],outside[1]);
            int c = Intersect(inside[1],outside[0]), d = Intersect(inside[1],outside[1]);
            AddTriangle(a,b,d);
            AddTriangle(a,d,c);
            return;
        }
        int solo = ni == 1 ? inside[0] : outside[0];
        int[] other = ni == 1 ? outside : inside;
        AddTriangle(Intersect(solo,other[0]),Intersect(solo,other[1]),Intersect(solo,other[2]));
    }

    void AddLine(int a,int b)
    {
        if (!edges.Add(EdgeKey(a,b))) return;
        lines.Add(a);
        lines.Add(b);
    }

    public void Rebuild(Mesh mesh, IReadOnlyList<FieldSource> balls, float isoLevel, bool wire)
    {
        sources = balls;
        level = isoLevel;
        vertices.Clear();
        normals.Clear();
        colors.Clear();
        triangles.Clear();
        crossing.Clear();
        for (int i=0; i<points.Length; i++) values[i] = Sample(points[i]);
        for (int z=0; z<side-1; z++)
            for (int y=0; y<side-1; y++)
                for (int x=0; x<side-1; x++)
                {
                    int count = 0;
                    for (int corner=0; corner<8; corner++)
                    {
                        int index=Offset(x+(corner&1),y+((corner>>1)&1),z+((corner>>2)&1));
                        cube[corner]=index;
                        if (values[index] >= level) count++;
                    }
                    if (count == 0 || count == 8) continue;
                    for (int j=0;j<6;j++) CutTet(j);
                }
        mesh.Clear();
        mesh.indexFormat=IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        if (wire)
        {
            edges.Clear();
            lines.Clear();
            for (int i=0; i<triangles.Count; i+=3)
            {
                AddLine(triangles[i],triangles[i+1]);
                AddLine(triangles[i+1],triangles[i+2]);
                AddLine(triangles[i+2],triangles[i]);
            }
            mesh.SetIndices(lines,MeshTopology.Lines,0,false);
        }
        else mesh.SetTriangles(triangles,0,false);
        mesh.bounds = new Bounds(Vector3.zero,Vector3.one*(2*extent));
    }
}

