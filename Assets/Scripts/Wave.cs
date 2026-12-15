using System;
using System.Collections.Generic;
using System.Linq;

public static class Wave
{
    public static T[] Solve<T>(List<T>[] initial, int[][] neighbors, Random random,
        Func<int, T, int, T, bool> fits, Func<T[], bool> accept = null, Action<List<T>[]> record = null)
    {
        bool Propagate(List<T>[] options, Queue<int> changed)
        {
            while (changed.Count > 0)
            {
                int cell = changed.Dequeue();
                foreach (int neighbor in neighbors[cell])
                {
                    var allowed = new List<T>();
                    foreach (T candidate in options[neighbor])
                    {
                        if (options[cell].Any(state => fits(cell, state, neighbor, candidate)))
                            allowed.Add(candidate);
                    }
                    if (allowed.Count == 0) return false;
                    if (allowed.Count == options[neighbor].Count) continue;
                    options[neighbor] = allowed;
                    changed.Enqueue(neighbor);
                }
            }
            return true;
        }

        T[] Search(List<T>[] options, Queue<int> changed)
        {
            if (!Propagate(options, changed)) return null;
            int cell = -1;
            int fewest = int.MaxValue;
            for (int i = 0; i < options.Length; i++)
            {
                int count = options[i].Count;
                if (count <= 1 || count >= fewest) continue;
                fewest = count;
                cell = i;
            }

            if (cell < 0)
            {
                var result = options.Select(list => list[0]).ToArray();
                if (accept != null && !accept(result)) return null;
                record?.Invoke(options);
                return result;
            }
            foreach (T state in options[cell].OrderBy(value => random.Next()))
            {
                var next = (List<T>[])options.Clone();
                next[cell] = new List<T> { state };
                var result = Search(next, new Queue<int>(new[] { cell }));
                if (result == null) continue;
                record?.Invoke(options);
                return result;
            }
            return null;
        }

        return Search(initial, new Queue<int>(Enumerable.Range(0, initial.Length)));
    }
}
