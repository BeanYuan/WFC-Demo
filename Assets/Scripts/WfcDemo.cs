using System.Collections.Generic;
using UnityEngine;

public enum Paint { Green, Sand, Gray, Dark, Blue, White, Wood, Yellow, Red }

public class WfcDemo : MonoBehaviour
{
    public Material[] Colors;
    public Camera View;
    public int Seed = 17;
    public bool Indoors;
    Transform world, trail;
    Island island;
    Apartment apartment;
    int routeIndex;
    float angle = -22, zoom = 1;

    void Start()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-interior") >= 0) Indoors = true;
        Generate();
    }

    public void Generate()
    {
        Remove(world);
        world = new GameObject("Demo").transform;
        world.SetParent(transform);
        trail = null; routeIndex = 0;
        if (Indoors)
        {
            apartment = Apartment.Generate(Seed);
            DrawApartment();
        }
        else
        {
            island = Island.Generate(Seed);
            DrawIsland();
            DrawRoute();
        }
        CameraPosition();
        Debug.Log((Indoors ? "Interior" : "Island") + " ready, seed " + Seed);
    }

    void Remove(Transform obj)
    {
        if (obj == null) return;
        obj.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(obj.gameObject); else DestroyImmediate(obj.gameObject);
    }

    Transform Shape(PrimitiveType type, Vector3 pos, Vector3 size, Paint paint, Transform parent = null)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.transform.SetParent(parent == null ? world : parent);
        obj.transform.position = pos;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = Colors[(int)paint];
        return obj.transform;
    }

    Vector3 Surface(int i) => new Vector3(island.Cells[i].x * 2.2f, island.Height[i], island.Cells[i].y * 1.65f);

    void DrawIsland()
    {
        Shape(PrimitiveType.Cube, new Vector3(0, -.18f, 0), new Vector3(48, .3f, 39), Paint.Blue);
        for (int i = 0; i < island.Cells.Length; i++)
        {
            int h = island.Height[i];
            var top = Surface(i);
            Paint color = h == 1 ? Paint.Sand : Paint.Green;
            var center = new Vector3(top.x, h / 2f, top.z);
            Shape(PrimitiveType.Cube, center, new Vector3(2.2f, h, 1.65f), color);
        }
    }

    void DrawRoute()
    {
        Remove(trail);
        trail = new GameObject("Route").transform; trail.SetParent(world);
        var route = island.Routes[routeIndex];
        var points = new List<Vector3> { Surface(route[0]) + Vector3.up * .08f };
        for (int i = 1; i < route.Count; i++)
        {
            var a = Surface(route[i - 1]); var b = Surface(route[i]);
            var edge = (a + b) / 2; edge.y = Mathf.Max(a.y, b.y);
            points.Add(edge + Vector3.up * .08f);
            points.Add(b + Vector3.up * .08f);
        }
        for (int i = 1; i < points.Count; i++)
        {
            var step = points[i] - points[i - 1];
            var plank = Shape(PrimitiveType.Cube, (points[i] + points[i - 1]) / 2, new Vector3(.40f, .075f, step.magnitude), Paint.Yellow, trail);
            plank.rotation = Quaternion.LookRotation(step);
        }
        Shape(PrimitiveType.Sphere, points[0] + Vector3.up * .25f, Vector3.one * .45f, Paint.Red, trail);
        Shape(PrimitiveType.Cylinder, points[points.Count - 1] + Vector3.up * .37f, new Vector3(.20f, .37f, .20f), Paint.Red, trail);
    }

    void DrawApartment()
    {
        foreach (var room in apartment.Rooms)
        {
            var r = room.Bounds;
            var center = new Vector3(r.center.x, -.08f, r.center.y);
            Paint color = room.Use == Apartment.Use.Bath ? Paint.Blue : room.Use == Apartment.Use.Kitchen ? Paint.Gray : Paint.Sand;
            Shape(PrimitiveType.Cube, center, new Vector3(r.width, .16f, r.height), color);
        }
        foreach (var cell in apartment.Floor)
        {
            foreach (var dir in Island.Directions)
            {
                var next = cell.Key + dir;
                if (apartment.Floor.TryGetValue(next, out var other) && (int)other <= (int)cell.Value) continue;
                if (apartment.Doors.Contains((cell.Key, next))) continue;
                var wall = new Vector3(cell.Key.x + .5f + dir.x * .5f, .28f, cell.Key.y + .5f + dir.y * .5f);
                Shape(PrimitiveType.Cube, wall, dir.x == 0 ? new Vector3(1, .56f, .10f) : new Vector3(.10f, .56f, 1), Paint.White);
            }
        }
        var entry = (Vector2)(apartment.Entry + apartment.OutsideEntry) / 2 + Vector2.one * .5f;
        Shape(PrimitiveType.Cube, new Vector3(entry.x, .02f, entry.y), new Vector3(.65f, .04f, .65f), Paint.Yellow);
        foreach (var item in apartment.Items) DrawPiece(item);
    }

    void DrawPiece(Apartment.Item item)
    {
        var r = item.Bounds;
        var center = new Vector3(r.center.x, 0, r.center.y);
        var facing = new Vector3(item.Facing.x, 0, item.Facing.y);
        var kind = item.Kind;
        float width = r.width - .15f, depth = r.height - .15f;
        void Block(Vector3 at, float w, float h, float d, Paint color)
        {
            Shape(PrimitiveType.Cube, at + Vector3.up * h / 2, new Vector3(w, h, d), color);
        }
        if (kind == Apartment.Piece.Sofa || kind == Apartment.Piece.Bed)
        {
            Paint color = kind == Apartment.Piece.Bed ? Paint.Blue : Paint.Green;
            Block(center, width, .43f, depth, color);
            float length = facing.x != 0 ? width : depth;
            var back = center - facing * (length / 2 - .18f) + Vector3.up * .43f;
            Block(back, facing.x != 0 ? .36f : width, kind == Apartment.Piece.Bed ? .16f : .42f, facing.z != 0 ? .36f : depth, kind == Apartment.Piece.Bed ? Paint.White : color);
        }
        else if (kind == Apartment.Piece.CoffeeTable || kind == Apartment.Piece.DiningTable)
        {
            Block(center, width * .55f, .48f, depth * .55f, Paint.Wood);
            Block(center + Vector3.up * .48f, width, .12f, depth, Paint.Wood);
        }
        else if (kind == Apartment.Piece.Toilet || kind == Apartment.Piece.Basin)
        {
            float h = kind == Apartment.Piece.Toilet ? .42f : .72f;
            Shape(PrimitiveType.Cylinder, center + Vector3.up * h / 2, new Vector3(.74f, h / 2, .74f), Paint.White);
            Shape(PrimitiveType.Cylinder, center + Vector3.up * (h + .012f), new Vector3(.43f, .012f, .43f), Paint.Blue);
            if (kind == Apartment.Piece.Toilet)
                Block(center - facing * .37f, facing.x == 0 ? .68f : .18f, .78f, facing.z == 0 ? .68f : .18f, Paint.White);
        }
        else
        {
            Block(center, width, kind == Apartment.Piece.Wardrobe ? 1.45f : .8f, depth, kind == Apartment.Piece.Wardrobe ? Paint.Wood : Paint.Dark);
        }
    }

    void CameraPosition()
    {
        var center = Indoors ? new Vector3(6, .4f, 6) : new Vector3(0, 3, 0);
        var rotation = Quaternion.Euler(Indoors ? 54 : 39, angle, 0);
        View.transform.SetPositionAndRotation(center - rotation * Vector3.forward * 55, rotation);
        View.orthographic = true;
        View.orthographicSize = (Indoors ? 9f : 16f) * zoom * Mathf.Max(1, 1.4f / View.aspect);
    }

    void Update()
    {
        if (Input.GetMouseButton(1)) angle += Input.GetAxis("Mouse X") * 3;
        zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * .07f, .55f, 1.5f);
        CameraPosition();
        if (Input.GetKeyDown(KeyCode.R)) { Seed = unchecked(Seed + 1); Generate(); }
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
    }

    void OnGUI()
    {
        float scale = Mathf.Clamp(Screen.width / 1150f, .65f, 1.35f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUILayout.BeginArea(new Rect(10, 10, 850, 85));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(Indoors ? "Switch to Island" : "Switch to Interior")) { Indoors = !Indoors; zoom = 1; Generate(); }
        if (GUILayout.Button("Regenerate")) { Seed = unchecked(Seed + 1); Generate(); }
        if (!Indoors && island != null)
        {
            if (GUILayout.Button("Route " + (routeIndex + 1) + " / " + island.Routes.Count)) { routeIndex = (routeIndex + 1) % island.Routes.Count; DrawRoute(); }
        }
        GUILayout.Label((Indoors ? "Interior" : "Island") + "   Seed " + Seed);
        GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.EndArea();
    }
}
