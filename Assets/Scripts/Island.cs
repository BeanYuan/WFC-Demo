using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

public sealed class Island
{
    public static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    public Vector2Int[] Cells;
    public int[][] Neighbors;
    public int[] Height;
    public int Entry, Peak;
    public readonly List<List<int>> Routes = new List<List<int>>();

    int[] Parents(int start, Func<int, int, bool> canStep)
    {
        var parent = Enumerable.Repeat(-1, Cells.Length).ToArray();
        var queue = new Queue<int>();
        parent[start] = start;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int j in Neighbors[i])
            {
                if (parent[j] >= 0 || !canStep(i, j)) continue;
                parent[j] = i;
                queue.Enqueue(j);
            }
        }
        return parent;
    }

    Dictionary<int, int> MakeTrail(Random rng, Dictionary<Vector2Int, int> index, int count)
    {
        var forward = Directions[rng.Next(4)];
        var side = new Vector2Int(-forward.y, forward.x);
        var offset = side * rng.Next(-1, 2);
        int At(int x, int z) => index[offset + side * x + forward * z];

        int foot = At(0, -3);
        var parent = Parents(foot, (i, j) => Cells[j].x * forward.x + Cells[j].y * forward.y <= -3);
        var shore = Enumerable.Range(0, Cells.Length).Where(i => parent[i] >= 0 && Neighbors[i].Length < 4).ToArray();
        int landing = shore[rng.Next(shore.Length)];
        var trail = new Dictionary<int, int>();
        int height = 1;
        for (int i = landing; ; i = parent[i])
        {
            trail[i] = height++;
            if (i == foot) break;
        }
        int summitRow = rng.Next(3, 5);
        for (int z = -2; z <= summitRow; z++) trail[At(0, z)] = height++;
        for (int branch = 1; branch < count; branch++)
        {
            int direction = branch == 1 ? 1 : -1;
            for (int x = 1; x <= 2; x++)
            {
                trail[At(direction * x, -1)] = trail[At(0, -1)];
                trail[At(direction * x, 1)] = trail[At(0, 1)];
            }
            trail[At(direction * 2, 0)] = trail[At(0, 0)];
        }
        int crest = At(0, summitRow);
        trail[At(-1, summitRow)] = trail[crest];
        trail[At(1, summitRow)] = trail[crest];
        foreach (int n in Neighbors[landing])
        {
            if (!trail.ContainsKey(n) && Neighbors[n].Length < 4 && Neighbors[n].Count(trail.ContainsKey) == 1)
                trail[n] = 1;
        }
        return trail;
    }

    public static Island Generate(int seed)
    {
        var rng = new Random(seed);
        var island = new Island();
        int routeCount = 1 + (int)((uint)seed % 3);

        var index = island.CreateGrid(rng);
        var trail = island.MakeTrail(rng, index, routeCount);
        island.SetHeights(trail, rng);
        island.PickEndpoints(rng);
        island.FindRoutes(island.Entry, new List<int>());

        if (island.Routes.Count != routeCount) throw new InvalidOperationException("Unexpected trail count");
        return island;
    }

    Dictionary<Vector2Int, int> CreateGrid(Random rng)
    {
        var land = new List<Vector2Int>();
        var index = new Dictionary<Vector2Int, int>();
        float phase = (float)rng.NextDouble() * 6.28f;
        for (int z = -9; z <= 9; z++)
        {
            for (int x = -9; x <= 9; x++)
            {
                float angle = Mathf.Atan2(z, x);
                float radius = 6.6f + Mathf.Sin(3 * angle + phase) + .65f * Mathf.Cos(5 * angle - phase);
                if (x * x + z * z > radius * radius) continue;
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

    void SetHeights(Dictionary<int, int> trail, Random rng)
    {
        int peak = trail.Values.Max();
        int crest = trail.First(tile => tile.Value == peak).Key;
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
            float target = coast ? 1 : peak - 1 - Vector2Int.Distance(Cells[i], Cells[crest]) * 1.22f;
            int nearest = heights.OrderBy(h => Math.Abs(h - target)).First();
            preferred[i] = nearest;
            heights.RemoveAll(h => Math.Abs(h - nearest) > (coast ? 0 : 1));
            options[i] = heights;
        }
        bool FitsSlope(int i, int a, int j, int b)
        {
            int maxStep = Math.Max(2, Math.Abs(preferred[i] - preferred[j]));
            return Math.Abs(a - b) <= maxStep;
        }
        Height = Wave.Solve(options, Neighbors, rng, FitsSlope);
    }

    bool CanWalk(int from, int to) => Math.Abs(Height[from] - Height[to]) <= 1;

    void PickEndpoints(Random rng)
    {
        int highest = Height.Max();
        int lowest = Height.Min();
        var summits = new List<int>();
        for (int i = 0; i < Cells.Length; i++)
            if (Height[i] == highest) summits.Add(i);
        Peak = summits[rng.Next(summits.Count)];

        var reachable = Parents(Peak, CanWalk);
        var coast = new List<int>();
        for (int i = 0; i < Cells.Length; i++)
            if (reachable[i] >= 0 && Height[i] == lowest && Neighbors[i].Length < 4) coast.Add(i);
        Entry = coast[rng.Next(coast.Count)];
    }

    void FindRoutes(int cell, List<int> path)
    {
        path.Add(cell);
        if (cell == Peak) Routes.Add(new List<int>(path));
        else
        {
            foreach (int next in Neighbors[cell])
                if (!path.Contains(next) && CanWalk(cell, next)) FindRoutes(next, path);
        }
        path.RemoveAt(path.Count - 1);
    }
}
