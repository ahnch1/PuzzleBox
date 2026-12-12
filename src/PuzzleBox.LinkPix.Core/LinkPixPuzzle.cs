using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.LinkPix;

/// <summary>숫자 칸: 경로 끝 (숫자 = 경로 칸 수, 색 = 경로 색)</summary>
public readonly record struct LinkClue(int Number, int Color);

/// <summary>
/// Link-a-Pix 퍼즐: 칸마다 색 + 정답 경로(블럭 칸을 모두 덮음). 경로 끝 칸에 숫자 힌트.
/// 색이 Empty(-1)인 칸은 빈 배경: 경로 · 숫자 없음, 경로가 지나갈 수 없음.
/// 생성: 같은 색 칸을 무작위 경로로 나누고 짧은 경로를 이어 붙임
/// </summary>
public sealed class LinkPixPuzzle
{
    public GridSize Grid { get; }
    public int[] Colors { get; }
    public List<int[]> Paths { get; }
    public Dictionary<int, LinkClue> Clues { get; } = new();

    /// <summary>빈 배경 칸의 색 (블럭이 아닌 칸)</summary>
    public const int Empty = -1;
    public bool IsEmpty(int cell) => Colors[cell] < 0;
    /// <summary>블럭 칸 수 (경로가 덮어야 하는 칸)</summary>
    public int BlockCount => Colors.Count(c => c >= 0);

    public LinkPixPuzzle(GridSize grid, int[] colors, List<int[]> paths)
    {
        Grid = grid; Colors = colors; Paths = paths;
        foreach (var p in paths)
        {
            if (p.Length == 0) continue;
            Clues[p[0]] = new LinkClue(p.Length, colors[p[0]]);
            Clues[p[^1]] = new LinkClue(p.Length, colors[p[0]]);
        }
    }

    /// <summary>경로가 블럭 칸을 모두 한 번씩 덮고(빈 칸은 덮지 않음), 이어져 있고, 한 색인지</summary>
    public bool IsValid
    {
        get
        {
            var seen = new bool[Grid.Count];
            foreach (var p in Paths)
            {
                if (p.Length == 0 || p[0] < 0 || p[0] >= Grid.Count || Colors[p[0]] < 0) return false;
                for (int i = 0; i < p.Length; i++)
                {
                    if (p[i] < 0 || p[i] >= Grid.Count || seen[p[i]] || Colors[p[i]] != Colors[p[0]]) return false;
                    seen[p[i]] = true;
                    if (i > 0 && !Adjacent(p[i - 1], p[i])) return false;
                }
            }
            for (int i = 0; i < Grid.Count; i++) if (seen[i] != (Colors[i] >= 0)) return false;
            return true;
        }
    }

    public bool Adjacent(int a, int b)
    {
        var (ac, ar) = Grid.CellOf(a); var (bc, br) = Grid.CellOf(b);
        return Math.Abs(ac - bc) + Math.Abs(ar - br) == 1;
    }

    public IEnumerable<int> Neighbors(int cell)
    {
        var (c, r) = Grid.CellOf(cell);
        if (c > 0) yield return cell - 1;
        if (c < Grid.Columns - 1) yield return cell + 1;
        if (r > 0) yield return cell - Grid.Columns;
        if (r < Grid.Rows - 1) yield return cell + Grid.Columns;
    }

    /// <summary>같은 색 칸을 무작위 경로로 나눔 (경로 길이 maxLength 이하). 빈 칸(Empty)은 건너뜀 → 빈 칸이 없으면 예전과 같은 결과</summary>
    public static LinkPixPuzzle Generate(GridSize grid, int[] colors, int maxLength, ulong seed)
    {
        var rng = new SeededRandom(seed);
        var owner = Enumerable.Repeat(-1, grid.Count).ToArray();
        var paths = new List<List<int>>();
        var probe = new LinkPixPuzzle(grid, colors, []);
        var order = Enumerable.Range(0, grid.Count).ToList();
        rng.Shuffle(order);
        foreach (int start in order)
        {
            if (owner[start] >= 0 || colors[start] < 0) continue;
            int target = 2 + rng.Next(Math.Max(1, maxLength - 1));
            var path = new List<int> { start };
            owner[start] = paths.Count;
            while (path.Count < target)
            {
                var next = probe.Neighbors(path[^1]).Where(n => owner[n] < 0 && colors[n] == colors[start]).ToList();
                if (next.Count == 0) break;
                int pick = next[rng.Next(next.Count)];
                owner[pick] = paths.Count;
                path.Add(pick);
            }
            paths.Add(path);
        }
        // 이웃한 짧은 경로 이어 붙이기 (1이 너무 많지 않게)
        for (int round = 0; round < 3; round++)
            for (int i = 0; i < paths.Count; i++)
            {
                var p = paths[i];
                if (p.Count == 0 || p.Count >= maxLength) continue;
                foreach (int end in new[] { p[^1], p[0] })
                {
                    int j = probe.Neighbors(end).Select(n => owner[n]).FirstOrDefault(o => o != i && o >= 0 && paths[o].Count > 0
                        && colors[paths[o][0]] == colors[p[0]] && paths[o].Count + p.Count <= maxLength
                        && (probe.Adjacent(paths[o][0], end) || probe.Adjacent(paths[o][^1], end)), -1);
                    if (j < 0) continue;
                    var q = paths[j];
                    if (end == p[0]) p.Reverse();                 // p의 끝 = end
                    if (!probe.Adjacent(q[0], p[^1])) q.Reverse();  // q의 시작이 end 옆
                    p.AddRange(q);
                    foreach (int c in q) owner[c] = i;
                    q.Clear();
                    break;
                }
            }
        return new LinkPixPuzzle(grid, colors, paths.Where(p => p.Count > 0).Select(p => p.ToArray()).ToList());
    }

    /// <summary>경로 하나를 가운데서 둘로 나눔 (해가 여러 개일 때 고치기)</summary>
    public LinkPixPuzzle Split(int[] path)
    {
        int i = Paths.FindIndex(p => p.SequenceEqual(path));
        if (i < 0 || path.Length < 2) return this;
        var list = Paths.ToList();
        list.RemoveAt(i);
        int half = path.Length / 2;
        list.Add(path[..half]);
        list.Add(path[half..]);
        return new LinkPixPuzzle(Grid, Colors, list);
    }
}
