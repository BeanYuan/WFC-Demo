using System.Collections.Generic;
using UnityEngine;

// Pivots at the base, so props stand on a tile top.
public static class Meshes
{
    static Mesh pine, roof;
    static readonly Dictionary<int, Mesh> tiles = new Dictionary<int, Mesh>();

    public static Mesh Tile(float height)
    {
        int key = Mathf.RoundToInt(height * 100);
        if (!tiles.TryGetValue(key, out var mesh) || mesh == null) tiles[key] = mesh = Contours.Tile(height);
        return mesh;
    }

    // Six-sided cone.
    public static Mesh Pine
    {
        get
        {
            if (pine != null) return pine;
            var verts = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                var p0 = new Vector3(Mathf.Cos(i * Mathf.PI / 3), 0, Mathf.Sin(i * Mathf.PI / 3)) * .5f;
                var p1 = new Vector3(Mathf.Cos((i + 1) * Mathf.PI / 3), 0, Mathf.Sin((i + 1) * Mathf.PI / 3)) * .5f;
                verts.AddRange(new[] { p0, Vector3.up, p1, Vector3.zero, p0, p1 });
            }
            return pine = Build("Pine", verts.ToArray());
        }
    }

    // Gable roof, ridge along x.
    public static Mesh Roof
    {
        get
        {
            if (roof != null) return roof;
            Vector3 a = new Vector3(-.5f, 0, -.5f), b = new Vector3(.5f, 0, -.5f), c = new Vector3(.5f, 0, .5f), d = new Vector3(-.5f, 0, .5f);
            Vector3 r0 = new Vector3(-.5f, 1, 0), r1 = new Vector3(.5f, 1, 0);
            return roof = Build("Roof", new[] { a, r0, r1, a, r1, b, c, r1, r0, c, r0, d, d, r0, a, b, r1, c, a, b, c, a, c, d });
        }
    }

    static Mesh Build(string name, Vector3[] verts)
    {
        var tris = new int[verts.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = i;
        var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, vertices = verts, triangles = tris };
        mesh.RecalculateNormals();
        return mesh;
    }
}
