using PuzzleBox.Core;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Minesweeper;

/// <summary>
/// 지뢰 배치와 숫자. 첫 칸과 그 둘레는 비움, NoGuess면 첫 칸부터 논리만으로 풀리는 배치를 찾음
/// (시드 + 첫 칸이 같으면 같은 배치: 진행 파일에는 시드와 첫 칸만 저장)
/// </summary>
public sealed class MineField
{
    public const int MaxAttempts = 400;

    public GridSize Grid { get; }
    public bool[] Mines { get; }
    public int[] Counts { get; }
    /// <summary>논리만으로 풀리는 배치인지 (NoGuess로 찾았을 때)</summary>
    public bool Solvable { get; }

    MineField(GridSize grid, bool[] mines, bool solvable)
    {
        Grid = grid;
        Mines = mines;
        Solvable = solvable;
        Counts = new int[grid.Count];
        for (int i = 0; i < grid.Count; i++) Counts[i] = Neighbors(grid, i).Count(n => mines[n]);
    }

    public static IEnumerable<int> Neighbors(GridSize grid, int cell)
    {
        var (c, r) = grid.CellOf(cell);
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int x = c + dx, y = r + dy;
                if (x >= 0 && y >= 0 && x < grid.Columns && y < grid.Rows) yield return grid.IndexOf(x, y);
            }
    }

    /// <param name="shape">그림 모양 칸 마스크 (모양 안 · 밖 배치일 때, 없으면 전체 칸)</param>
    public static MineField Generate(MinesweeperOptions o, ulong seed, int firstCell, bool[]? shape = null)
    {
        var grid = o.Grid;
        var safe = new HashSet<int>(Neighbors(grid, firstCell)) { firstCell };
        var allowed = o.AllowedCells(shape);
        var candidates = Enumerable.Range(0, grid.Count).Where(i => !safe.Contains(i) && (allowed == null || allowed[i])).ToList();
        if (candidates.Count < o.Mines)   // 모양 칸이 모자라면 나머지 칸도 씀
            candidates.AddRange(Enumerable.Range(0, grid.Count).Where(i => !safe.Contains(i) && !candidates.Contains(i)));
        int mines = Math.Min(o.Mines, candidates.Count);

        var rng = new SeededRandom(seed ^ ((ulong)(firstCell + 1) * 0x9E3779B97F4A7C15UL));
        MineField? last = null;
        for (int attempt = 0; attempt < (o.NoGuess ? MaxAttempts : 1); attempt++)
        {
            var pick = candidates.ToList();
            rng.Shuffle(pick);
            var layout = new bool[grid.Count];
            foreach (int i in pick.Take(mines)) layout[i] = true;
            bool solvable = o.NoGuess && MineSolver.Solves(grid, layout, firstCell);
            last = new MineField(grid, layout, solvable);
            if (solvable) break;
        }
        return last!;
    }
}
