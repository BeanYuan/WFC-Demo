using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

// Island: fix two coast-to-summit trails, then WFC fills the other heights.
// Cells beside a trail differ from it by 2+, so the trails are the only walkable way up.
public sealed class Island
{
    // World size of one grid cell.
    public const float TileWidth = 2.2f, TileDepth = 1.65f;
    public static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    public Vector2Int[] Cells;
    public int[][] Neighbors;
    public int[] Height;
    public int Peak;
    const float IslandRadius = 14.2f;
    const float OriginalRadius = 6.6f;
    // Step-by-step snapshots, 0 = undecided.
    public int[] Ridge, InitialWave, MiddleWave;
    public readonly List<List<int>> Routes = new List<List<int>>();

    public static Island Generate(int seed, bool showSteps = false)
    {
        var rng = new Random(seed);
        var island = new Island();
        var index = island.CreateGrid(rng, IslandRadius, 1.8f, 1.25f, 1.08f);
        int relief = OriginalSummitHeight(seed) - 1;
        int peakHeight = 1 + Mathf.RoundToInt(relief * IslandRadius / OriginalRadius);
        var summit = new Vector2Int(rng.Next(-2, 3), rng.Next(-2, 3));
        island.Peak = index[summit];
        int bend = rng.Next(2) == 0 ? -1 : 1;
        island.Routes.Add(island.CoastTrail(index, summit, 1, bend, peakHeight, rng));
        island.Routes.Add(island.CoastTrail(index, summit, -1, -bend, peakHeight, rng));
        var trail = new Dictionary<int, int>();
        foreach (var route in island.Routes)
        {
            for (int i = 0; i < route.Count; i++)
                trail[route[i]] = 1 + Math.Min(peakHeight - 1, i * (peakHeight - 1) / (route.Count - 2));
        }
        if (showSteps)
        {
            island.Ridge = new int[island.Cells.Length];
            foreach (var tile in trail) island.Ridge[tile.Key] = tile.Value;
        }
        island.SetHeights(trail, rng, showSteps);
        return island;
    }

    // Summit height from a smaller footprint, later scaled to the real radius.
    static int OriginalSummitHeight(int seed)
    {
        var rng = new Random(seed);
        var footprint = new Island();
        var index = footprint.CreateGrid(rng, OriginalRadius, 1f, .65f);
        var forward = Directions[rng.Next(4)];
        var side = new Vector2Int(-forward.y, forward.x);
        var foot = side * rng.Next(-1, 2) - 3 * forward;
        var distance = footprint.Distances(index[foot], p => p.x * forward.x + p.y * forward.y <= -3);
        var shore = Enumerable.Range(0, distance.Length)
            .Where(i => distance[i] >= 0 && footprint.Neighbors[i].Length < 4).ToArray();
        int foothillSteps = distance[shore[rng.Next(shore.Length)]];
        int summitRow = rng.Next(3, 5);
        return foothillSteps + summitRow + 4;
    }

    // BFS step counts, -1 = unreachable.
    int[] Distances(int start, Func<Vector2Int, bool> allowed)
    {
        var distance = Enumerable.Repeat(-1, Cells.Length).ToArray();
        var queue = new Queue<int>();
        distance[start] = 0;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int j in Neighbors[i])
            {
                if (distance[j] >= 0 || !allowed(Cells[j])) continue;
                distance[j] = distance[i] + 1;
                queue.Enqueue(j);
            }
        }
        return distance;
    }

    // Shortest path from a coast cell (side: +1 east, -1 west) to the summit, long enough to rise 1 per step.
    // If no coast cell is far enough, a wall at x = 4 forces a detour.
    List<int> CoastTrail(Dictionary<Vector2Int, int> index, Vector2Int summit, int side, int bend, int peakHeight, Random rng)
    {
        int shoulder = index[summit + new Vector2Int(side, 0)];
        int[] distance = null;
        var coast = new List<int>();
        for (int detour = 0; coast.Count == 0 && detour <= 12; detour += 2)
        {
            distance = Distances(shoulder, p =>
            {
                int x = (p.x - summit.x) * side;
                int y = (p.y - summit.y) * bend;
                return x >= 1 && (detour == 0 || x != 4 || y <= -detour);
            });
            for (int i = 0; i < Cells.Length; i++)
            {
                int y = (Cells[i].y - summit.y) * bend;
                if (distance[i] >= peakHeight - 1 && Cells[i].x * side >= 9 && y >= 3 && y <= 10 &&
                    !index.ContainsKey(Cells[i] + new Vector2Int(side, 0))) coast.Add(i);
            }
        }
        if (coast.Count == 0) throw new InvalidOperationException("No coast with enough climbing steps");
        int cell = coast[rng.Next(coast.Count)];
        var route = new List<int> { cell };
        while (cell != shoulder)
        {
            var next = Neighbors[cell].Where(j => distance[j] == distance[cell] - 1).ToArray();
            cell = next[rng.Next(next.Length)];
            route.Add(cell);
        }
        route.Add(Peak);
        return route;
    }

    // Cells inside a wobbly circle. Returns position -> cell index.
    Dictionary<Vector2Int, int> CreateGrid(Random rng, float baseRadius, float firstWave, float secondWave, float width = 1f)
    {
        var land = new List<Vector2Int>();
        var index = new Dictionary<Vector2Int, int>();
        float phase = (float)rng.NextDouble() * 6.28f;
        int extent = Mathf.CeilToInt(baseRadius + firstWave + secondWave);
        int xExtent = Mathf.CeilToInt(extent * width);
        for (int z = -extent; z <= extent; z++)
        {
            for (int x = -xExtent; x <= xExtent; x++)
            {
                float scaledX = x / width;
                float angle = Mathf.Atan2(z, scaledX);
                float radius = baseRadius + firstWave * Mathf.Sin(3 * angle + phase) + secondWave * Mathf.Cos(5 * angle - phase);
                if (scaledX * scaledX + z * z > radius * radius) continue;
                var position = new Vector2Int(x, z);
                index[position] = land.Count;
                land.Add(position);
            }
        }
        Cells = land.ToArray();
        Neighbors = new int[Cells.Length][];
        for (int i = 0; i < Cells.Length; i++)
        {
            var adjacent = new List<int>();
            foreach (var direction in Directions)
                if (index.TryGetValue(Cells[i] + direction, out int neighbor)) adjacent.Add(neighbor);
            Neighbors[i] = adjacent.ToArray();
        }
        return index;
    }

    // Each cell may only take heights near a cone-shaped target, so the shape stays predictable.
    void SetHeights(Dictionary<int, int> trail, Random rng, bool showSteps)
    {
        int peak = trail.Values.Max();
        var preferred = new int[Cells.Length];
        var options = new List<int>[Cells.Length];
        for (int i = 0; i < Cells.Length; i++)
        {
            if (trail.TryGetValue(i, out int fixedHeight))
            {
                preferred[i] = fixedHeight;
                options[i] = new List<int> { fixedHeight };
                continue;
            }
            var heights = Enumerable.Range(1, peak - 1).ToList();
            foreach (int neighbor in Neighbors[i])
                if (trail.TryGetValue(neighbor, out int trailHeight))
                    heights.RemoveAll(h => Math.Abs(h - trailHeight) < 2);

            bool coast = Neighbors[i].Length < 4;
            float radius = Vector2Int.Distance(Cells[i], Cells[Peak]);
            float target = coast ? 1 : peak - 1 - radius * (peak - 2) / IslandRadius;
            int nearest = heights.OrderBy(h => Math.Abs(h - target)).First();
            preferred[i] = nearest;
            heights.RemoveAll(h => Math.Abs(h - nearest) > (coast ? 0 : 1));
            options[i] = heights;
        }
        // Max step 2, or more where the targets differ more
        bool FitsSlope(int i, int a, int j, int b)
        {
            int maxStep = Math.Max(2, Math.Abs(preferred[i] - preferred[j]));
            return Math.Abs(a - b) <= maxStep;
        }
        if (!showSteps)
        {
            Height = Wave.Solve(options, Neighbors, rng, FitsSlope) ?? throw new InvalidOperationException("No terrain");
            return;
        }

        // Frames arrive deepest first.
        var frames = new List<int[]>();
        Height = Wave.Solve(options, Neighbors, rng, FitsSlope, record: wave =>
            frames.Add(wave.Select(values => values.Count == 1 ? values[0] : 0).ToArray()))
            ?? throw new InvalidOperationException("No terrain");
        frames.Reverse();
        InitialWave = frames[0];
        MiddleWave = frames[frames.Count / 2];
    }
}
