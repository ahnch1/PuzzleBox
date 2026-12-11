using PuzzleBox.Core;

namespace PuzzleBox.Maze;

/// <summary>
/// 완전 미로 (경로가 하나): 칸마다 열린 방향 비트. 마스크가 있으면 그 칸 중 가장 큰 연결 덩어리에만 만듦.
/// 출발 · 도착은 서로 가장 먼 두 칸 (길이 길게)
/// </summary>
public sealed class MazeGrid
{
    public const byte N = 1, E = 2, S = 4, W = 8;

    readonly bool[] _active;
    readonly byte[] _open;

    public int Columns { get; }
    public int Rows { get; }
    public int Start { get; private set; }
    public int Goal { get; private set; }

    MazeGrid(int columns, int rows, bool[] active)
    {
        Columns = columns; Rows = rows;
        _active = active;
        _open = new byte[columns * rows];
    }

    public bool IsActive(int cell) => cell >= 0 && cell < _active.Length && _active[cell];
    public bool IsOpen(int cell, byte dir) => (_open[cell] & dir) != 0;

    /// <summary>dir 쪽 이웃 칸 (격자 밖이면 -1)</summary>
    public int Neighbor(int cell, byte dir)
    {
        int c = cell % Columns, r = cell / Columns;
        return dir switch
        {
            N => r > 0 ? cell - Columns : -1,
            S => r < Rows - 1 ? cell + Columns : -1,
            W => c > 0 ? cell - 1 : -1,
            E => c < Columns - 1 ? cell + 1 : -1,
            _ => -1,
        };
    }

    static readonly byte[] Dirs = [N, E, S, W];
    static byte Opposite(byte d) => d switch { N => S, S => N, E => W, _ => E };

    /// <summary>a와 b가 이웃이고 벽 없이 이어져 있음</summary>
    public bool Connected(int a, int b)
    {
        foreach (var d in Dirs) if (Neighbor(a, d) == b) return IsOpen(a, d);
        return false;
    }

    public static MazeGrid Generate(int columns, int rows, bool[]? mask, ulong seed)
    {
        var active = LargestComponent(columns, rows, mask ?? Enumerable.Repeat(true, columns * rows).ToArray());
        var grid = new MazeGrid(columns, rows, active);
        var rng = new SeededRandom(seed);
        int first = Array.IndexOf(active, true);
        var visited = new bool[active.Length];
        var stack = new Stack<int>();
        visited[first] = true;
        stack.Push(first);
        var options = new List<byte>(4);
        while (stack.Count > 0)   // 반복형 깊이 우선 (backtracker)
        {
            int cell = stack.Peek();
            options.Clear();
            foreach (var d in Dirs)
            {
                int n = grid.Neighbor(cell, d);
                if (n >= 0 && active[n] && !visited[n]) options.Add(d);
            }
            if (options.Count == 0) { stack.Pop(); continue; }
            var dir = options[rng.Next(options.Count)];
            int next = grid.Neighbor(cell, dir);
            grid._open[cell] |= dir;
            grid._open[next] |= Opposite(dir);
            visited[next] = true;
            stack.Push(next);
        }
        int a = grid.Farthest(first).Cell;
        grid.Start = a;
        grid.Goal = grid.Farthest(a).Cell;
        return grid;
    }

    /// <summary>from에서 길을 따라 가장 먼 칸과 거리</summary>
    public (int Cell, int Distance) Farthest(int from)
    {
        var dist = Distances(from);
        int best = from;
        for (int i = 0; i < dist.Length; i++) if (dist[i] > dist[best]) best = i;
        return (best, dist[best]);
    }

    /// <summary>from에서 길을 따라 각 칸까지 거리 (못 가면 -1)</summary>
    public int[] Distances(int from)
    {
        var dist = Enumerable.Repeat(-1, _open.Length).ToArray();
        var q = new Queue<int>();
        dist[from] = 0; q.Enqueue(from);
        while (q.Count > 0)
        {
            int c = q.Dequeue();
            foreach (var d in Dirs)
            {
                if (!IsOpen(c, d)) continue;
                int n = Neighbor(c, d);
                if (dist[n] < 0) { dist[n] = dist[c] + 1; q.Enqueue(n); }
            }
        }
        return dist;
    }

    static bool[] LargestComponent(int columns, int rows, bool[] mask)
    {
        var label = new int[mask.Length];
        int bestLabel = 0, bestSize = 0, next = 0;
        var q = new Queue<int>();
        for (int i = 0; i < mask.Length; i++)
        {
            if (!mask[i] || label[i] != 0) continue;
            int id = ++next, size = 0;
            label[i] = id; q.Enqueue(i);
            while (q.Count > 0)
            {
                int c = q.Dequeue(); size++;
                int x = c % columns, y = c / columns;
                foreach (int n in new[] { x > 0 ? c - 1 : -1, x < columns - 1 ? c + 1 : -1, y > 0 ? c - columns : -1, y < rows - 1 ? c + columns : -1 })
                    if (n >= 0 && mask[n] && label[n] == 0) { label[n] = id; q.Enqueue(n); }
            }
            if (size > bestSize) { bestSize = size; bestLabel = id; }
        }
        if (bestSize < 2) return Enumerable.Repeat(true, mask.Length).ToArray();
        return label.Select(l => l == bestLabel).ToArray();
    }
}
