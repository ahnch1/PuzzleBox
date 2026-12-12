using PuzzleBox.Core.Grid;

namespace PuzzleBox.Nonogram;

/// <summary>
/// 줄 단위 논리 풀이 (기획서 3.4: 해가 하나뿐인지 자동 검사). 각 줄에서 가능한 모든 배치를 따져
/// 반드시 칠해지는 / 반드시 비는 칸을 확정하고, 더 바뀌지 않을 때까지 반복.
/// 모두 확정되면 해가 하나 (추측 없이 풀림), 남은 칸이 있으면 그 칸을 수정 후보로 돌려줌
/// </summary>
public static class NonogramSolver
{
    public const sbyte Unknown = 0, Filled = 1, Empty = -1;

    public sealed record Result(bool Unique, sbyte[] Cells, int[] Undetermined);

    public static Result Solve(NonogramClues clues)
    {
        var grid = clues.Grid;
        var cells = new sbyte[grid.Count];
        bool changed = true, broken = false;
        while (changed && !broken)
        {
            changed = false;
            for (int r = 0; r < grid.Rows && !broken; r++)
                changed |= Apply(cells, clues.RowClues[r], Enumerable.Range(0, grid.Columns).Select(c => grid.IndexOf(c, r)).ToArray(), ref broken);
            for (int c = 0; c < grid.Columns && !broken; c++)
                changed |= Apply(cells, clues.ColumnClues[c], Enumerable.Range(0, grid.Rows).Select(r => grid.IndexOf(c, r)).ToArray(), ref broken);
        }
        var undetermined = Enumerable.Range(0, grid.Count).Where(i => cells[i] == Unknown).ToArray();
        return new Result(!broken && undetermined.Length == 0, cells, undetermined);
    }

    static bool Apply(sbyte[] cells, int[] clue, int[] index, ref bool broken)
    {
        var line = index.Select(i => cells[i]).ToArray();
        var solved = SolveLine(clue, line);
        if (solved == null) { broken = true; return false; }
        bool changed = false;
        for (int i = 0; i < index.Length; i++)
            if (line[i] == Unknown && solved[i] != Unknown) { cells[index[i]] = solved[i]; changed = true; }
        return changed;
    }

    /// <summary>
    /// 한 줄 풀기: 앞쪽 DP(f) · 뒤쪽 DP(g)로 전체가 가능한 전이만 골라 칸마다 칠할 수 있는지 / 비울 수 있는지 계산.
    /// 모순이면 null
    /// </summary>
    public static sbyte[]? SolveLine(int[] clue, sbyte[] known)
    {
        int n = known.Length, k = clue.Length;
        // f[i, j]: 앞 i칸에 앞 j묶음을 놓을 수 있음 (i칸째부터 다음 배치 시작 가능)
        var f = new bool[n + 2, k + 1];
        f[0, 0] = true;
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= k; j++)
            {
                if (!f[i, j] || i >= n) continue;
                if (known[i] != Filled) f[i + 1, j] = true;
                if (j < k && Fits(known, i, clue[j])) f[Next(i, clue[j], n), j + 1] = true;
            }
        if (!f[n, k]) return null;

        // g[i, j]: i칸째부터 j묶음 이후를 끝까지 놓을 수 있음
        var g = new bool[n + 2, k + 1];
        g[n, k] = true;
        for (int i = n - 1; i >= 0; i--)
            for (int j = k; j >= 0; j--)
            {
                bool ok = known[i] != Filled && g[i + 1, j];
                if (!ok && j < k && Fits(known, i, clue[j])) ok = g[Next(i, clue[j], n), j + 1];
                g[i, j] = ok;
            }

        var canFill = new bool[n];
        var canEmpty = new bool[n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= k; j++)
            {
                if (!f[i, j]) continue;
                if (known[i] != Filled && g[i + 1, j]) canEmpty[i] = true;
                if (j < k && Fits(known, i, clue[j]) && g[Next(i, clue[j], n), j + 1])
                {
                    for (int x = i; x < i + clue[j]; x++) canFill[x] = true;
                    if (i + clue[j] < n) canEmpty[i + clue[j]] = true;
                }
            }

        var result = new sbyte[n];
        for (int i = 0; i < n; i++)
        {
            if (!canFill[i] && !canEmpty[i]) return null;
            result[i] = canFill[i] && !canEmpty[i] ? Filled : canEmpty[i] && !canFill[i] ? Empty : Unknown;
        }
        return result;
    }

    /// <summary>i부터 len칸 묶음을 놓을 수 있음 (빈 칸 없음, 바로 뒤가 칠한 칸 아님)</summary>
    static bool Fits(sbyte[] known, int i, int len)
    {
        if (i + len > known.Length) return false;
        for (int x = i; x < i + len; x++) if (known[x] == Empty) return false;
        return i + len == known.Length || known[i + len] != Filled;
    }

    static int Next(int i, int len, int n) => i + len == n ? n : i + len + 1;
}
