using PuzzleBox.Core.Grid;

namespace PuzzleBox.Nonogram;

/// <summary>줄마다 칠한 칸 묶음 길이 (숫자 힌트)</summary>
public sealed class NonogramClues
{
    public GridSize Grid { get; }
    public int[][] RowClues { get; }
    public int[][] ColumnClues { get; }

    public NonogramClues(GridSize grid, bool[] filled)
    {
        Grid = grid;
        RowClues = Enumerable.Range(0, grid.Rows).Select(r => Runs(Enumerable.Range(0, grid.Columns).Select(c => filled[grid.IndexOf(c, r)]))).ToArray();
        ColumnClues = Enumerable.Range(0, grid.Columns).Select(c => Runs(Enumerable.Range(0, grid.Rows).Select(r => filled[grid.IndexOf(c, r)]))).ToArray();
    }

    public static int[] Runs(IEnumerable<bool> line)
    {
        var runs = new List<int>();
        int n = 0;
        foreach (bool f in line)
        {
            if (f) n++;
            else if (n > 0) { runs.Add(n); n = 0; }
        }
        if (n > 0) runs.Add(n);
        return runs.ToArray();
    }
}
