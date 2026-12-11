using PuzzleBox.Core.Grid;
using PuzzleBox.Picross;

namespace PuzzleBox.Core.Tests;

public class PicrossTests
{
    static bool[] Parse(params string[] rows) => rows.SelectMany(r => r.Select(ch => ch == '#')).ToArray();

    [Fact]
    public void Clues_AreRuns()
    {
        var grid = new GridSize(5, 2);
        var c = new PicrossClues(grid, Parse("##.#.", "....."));
        Assert.Equal([2, 1], c.RowClues[0]);
        Assert.Empty(c.RowClues[1]);
        Assert.Equal([1], c.ColumnClues[0]);
    }

    [Fact]
    public void LineSolver_Overlap()
    {
        // 길이 5, 힌트 4 → 가운데 3칸은 반드시 칠함
        var r = PicrossSolver.SolveLine([4], new sbyte[5])!;
        Assert.Equal(new sbyte[] { 0, 1, 1, 1, 0 }, r);
        Assert.Null(PicrossSolver.SolveLine([3, 3], new sbyte[5]));
    }

    [Fact]
    public void Unique_Picture_Solves()
    {
        var grid = new GridSize(5, 5);
        var frame = Parse("#####", "#...#", "#.#.#", "#...#", "#####");   // 테두리 + 가운데 점: 줄 논리로 풀림
        Assert.True(PicrossSolver.Solve(new PicrossClues(grid, frame)).Unique);
        // A: 해는 하나지만 줄 하나씩으로는 못 풂 → 추측 필요로 판정 (위 · 아래 줄 칸이 남음)
        var a = Parse(".###.", "#...#", "#####", "#...#", "#...#");
        var res = PicrossSolver.Solve(new PicrossClues(grid, a));
        Assert.False(res.Unique);
        Assert.All(res.Undetermined, i => Assert.True(i / 5 is 0 or 4));
    }

    [Fact]
    public void Ambiguous_ReportsCells()
    {
        // 대각선 두 칸: 반대 대각선도 같은 힌트 → 4칸 모두 불확정
        var grid = new GridSize(2, 2);
        var res = PicrossSolver.Solve(new PicrossClues(grid, Parse("#.", ".#")));
        Assert.False(res.Unique);
        Assert.Equal(4, res.Undetermined.Length);
    }

    [Fact]
    public void Game_FillStrokeUndo_Solve()
    {
        var grid = new GridSize(3, 1);
        var g = new PicrossGame(grid, Parse("#.#"));
        g.BeginStroke(); g.Set(0, PicrossMark.Filled); g.Set(1, PicrossMark.Cross); g.EndStroke();
        Assert.False(g.IsSolved);
        Assert.True(g.ColumnDone(1));
        g.BeginStroke(); g.Set(2, PicrossMark.Filled); g.EndStroke();
        Assert.True(g.IsSolved);
        var back = PicrossGame.FromJson(g.ToJson(), grid, Parse("#.#"))!;
        Assert.True(back.IsSolved);
        g.Undo();
        Assert.False(g.IsSolved);
        Assert.Equal(3, g.Moves);
    }
}
