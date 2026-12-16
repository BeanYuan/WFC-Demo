using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Smooth terraces from the height grid: each level's footprint is blurred and traced with marching squares.
// UV x is the distance below the top of the cliff, read by the terrain shader for the grass lip and creases.
public static class Contours
{
    public const float Bevel = .22f;
    const int SamplesX = 8, SamplesZ = 6;
    const float Step = Island.TileWidth / SamplesX;
    const int Pad = 4;

    sealed class Builder
    {
        readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        public readonly Dictionary<long, int> Shared = new Dictionary<long, int>();

        public int Add(Vector3 position, Vector3 normal, float below)
        {
            vertices.Add(position); normals.Add(normal); uvs.Add(new Vector2(below, 0));
            return vertices.Count - 1;
        }

        public void Triangle(int a, int b, int c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) < 0) (b, c) = (c, b);
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }

    // Merge: 0 for a terrace edge, 1 where the next level stands right behind and the wall carries on as one cliff.
    struct Point { public Vector2 Position, Normal; public long Key; public bool Crossing, Exit; public float Top, Merge; }

    public static void Build(Island island, out Mesh sand, out Mesh grass)
    {
        var heightOf = new Dictionary<Vector2Int, int>();
        Vector2Int min = island.Cells[0], max = island.Cells[0];
        for (int c = 0; c < island.Cells.Length; c++)
        {
            heightOf[island.Cells[c]] = island.Height[c];
            min = Vector2Int.Min(min, island.Cells[c]); max = Vector2Int.Max(max, island.Cells[c]);
        }
        int peak = island.Height[island.Peak];
        float x0 = (min.x - .5f) * Island.TileWidth - Pad * Step, z0 = (min.y - .5f) * Island.TileDepth - Pad * Step;
        int w = (max.x - min.x + 1) * SamplesX + 2 * Pad, h = (max.y - min.y + 1) * SamplesZ + 2 * Pad;
        Vector2 Node(int i, int j) => new Vector2(x0 + (i + .5f) * Step, z0 + (j + .5f) * Step);
        var fields = new float[peak + 2][];
        for (int level = 1; level <= peak; level++)
        {
            var f = fields[level] = new float[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    var p = Node(i, j);
                    var cell = new Vector2Int(Mathf.RoundToInt(p.x / Island.TileWidth), Mathf.RoundToInt(p.y / Island.TileDepth));
                    f[j * w + i] = heightOf.TryGetValue(cell, out int height) && height >= level ? 1 : 0;
                }
            Blur(f, w, h, 2);
        }
        float Sample(float[] f, Vector2 p)
        {
            float u = (p.x - x0) / Step - .5f, v = (p.y - z0) / Step - .5f;
            int i = (int)u, j = (int)v; u -= i; v -= j;
            return Mathf.Lerp(Mathf.Lerp(f[j * w + i], f[j * w + i + 1], u), Mathf.Lerp(f[(j + 1) * w + i], f[(j + 1) * w + i + 1], u), v);
        }
        float Merge(int level, Vector2 p) => level == peak ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .35f, Sample(fields[level + 1], p)));
        int CliffTop(int level, Vector2 p) { while (Merge(level, p) > 0) level++; return level; }

        var builders = new[] { new Builder(), new Builder() };
        var corner = new Vector2Int[4];
        var points = new List<Point>(8);
        for (int level = 1; level <= peak; level++)
        {
            float[] field = fields[level], above = fields[level + 1];
            var builder = builders[level == 1 ? 0 : 1];
            builder.Shared.Clear();
            Vector2 Gradient(int i, int j) => new Vector2(field[j * w + i + 1] - field[j * w + i - 1], field[(j + 1) * w + i] - field[(j - 1) * w + i]);
            for (int j = 1; j < h - 2; j++)
                for (int i = 1; i < w - 2; i++)
                {
                    corner[0] = new Vector2Int(i, j); corner[1] = new Vector2Int(i + 1, j);
                    corner[2] = new Vector2Int(i + 1, j + 1); corner[3] = new Vector2Int(i, j + 1);
                    int inside = 0, covered = 0;
                    foreach (var c in corner)
                    {
                        if (field[c.y * w + c.x] >= .5f) inside++;
                        if (above != null && above[c.y * w + c.x] >= .5f) covered++;
                    }
                    if (inside == 0 || covered == 4) continue;
                    points.Clear();
                    for (int q = 0; q < 4; q++)
                    {
                        Vector2Int a = corner[q], b = corner[(q + 1) % 4];
                        float fa = field[a.y * w + a.x], fb = field[b.y * w + b.x];
                        if (fa >= .5f) points.Add(new Point { Position = Node(a.x, a.y), Key = (long)(a.y * w + a.x) * 3 });
                        if (fa >= .5f == fb >= .5f) continue;
                        float t = (.5f - fa) / (fb - fa);
                        var p = Vector2.Lerp(Node(a.x, a.y), Node(b.x, b.y), t);
                        float merge = Merge(level, p);
                        points.Add(new Point
                        {
                            Position = p, Normal = -Vector2.Lerp(Gradient(a.x, a.y), Gradient(b.x, b.y), t).normalized,
                            Crossing = true, Exit = fa >= .5f, Merge = merge, Top = Mathf.Lerp(level, CliffTop(level, p), merge),
                            Key = (long)(Mathf.Min(a.y, b.y) * w + Mathf.Min(a.x, b.x)) * 3 + (a.y == b.y ? 1 : 2)
                        });
                    }
                    Cap(builder, points, level);
                    for (int p = 0; p < points.Count; p++)
                    {
                        if (!points[p].Exit) continue;
                        int n = (p + 1) % points.Count;
                        while (!points[n].Crossing) n = (n + 1) % points.Count;
                        Wall(builder, points[p], points[n], level, level == 1 ? -.3f : level - 1 - Bevel);
                    }
                }
        }
        sand = builders[0].ToMesh("Beach");
        grass = builders[1].ToMesh("Terraces");
    }

    // One cell for the step-by-step stages: a rounded column, pivot at the base.
    public static Mesh Tile(float height)
    {
        const float x = .86f, z = .585f, r = .16f;
        var builder = new Builder();
        var rim = new List<Point>();
        for (int k = 0; k < 20; k++)
        {
            int c = k / 5;
            var n = new Vector2(Mathf.Cos((c + k % 5 / 4f) * Mathf.PI / 2), Mathf.Sin((c + k % 5 / 4f) * Mathf.PI / 2));
            var centre = new Vector2(c == 0 || c == 3 ? x - r : r - x, c < 2 ? z - r : r - z);
            rim.Add(new Point { Position = centre + n * r, Normal = n, Key = k, Top = height });
        }
        for (int k = 0; k < rim.Count; k++) Wall(builder, rim[k], rim[(k + 1) % rim.Count], height, 0);
        Cap(builder, rim, height);
        return builder.ToMesh("Tile " + Mathf.RoundToInt(height * 100));
    }

    static void Cap(Builder builder, List<Point> points, float level)
    {
        var index = new int[points.Count];
        for (int p = 0; p < points.Count; p++)
            if (!builder.Shared.TryGetValue(points[p].Key, out index[p]))
                builder.Shared[points[p].Key] = index[p] = builder.Add(new Vector3(points[p].Position.x, level, points[p].Position.y),
                    Vector3.up, points[p].Crossing ? points[p].Top - level : 0);
        for (int p = 1; p < points.Count - 1; p++) builder.Triangle(index[0], index[p], index[p + 1], Vector3.up);
    }

    // Wall from bottom up to the lip, then a rounded lip in to the cap; merged points run the wall straight up instead.
    static void Wall(Builder builder, Point a, Point b, float level, float bottom)
    {
        var wall = new int[4];
        var lip = new int[4];
        void Side(Point p, int at)
        {
            var n = new Vector3(p.Normal.x, 0, p.Normal.y);
            var foot = new Vector3(p.Position.x, 0, p.Position.y) + n * Bevel;
            float shoulder = level - Bevel * (1 - p.Merge);
            wall[at] = builder.Add(foot + Vector3.up * bottom, n, p.Top - bottom);
            wall[at + 1] = builder.Add(foot + Vector3.up * shoulder, n, p.Top - shoulder);
            lip[at] = builder.Add(foot + Vector3.up * shoulder, Vector3.Slerp((n + Vector3.up * .3f).normalized, n, p.Merge), p.Top - shoulder);
            lip[at + 1] = builder.Add(new Vector3(p.Position.x, level, p.Position.y), Vector3.Slerp((n * .45f + Vector3.up).normalized, n, p.Merge), p.Top - level);
        }
        Side(a, 0);
        Side(b, 2);
        var facing = new Vector3(a.Normal.x + b.Normal.x, 0, a.Normal.y + b.Normal.y);
        builder.Triangle(wall[0], wall[1], wall[3], facing); builder.Triangle(wall[0], wall[3], wall[2], facing);
        builder.Triangle(lip[0], lip[1], lip[3], facing + Vector3.up * 2); builder.Triangle(lip[0], lip[3], lip[2], facing + Vector3.up * 2);
    }

    // Two passes of a separable box blur.
    public static void Blur(float[] field, int w, int h, int radius)
    {
        var scratch = new float[field.Length];
        for (int pass = 0; pass < 4; pass++)
        {
            bool across = pass % 2 == 0;
            float[] from = across ? field : scratch, to = across ? scratch : field;
            int length = across ? w : h, lines = across ? h : w;
            for (int line = 0; line < lines; line++)
            {
                int Index(int k) => across ? line * w + Mathf.Clamp(k, 0, length - 1) : Mathf.Clamp(k, 0, length - 1) * w + line;
                float sum = 0;
                for (int k = -radius; k <= radius; k++) sum += from[Index(k)];
                for (int k = 0; k < length; k++)
                {
                    to[Index(k)] = sum / (2 * radius + 1);
                    sum += from[Index(k + radius + 1)] - from[Index(k - radius)];
                }
            }
        }
    }
}
