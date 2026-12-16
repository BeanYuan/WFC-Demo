using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

// Apartment: WFC room layout on a 3x3 grid, then doors, then furniture.
// A WFC state is a whole room (use + rectangle). If doors or furniture fail, WFC backtracks.
public sealed class Apartment
{
    public enum Use { Living, Kitchen, Bedroom, Bath, Foyer, Outside }
    public enum Piece { Sofa, CoffeeTable, Counter, DiningTable, Bed, Wardrobe, Basin, Toilet, Television }
    public class Room { public Use Use; public RectInt Bounds; }
    public class Item { public Piece Kind; public RectInt Bounds; public Vector2Int Front, Facing; }

    public readonly List<Room> Rooms = new List<Room>();
    public readonly List<Item> Items = new List<Item>();
    public readonly List<Room[]> LayoutSteps = new List<Room[]>();
    public readonly HashSet<Vector2Int> Reachable = new HashSet<Vector2Int>();
    public readonly Dictionary<Vector2Int, Use> Floor = new Dictionary<Vector2Int, Use>();
    public readonly HashSet<(Vector2Int, Vector2Int)> Doors = new HashSet<(Vector2Int, Vector2Int)>();
    public Vector2Int Entry, OutsideEntry;

    public static Apartment Generate(int seed, bool showSteps = false)
    {
        var rng = new Random(seed);
        var types = new List<Use> { Use.Living, Use.Kitchen, Use.Bedroom, Use.Bath };
        if (rng.Next(2) == 0) types.Add(Use.Foyer);
        if (rng.Next(2) == 0) types.Add(Use.Outside);
        var states = RoomOptions(types);
        var neighbors = new int[9][];
        var options = new List<Room>[9];
        for (int cell = 0; cell < 9; cell++)
        {
            var position = new Vector2Int(cell % 3, cell / 3);
            options[cell] = states.FindAll(room => room.Bounds.Contains(position));
            neighbors[cell] = Enumerable.Range(0, 9).Where(other => other != cell).ToArray();
        }

        Apartment result = null;
        bool AcceptLayout(Room[] layout)
        {
            var rooms = layout.Distinct().ToList();
            if (rooms.Count != types.Count) return false;
            var plan = new Apartment();
            plan.CreateFloor(rooms);
            if (!plan.OpenDoors(rng) || !plan.PlaceFurniture(rng)) return false;
            result = plan;
            return true;
        }
        void Record(List<Room>[] wave)
        {
            var fixedRooms = wave.Select(cell => cell.Count == 1 ? cell[0] : null).ToArray();
            int fixedCount = fixedRooms.Count(room => room != null);
            if (fixedCount > 0 && fixedCount < 9 &&
                (result.LayoutSteps.Count == 0 || result.LayoutSteps.Last().Count(room => room != null) != fixedCount))
                result.LayoutSteps.Add(fixedRooms);
        }
        Action<List<Room>[]> record = null;
        if (showSteps) record = Record;
        Wave.Solve(options, neighbors, rng, (i, a, j, b) => RoomsFit(a, b), AcceptLayout, record);
        if (showSteps && result != null)
        {
            result.LayoutSteps.Reverse();
            result.IsWalkable(result.Reachable);
        }
        return result ?? throw new InvalidOperationException("No usable apartment");
    }

    static bool RoomsFit(Room a, Room b)
    {
        if (a == b) return true;
        return a.Use != b.Use && !a.Bounds.Overlaps(b.Bounds);
    }

    // All rectangles up to 4 cells. Bath, foyer and outside are 1 cell; living is 2+.
    static List<Room> RoomOptions(List<Use> types)
    {
        var result = new List<Room>();
        var grid = new RectInt(0, 0, 3, 3);
        foreach (Use use in types)
        {
            foreach (var p in grid.allPositionsWithin)
            {
                foreach (var end in grid.allPositionsWithin)
                {
                    if (end.x < p.x || end.y < p.y) continue;
                    var bounds = new RectInt(p, end - p + Vector2Int.one);
                    int area = bounds.width * bounds.height;
                    if (area > 4 || (use == Use.Living && area == 1)) continue;
                    if ((use == Use.Bath || use == Use.Foyer || use == Use.Outside) && area != 1) continue;
                    if (use == Use.Outside && (p.x == 1 || p.y == 1)) continue;
                    result.Add(new Room { Use = use, Bounds = bounds });
                }
            }
        }
        return result;
    }

    // One layout cell = 4x4 floor cells.
    void CreateFloor(List<Room> shapes)
    {
        foreach (var shape in shapes)
        {
            if (shape.Use == Use.Outside) continue;
            var bounds = new RectInt(shape.Bounds.position * 4, shape.Bounds.size * 4);
            Rooms.Add(new Room { Use = shape.Use, Bounds = bounds });
            foreach (var cell in bounds.allPositionsWithin) Floor.Add(cell, shape.Use);
        }
    }

    // Doors are stored both ways as (cell, cell across the wall).
    bool OpenDoors(Random rng)
    {
        var entryRoom = Rooms.Any(r => r.Use == Use.Foyer) ? Use.Foyer : Use.Living;
        var edges = new List<(Vector2Int a, Vector2Int b)>();
        foreach (var cell in Floor.Keys)
            foreach (var direction in Island.Directions) edges.Add((cell, cell + direction));
        edges = edges.OrderBy(edge => rng.Next()).ToList();
        var entries = edges.Where(e => Floor[e.a] == entryRoom && !Floor.ContainsKey(e.b)).ToList();
        if (entries.Count == 0) return false;
        (Entry, OutsideEntry) = entries[0];
        Doors.Add(entries[0]);
        bool Join(Use from, params Use[] to)
        {
            foreach (var e in edges)
            {
                if (Floor[e.a] != from || !Floor.TryGetValue(e.b, out var use) || !to.Contains(use)) continue;
                Doors.Add(e);
                Doors.Add((e.b, e.a));
                return true;
            }
            return false;
        }
        if (!Join(Use.Kitchen, Use.Living)) return false;
        if (entryRoom == Use.Foyer && !Join(Use.Foyer, Use.Living, Use.Kitchen)) return false;
        if (!Join(Use.Bedroom, Use.Living, Use.Foyer)) return false;
        return Join(Use.Bath, Use.Living, Use.Foyer);
    }

    // Indexed by Use, first piece is the anchor. Keep the enum order.
    static readonly Piece[][] Sets ={ new[]{Piece.Sofa,Piece.CoffeeTable,Piece.Television},new[]{Piece.Counter,Piece.DiningTable},
        new[]{Piece.Bed,Piece.Wardrobe},new[]{Piece.Basin,Piece.Toilet} };
    // Indexed by Piece.
    static readonly Vector2Int[] Sizes ={new Vector2Int(3,1),new Vector2Int(1,1),new Vector2Int(3,1),
        new Vector2Int(2,1),new Vector2Int(2,3),new Vector2Int(2,1),Vector2Int.one,Vector2Int.one,new Vector2Int(3,1)};

    // Backtracking over every legal spot per piece; the floor must stay walkable.
    bool PlaceFurniture(Random rng)
    {
        var reserved = new HashSet<Vector2Int>(Doors.Select(e => e.Item1));
        foreach (var room in Rooms)
        {
            if (room.Use == Use.Foyer) continue;
            var pieces = Sets[(int)room.Use];
            var candidates = new List<Item>[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var choices = new List<Item>();
                foreach (var cell in room.Bounds.allPositionsWithin)
                    foreach (var direction in Island.Directions)
                    {
                        var item = MakeItem(pieces[i], cell, direction);
                        if (FitsRoom(room, item, reserved)) choices.Add(item);
                    }
                candidates[i] = choices.OrderBy(item => rng.Next()).ToList();
            }

            int first = Items.Count;
            bool Place(int slot)
            {
                if (slot == pieces.Length) return true;
                foreach (var item in candidates[slot])
                {
                    if (slot > 0 && !PairsWith(Items[first], item)) continue;
                    if (Items.Any(other => other.Bounds.Overlaps(item.Bounds) ||
                        other.Bounds.Contains(item.Front) || item.Bounds.Contains(other.Front))) continue;
                    Items.Add(item);
                    if (IsWalkable() && Place(slot + 1)) return true;
                    Items.RemoveAt(Items.Count - 1);
                }
                return false;
            }
            if (!Place(0)) return false;
        }
        return true;
    }

    // Coffee table 2 in front of sofa, TV 4+ in front facing back, dining table 2 in front of counter,
    // wardrobe with an aisle from the bed, toilet 2 beside the basin.
    static bool PairsWith(Item anchor, Item item)
    {
        var facing = anchor.Facing;
        var offset = (item.Front - item.Facing) - (anchor.Front - facing);
        int forward = offset.x * facing.x + offset.y * facing.y;
        int across = Math.Abs(offset.x * facing.y - offset.y * facing.x);
        switch (item.Kind)
        {
            case Piece.CoffeeTable:
                return across == 0 && forward == 2 && item.Facing == facing;
            case Piece.Television:
                return across == 0 && forward >= 4 && item.Facing == -facing;
            case Piece.DiningTable:
                return across <= 1 && forward == 2 && item.Facing == facing;
            case Piece.Wardrobe:
                var bed = anchor.Bounds;
                var cabinet = item.Bounds;
                bool aisle = cabinet.xMin > bed.xMax || bed.xMin > cabinet.xMax ||
                    cabinet.yMin > bed.yMax || bed.yMin > cabinet.yMax;
                return aisle && item.Facing != facing && forward >= -1;
            case Piece.Toilet:
                return item.Facing == facing && forward == 0 && across == 2;
            default:
                return false;
        }
    }

    // Front = the cell in front, must stay free.
    static Item MakeItem(Piece kind, Vector2Int position, Vector2Int direction)
    {
        var size = Sizes[(int)kind];
        if (direction.x != 0) size = new Vector2Int(size.y, size.x);
        var bounds = new RectInt(position, size);
        var front = position + size / 2;
        if (direction.x != 0) front.x = direction.x > 0 ? bounds.xMax : bounds.xMin - 1;
        else front.y = direction.y > 0 ? bounds.yMax : bounds.yMin - 1;
        return new Item { Kind = kind, Bounds = bounds, Front = front, Facing = direction };
    }

    // Inside the room, off doors, back to a wall (except tables).
    bool FitsRoom(Room room, Item item, HashSet<Vector2Int> doorCells)
    {
        var bounds = item.Bounds;
        if (!room.Bounds.Contains(bounds.max - Vector2Int.one) || !room.Bounds.Contains(item.Front)) return false;
        if (doorCells.Any(bounds.Contains)) return false;
        if (item.Kind == Piece.CoffeeTable || item.Kind == Piece.DiningTable) return true;
        int depth = item.Facing.x == 0 ? bounds.height : bounds.width;
        var behind = item.Front - item.Facing * (depth + 1);
        return !room.Bounds.Contains(behind);
    }

    // Flood fill from the entrance: all free cells and fronts reachable.
    public bool IsWalkable(HashSet<Vector2Int> seen = null)
    {
        var blocked = new HashSet<Vector2Int>();
        foreach (var item in Items) foreach (var p in item.Bounds.allPositionsWithin) blocked.Add(p);
        if (blocked.Contains(Entry)) return false;
        if (seen == null) seen = new HashSet<Vector2Int>();
        seen.Clear();
        seen.Add(Entry);
        var queue = new Queue<Vector2Int>(); queue.Enqueue(Entry);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var d in Island.Directions)
            {
                var n = p + d;
                if (!Floor.TryGetValue(n, out var use) || blocked.Contains(n)) continue;
                if (use != Floor[p] && !Doors.Contains((p, n))) continue;
                if (seen.Add(n)) queue.Enqueue(n);
            }
        }
        return seen.Count + blocked.Count == Floor.Count && Items.All(item => seen.Contains(item.Front));
    }
}
