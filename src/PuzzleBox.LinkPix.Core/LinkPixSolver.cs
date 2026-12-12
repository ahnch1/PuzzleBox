namespace PuzzleBox.LinkPix;

/// <summary>
/// 해 개수 세기 (기획서 3.5: 해가 하나뿐인지 검사). 숫자 칸마다 가능한 경로(같은 숫자 · 색 끝, 숫자 칸을 지나지 않음)를
/// 모두 만든 뒤(빈 칸은 지나가지 않음), 블럭 칸을 모두 한 번씩 덮는 조합을 되짚기로 찾음 (경로 후보가 가장 적은 숫자부터, 막힌 칸이 생기면 되돌림)
/// </summary>
public static class LinkPixSolver
{
    public sealed record Result(int Count, List<int[]>? Other, bool Complete);

    public static Result Solve(LinkPixPuzzle puzzle, int nodeLimit = 400_000)
    {
        var grid = puzzle.Grid;
        var clues = puzzle.Clues;
        var cands = new List<int[]>();
        foreach (var (a, clue) in clues)
        {
            if (clue.Number == 1) { cands.Add([a]); continue; }
            var targets = clues.Where(kv => kv.Key > a && kv.Value == clue).Select(kv => kv.Key).ToList();
            if (targets.Count > 0) Enumerate(puzzle, a, clue.Number, targets, cands);
        }
        var cellPaths = new List<int>[grid.Count];
        for (int i = 0; i < grid.Count; i++) cellPaths[i] = new();
        for (int k = 0; k < cands.Count; k++) foreach (int c in cands[k]) cellPaths[c].Add(k);

        var alive = cellPaths.Select(l => l.Count).ToArray();
        var conflict = new int[cands.Count];
        var covered = new bool[grid.Count];
        for (int i = 0; i < grid.Count; i++) covered[i] = puzzle.IsEmpty(i);   // 빈 칸은 덮지 않아도 됨
        var chosen = new List<int>();
        int found = 0, nodes = 0;
        bool truthSeen = false;
        List<int[]>? other = null;
        var truth = puzzle.Paths.Select(p => string.Join(",", p.Order())).ToHashSet();

        bool Search()
        {
            if (++nodes > nodeLimit) return true;   // 중단
            int best = -1, bestCount = int.MaxValue;
            foreach (int cell in clues.Keys)
                if (!covered[cell] && alive[cell] < bestCount) { best = cell; bestCount = alive[cell]; }
            if (best < 0)
            {
                if (covered.All(c => c))
                {
                    // 정답과 칸 묶음이 같고 길만 다른 해는 같은 그림이므로 한 번만 셈
                    var sol = chosen.Select(k => cands[k]).ToList();
                    if (sol.Any(p => !truth.Contains(string.Join(",", p.Order())))) { found++; other ??= sol; }
                    else if (!truthSeen) { found++; truthSeen = true; }
                }
                return found >= 2;
            }
            if (bestCount == 0) return false;
            foreach (int k in cellPaths[best].ToList())
            {
                if (conflict[k] != 0) continue;
                var touched = Take(k);
                chosen.Add(k);
                bool stop = !touched.Any(c => !covered[c] && alive[c] == 0) && Search();
                chosen.RemoveAt(chosen.Count - 1);
                Release(k);
                if (stop) return true;
            }
            return false;
        }

        List<int> Take(int k)
        {
            var touched = new List<int>();
            foreach (int c in cands[k]) covered[c] = true;
            foreach (int c in cands[k])
                foreach (int q in cellPaths[c])
                {
                    if (conflict[q]++ == 0) foreach (int y in cands[q]) { alive[y]--; touched.Add(y); }
                }
            return touched;
        }

        void Release(int k)
        {
            foreach (int c in cands[k])
                foreach (int q in cellPaths[c])
                    if (--conflict[q] == 0) foreach (int y in cands[q]) alive[y]++;
            foreach (int c in cands[k]) covered[c] = false;
        }

        Search();
        return new Result(found, other, nodes <= nodeLimit);
    }

    /// <summary>a에서 시작해 length칸으로 targets 중 하나에 끝나는 경로 (중간은 숫자 없는 칸)</summary>
    static void Enumerate(LinkPixPuzzle p, int a, int length, List<int> targets, List<int[]> output)
    {
        var path = new List<int> { a };
        var used = new HashSet<int> { a };
        var tset = targets.ToHashSet();
        int Dist(int x, int y) { var (xc, xr) = p.Grid.CellOf(x); var (yc, yr) = p.Grid.CellOf(y); return Math.Abs(xc - yc) + Math.Abs(xr - yr); }

        void Dfs(int cur)
        {
            int left = length - path.Count;   // 남은 칸 수
            if (left == 0) { if (tset.Contains(cur)) output.Add(path.ToArray()); return; }
            if (!targets.Any(t => Dist(cur, t) <= left && (left - Dist(cur, t)) % 2 == 0)) return;
            foreach (int n in p.Neighbors(cur))
            {
                if (used.Contains(n) || p.IsEmpty(n)) continue;   // 빈 칸은 지나갈 수 없음
                bool isClue = p.Clues.ContainsKey(n);
                if (isClue && !(left == 1 && tset.Contains(n))) continue;
                path.Add(n); used.Add(n);
                Dfs(n);
                path.RemoveAt(path.Count - 1); used.Remove(n);
            }
        }
        Dfs(a);
    }

    /// <summary>해가 하나가 될 때까지 다른 해와 다른 정답 경로를 둘로 나눔 (최대 rounds번)</summary>
    public static (LinkPixPuzzle Puzzle, bool Unique) MakeUnique(LinkPixPuzzle puzzle, int rounds = 60)
    {
        for (int i = 0; i < rounds; i++)
        {
            var r = Solve(puzzle);
            if (!r.Complete) return (puzzle, false);
            if (r.Count <= 1) return (puzzle, r.Count == 1);
            var otherSet = r.Other!.Select(p => string.Join(",", p.Order())).ToHashSet();
            var differ = puzzle.Paths.Where(p => p.Length > 1 && !otherSet.Contains(string.Join(",", p.Order()))).OrderByDescending(p => p.Length).FirstOrDefault();
            if (differ == null) return (puzzle, false);
            puzzle = puzzle.Split(differ);
        }
        return (puzzle, false);
    }
}
