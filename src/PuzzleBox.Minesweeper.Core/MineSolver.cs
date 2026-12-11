using PuzzleBox.Core.Grid;

namespace PuzzleBox.Minesweeper;

/// <summary>
/// 추측 없이 풀리는지 검사 (기획서 3.8). 사람이 쓰는 두 규칙만 반복:
///   1. 숫자 - 확정 지뢰 = 남은 칸 수 → 모두 지뢰 / 숫자 = 확정 지뢰 → 나머지 모두 안전
///   2. 이웃한 두 숫자의 남은 칸이 포함 관계면 차집합으로 판정
/// 지뢰가 아닌 칸을 모두 열 수 있으면 true
/// </summary>
public static class MineSolver
{
    public static bool Solves(GridSize grid, bool[] mines, int first)
    {
        int n = grid.Count;
        var counts = new int[n];
        for (int i = 0; i < n; i++) counts[i] = MineField.Neighbors(grid, i).Count(x => mines[x]);
        var open = new bool[n];
        var flag = new bool[n];
        int safeLeft = n - mines.Count(m => m);

        void Open(int cell)
        {
            var stack = new Stack<int>();
            stack.Push(cell);
            while (stack.Count > 0)
            {
                int c = stack.Pop();
                if (open[c] || flag[c]) continue;
                open[c] = true; safeLeft--;
                if (counts[c] == 0) foreach (int x in MineField.Neighbors(grid, c)) if (!open[x]) stack.Push(x);
            }
        }

        if (mines[first]) return false;
        Open(first);
        bool progress = true;
        while (safeLeft > 0 && progress)
        {
            progress = false;
            // 경계 숫자: (남은 칸 집합, 남은 지뢰 수)
            var constraints = new List<(int[] Cells, int Mines)>();
            for (int c = 0; c < n; c++)
            {
                if (!open[c] || counts[c] == 0) continue;
                var hidden = MineField.Neighbors(grid, c).Where(x => !open[x] && !flag[x]).ToArray();
                if (hidden.Length == 0) continue;
                int left = counts[c] - MineField.Neighbors(grid, c).Count(x => flag[x]);
                if (left == hidden.Length) { foreach (int x in hidden) flag[x] = true; progress = true; }
                else if (left == 0) { foreach (int x in hidden) Open(x); progress = true; }
                else constraints.Add((hidden, left));
            }
            if (progress) continue;
            // 포함 관계 (B ⊇ A): B - A 칸에 지뢰가 (mB - mA)개
            for (int i = 0; i < constraints.Count && !progress; i++)
                for (int j = 0; j < constraints.Count && !progress; j++)
                {
                    if (i == j) continue;
                    var (a, ma) = constraints[i];
                    var (b, mb) = constraints[j];
                    if (a.Length >= b.Length || !a.All(b.Contains)) continue;
                    var rest = b.Except(a).ToArray();
                    if (mb - ma == rest.Length) { foreach (int x in rest) flag[x] = true; progress = true; }
                    else if (mb == ma) { foreach (int x in rest) Open(x); progress = true; }
                }
        }
        return safeLeft == 0;
    }
}
