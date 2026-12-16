using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Same order as Look.Palette.
public enum Paint { Green, Sand, Gray, Dark, Blue, White, Wood, Yellow, Red, Pine, Roof }

// Draws the generator output and steps through it with Back/Next.
// Island stages: 0 coast, 1 trails, 2 first wave, 3 half wave, 4 terrain, 5 endpoints, 6 east, 7 west, 8 both.
public class WfcDemo : MonoBehaviour
{
    public Camera View;
    public int Seed = 17;
    public bool Indoors;
    Transform world, trail, decor, cells, terraces;
    Material[] paints;
    Island island;
    Apartment apartment;
    Transform[] tiles;
    int fixedTiles;
    public int Stage { get; private set; }
    int RoomsStage => apartment.LayoutSteps.Count + 1;
    public int LastStage => Indoors ? RoomsStage + apartment.Items.Count + 2 : 8;
    static readonly string[] StageNames = { "Coastline", "East and west approaches", "Initial height constraints",
        "WFC in progress", "Completed terrain", "Two coastal entries and one summit" };
    float angle = -22, zoom = 1;

    void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Application.targetFrameRate = 30;
#else
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-interior") >= 0) Indoors = true;
#endif
        Generate();
    }

    public void Generate()
    {
        paints = Look.Paints(Indoors);
        Look.Environment(View, Indoors);
        if (Indoors)
        {
            apartment = Apartment.Generate(Seed, true);
        }
        else
        {
            island = Island.Generate(Seed, true);
            ResetWorld();
            DrawIsland();
        }
        ShowStage(0);
        CameraPosition();
        Debug.Log((Indoors ? "Interior" : "Island") + " ready, seed " + Seed);
    }

    void ResetWorld()
    {
        if (terraces != null && Application.isPlaying)
            foreach (var part in terraces.GetComponentsInChildren<MeshFilter>(true))
                Destroy(part.sharedMesh);
        Remove(world);
        world = new GameObject("Demo").transform;
        world.SetParent(transform);
        trail = null;
        decor = null;
        cells = terraces = null;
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
        obj.GetComponent<Renderer>().sharedMaterial = paints[(int)paint];
        return obj.transform;
    }

    Transform Prop(Mesh mesh, Vector3 pos, Vector3 size, float yaw, Paint paint, Transform parent)
    {
        var obj = new GameObject(mesh.name);
        obj.transform.SetParent(parent);
        obj.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        obj.transform.localScale = size;
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial = paints[(int)paint];
        return obj.transform;
    }

    Transform Group(string name)
    {
        var group = new GameObject(name).transform;
        group.SetParent(world);
        return group;
    }

    // Top centre of cell i.
    Vector3 Surface(int i) => new Vector3(island.Cells[i].x * Island.TileWidth, island.Height[i], island.Cells[i].y * Island.TileDepth);

    void DrawIsland()
    {
        var sea = Shape(PrimitiveType.Quad, Vector3.zero, new Vector3(900, 900, 1), Paint.Blue);
        sea.rotation = Quaternion.Euler(90, 0, 0);
        sea.GetComponent<Renderer>().sharedMaterial = Look.SeaMaterial(island);
        sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cells = Group("Cells");
        tiles = new Transform[island.Cells.Length];
        for (int i = 0; i < tiles.Length; i++)
            tiles[i] = Prop(Meshes.Tile(1), Vector3.zero, Vector3.one, 0, Paint.Sand, cells);
        terraces = Group("Terraces");
        Contours.Build(island, out var beach, out var slopes);
        Prop(beach, Vector3.zero, Vector3.one, 0, Paint.Sand, terraces);
        Prop(slopes, Vector3.zero, Vector3.one, 0, Paint.Green, terraces);
        decor = Group("Decor");
        DrawDecor();
    }

    // Own RNG, so decor never changes the terrain.
    void DrawDecor()
    {
        var rng = new System.Random(Seed * 7919 + 3);
        var onRoute = new HashSet<int>();
        foreach (var route in island.Routes) onRoute.UnionWith(route);
        int peak = island.Height[island.Peak];
        var homes = new List<int>();
        var near = new List<int>();
        for (int i = 0; i < island.Cells.Length; i++)
            if (!onRoute.Contains(i) && i != island.Peak && island.Height[i] >= peak - 6 && island.Neighbors[i].Length == 4) near.Add(i);
        foreach (int i in near.OrderByDescending(i => island.Height[i]).ThenBy(i => rng.Next()).ToList())
        {
            if (homes.Count == 3) break;
            if (homes.Exists(j => (island.Cells[j] - island.Cells[i]).sqrMagnitude < 5)) continue;
            homes.Add(i);
            var top = Surface(i);
            float yaw = rng.Next(2) * 90;
            var size = rng.Next(2) == 0 ? new Vector3(1.9f, 1.15f, 1.3f) : new Vector3(1.35f, 1.5f, 1.3f);
            Shape(PrimitiveType.Cube, top + Vector3.up * size.y / 2, size, Paint.White, decor).rotation = Quaternion.Euler(0, yaw, 0);
            Prop(Meshes.Roof, top + Vector3.up * size.y, new Vector3(size.x + .18f, .8f, size.z + .2f), yaw, Paint.Roof, decor);
        }

        float ox = (float)rng.NextDouble() * 50, oz = (float)rng.NextDouble() * 50;
        for (int i = 0; i < island.Cells.Length; i++)
        {
            int h = island.Height[i];
            if (h < 2 || h > peak - 2 || onRoute.Contains(i) || homes.Contains(i)) continue;
            var cell = island.Cells[i];
            float clump = Mathf.PerlinNoise(cell.x * .22f + ox, cell.y * .22f + oz);
            if (clump < .58f || rng.NextDouble() > .85) continue;
            int count = clump > .72f ? 3 : clump > .64f ? 2 : 1;
            for (int k = 0; k < count; k++)
            {
                var at = Surface(i) + new Vector3(((float)rng.NextDouble() - .5f) * 1.1f, 0, ((float)rng.NextDouble() - .5f) * .7f);
                float s = .75f + (float)rng.NextDouble() * .45f;
                Shape(PrimitiveType.Cube, at + Vector3.up * .15f * s, new Vector3(.16f, .3f, .16f) * s, Paint.Wood, decor);
                Prop(Meshes.Pine, at + Vector3.up * .22f * s, new Vector3(.9f, 1.5f, .9f) * s, (float)rng.NextDouble() * 60, Paint.Pine, decor);
            }
        }
    }

    public void ShowStage(int stage)
    {
        Stage = Mathf.Clamp(stage, 0, LastStage);
        if (Indoors)
        {
            ResetWorld();
            DrawApartment();
            return;
        }
        Remove(trail);
        trail = null;
        int[] heights = Stage == 1 ? island.Ridge : Stage == 2 ? island.InitialWave :
            Stage == 3 ? island.MiddleWave : island.Height;
        fixedTiles = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            int h = Stage == 0 ? 0 : heights[i];
            if (h > 0) fixedTiles++;
            float size = h == 0 ? .32f : h;
            Paint color = h == 1 ? Paint.Sand : Paint.Green;
            if (Stage == 0) color = Paint.Sand;
            else if (h == 0) color = Paint.Gray;
            else if (Stage == 1) color = i == island.Peak ? Paint.White :
                island.Cells[i].x > island.Cells[island.Peak].x ? Paint.Yellow : Paint.Red;
            var pos = island.Cells[i];
            tiles[i].position = new Vector3(pos.x * Island.TileWidth, 0, pos.y * Island.TileDepth);
            tiles[i].GetComponent<MeshFilter>().sharedMesh = Meshes.Tile(size);
            tiles[i].GetComponent<Renderer>().sharedMaterial = paints[(int)color];
        }
        bool complete = Stage >= 4;
        cells.gameObject.SetActive(!complete);
        terraces.gameObject.SetActive(complete);
        decor.gameObject.SetActive(complete);
        if (Stage < 5) return;
        trail = new GameObject("Route").transform;
        trail.SetParent(world);
        for (int side = 0; side < island.Routes.Count; side++)
        {
            var route = island.Routes[side];
            var color = side == 0 ? Paint.Yellow : Paint.Red;
            Shape(PrimitiveType.Sphere, Surface(route[0]) + Vector3.up * .4f, Vector3.one * .72f, color, trail);
            if (Stage == 6 + side || Stage == LastStage) DrawRoute(route, color);
        }
        Shape(PrimitiveType.Cylinder, Surface(island.Peak) + Vector3.up * .55f, new Vector3(.32f, .54f, .32f), Paint.White, trail);
    }

    // Flat on each terrace, with steps against the wall where the route climbs.
    void DrawRoute(List<int> route, Paint color)
    {
        const float width = .44f, thickness = .07f, lift = .04f, run = .55f;
        void Plank(Vector3 from, Vector3 to)
        {
            var span = to - from;
            var plank = Shape(PrimitiveType.Cube, (from + to) / 2 + Vector3.up * (lift - thickness / 2), new Vector3(width, thickness, span.magnitude), color, trail);
            plank.rotation = Quaternion.LookRotation(span);
        }
        foreach (int cell in route)
            Shape(PrimitiveType.Cube, Surface(cell) + Vector3.up * (lift - thickness / 2), new Vector3(width, thickness, width), color, trail);
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 low = Surface(route[i - 1]), high = Surface(route[i]);
            var edge = (low + high) / 2;
            var dir = high - low; dir.y = 0; dir.Normalize();
            if (high.y == low.y) { Plank(low, high); continue; }
            var wallFoot = new Vector3(edge.x, low.y, edge.z) - dir * Contours.Bevel;
            var stairFoot = wallFoot - dir * run;
            Plank(low, stairFoot);
            int steps = 4 * Mathf.RoundToInt(high.y - low.y);
            float rise = (high.y - low.y) / steps;
            for (int k = 0; k < steps; k++)
            {
                float top = low.y + (k + 1) * rise + lift;
                var at = stairFoot + dir * (k + .5f) * run / steps;
                var tread = Shape(PrimitiveType.Cube, new Vector3(at.x, (low.y + top) / 2, at.z), new Vector3(width, top - low.y, run / steps), color, trail);
                tread.rotation = Quaternion.LookRotation(dir);
            }
            Plank(new Vector3(wallFoot.x, high.y, wallFoot.z), high);
        }
    }

    static Paint RoomColor(Apartment.Use use)
    {
        switch (use)
        {
            case Apartment.Use.Bath: return Paint.Blue;
            case Apartment.Use.Kitchen: return Paint.Wood;
            case Apartment.Use.Bedroom: return Paint.Green;
            case Apartment.Use.Foyer: return Paint.White;
            default: return Paint.Sand;
        }
    }

    void DrawApartment()
    {
        if (Stage < RoomsStage)
        {
            var cells = Stage == 0 ? null : apartment.LayoutSteps[Stage - 1];
            for (int i = 0; i < 9; i++)
            {
                var room = cells?[i];
                if (room != null && room.Use == Apartment.Use.Outside) continue;
                var center = new Vector3(4 * (i % 3) + 2, -.08f, 4 * (i / 3) + 2);
                Shape(PrimitiveType.Cube, center, new Vector3(3.86f, .16f, 3.86f),
                    room == null ? Paint.Gray : RoomColor(room.Use));
            }
            return;
        }
        foreach (var room in apartment.Rooms)
        {
            var r = room.Bounds;
            var center = new Vector3(r.center.x, -.08f, r.center.y);
            Shape(PrimitiveType.Cube, center, new Vector3(r.width, .16f, r.height), RoomColor(room.Use));
        }
        if (Stage == RoomsStage) return;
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
        int count = Mathf.Min(apartment.Items.Count, Stage - RoomsStage - 1);
        for (int i = 0; i < count; i++) DrawPiece(apartment.Items[i]);
        if (Stage == LastStage)
            foreach (var p in apartment.Reachable)
                Shape(PrimitiveType.Cube, new Vector3(p.x + .5f, .02f, p.y + .5f),
                    new Vector3(.23f, .04f, .23f), Paint.Yellow);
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
            Block(center + Vector3.up * .48f, width, .12f, depth, kind == Apartment.Piece.DiningTable ? Paint.Sand : Paint.Wood);
            if (kind == Apartment.Piece.CoffeeTable)
            {
                Block(center + Vector3.up * .60f, .55f, .035f, .32f, Paint.Dark);
                Shape(PrimitiveType.Cylinder, center + new Vector3(-.12f, .72f, 0), new Vector3(.18f, .085f, .18f), Paint.White);
                Shape(PrimitiveType.Cylinder, center + new Vector3(.14f, .685f, 0), new Vector3(.11f, .05f, .11f), Paint.White);
            }
        }
        else if (kind == Apartment.Piece.Television)
        {
            Block(center, width, .36f, depth, Paint.Wood);
            bool sideways = facing.x != 0;
            Block(center + Vector3.up * .36f, sideways ? .16f : width * .9f, 1.0f,
                sideways ? depth * .9f : .16f, Paint.Dark);
            Block(center + Vector3.up * .43f + facing * .09f, sideways ? .025f : width * .82f,
                .83f, sideways ? depth * .82f : .025f, Paint.Blue);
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
        var center = Indoors ? new Vector3(6, .4f, 6) : new Vector3(0, island.Height[island.Peak] * .40f, 0);
        var rotation = Quaternion.Euler(Indoors ? 54 : 32, angle, 0);
        View.transform.SetPositionAndRotation(center - rotation * Vector3.forward * 80, rotation);
        View.orthographic = true;
        View.orthographicSize = (Indoors ? 9f : Mathf.Max(24.5f, island.Height[island.Peak] * .66f)) * zoom * Mathf.Max(1, (Indoors ? 1.4f : 1.60f) / View.aspect);
    }

    void Update()
    {
        if (Input.GetMouseButton(1)) angle += Input.GetAxis("Mouse X") * 3;
        zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * .07f, .55f, 1.5f);
        if (world != null) CameraPosition();
        if (Input.GetKeyDown(KeyCode.R)) NewSeed();
        if (Input.GetKeyDown(KeyCode.Tab)) SwitchMode();
#if !UNITY_WEBGL
        if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
#endif
    }

    void NewSeed()
    {
        Seed = unchecked(Seed + 1);
        Generate();
    }

    void SwitchMode()
    {
        Indoors = !Indoors;
        zoom = 1;
        Generate();
    }

    void OnGUI()
    {
        float scale = Mathf.Clamp(Screen.width / 1150f, .65f, 1.35f);
#if UNITY_WEBGL
        scale = Mathf.Min(Screen.width / 890f, 2f);
#endif
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUILayout.BeginArea(new Rect(10, 10, 850, 85));
        GUILayout.BeginHorizontal();
        if (world != null)
        {
            GUI.enabled = Stage > 0;
            if (GUILayout.Button("Back", GUILayout.Width(65))) ShowStage(Stage - 1);
            GUI.enabled = Stage < LastStage;
            if (GUILayout.Button("Next", GUILayout.Width(65))) ShowStage(Stage + 1);
            GUI.enabled = true;
            string title = Indoors ? InteriorTitle() : Stage < StageNames.Length ? StageNames[Stage] :
                Stage == 6 ? "East coast ascent" : Stage == 7 ? "West coast ascent" : "Both routes   Gold: east   Red: west";
            if (!Indoors && (Stage == 2 || Stage == 3)) title += "   " + fixedTiles + "/" + tiles.Length + " heights fixed   Gray = undecided";
            GUILayout.Label("Step " + (Stage + 1) + " of " + (LastStage + 1) + "   " + title);
        }
        GUILayout.FlexibleSpace(); GUILayout.EndHorizontal();
#if UNITY_WEBGL
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(Indoors ? "Island" : "Interior", GUILayout.Width(65))) SwitchMode();
        if (GUILayout.Button("New seed", GUILayout.Width(75))) NewSeed();
        GUILayout.Label("Seed " + Seed);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
#else
        GUILayout.Label("Seed " + Seed + (Indoors ? "    R: new interior    Tab: island" : "    R: new island    Tab: interior"));
#endif
        if (Indoors && Stage > 0 && Stage <= RoomsStage)
            GUILayout.Label("Sand: living    Brown: kitchen    Green: bedroom    Blue: bath    White: foyer");
        GUILayout.EndArea();
    }

    string InteriorTitle()
    {
        if (Stage == 0) return "Floor plan grid";
        if (Stage < RoomsStage) return "WFC room layout   Gray = undecided";
        if (Stage == RoomsStage) return "Completed room layout";
        if (Stage == RoomsStage + 1) return "Walls and door openings   Yellow = entrance";
        if (Stage == LastStage) return "Walkability check   Yellow dots = reachable from entrance";
        var kind = apartment.Items[Stage - RoomsStage - 2].Kind;
        switch (kind)
        {
            case Apartment.Piece.CoffeeTable: return "Tea table   Two cells in front of sofa";
            case Apartment.Piece.Television: return "TV   Facing sofa on opposite wall";
            case Apartment.Piece.DiningTable: return "Dining table   Aisle in front of counter";
            case Apartment.Piece.Wardrobe: return "Wardrobe   Clear aisle beside or beyond bed";
            case Apartment.Piece.Toilet: return "Toilet   Spaced along the basin wall";
            default: return "Place furniture   " + kind;
        }
    }
}
