using PuzzleBox.Core.Grid;
using PuzzleBox.LinkPix;

namespace PuzzleBox.Core.Tests;

public class LinkPixTests
{
    static int[] Colors(params string[] rows) => rows.SelectMany(r => r.Select(ch => ch - '0')).ToArray();

    [Fact]
    public void Generate_CoversAllCells_SameColorPaths()
    {
        var grid = new GridSize(10, 8);
        var colors = Enumerable.Range(0, 80).Select(i => (i % 10 < 4 ? 0 : 1) + (i / 10 >= 5 ? 1 : 0)).ToArray();
        var p = LinkPixPuzzle.Generate(grid, colors, 6, 7);
        Assert.True(p.IsValid);
        Assert.All(p.Paths, path => Assert.InRange(path.Length, 1, 6));
        Assert.Equal(p.Paths.Sum(x => x.Length), 80);
    }

    [Fact]
    public void Solver_FindsAmbiguity_AndMakeUniqueFixes()
    {
        // 2×2 한 색, 경로 둘 (위 2, 아래 2): 세로로 이어도 같은 숫자 → 해 2개
        var grid = new GridSize(2, 2);
        var p = new LinkPixPuzzle(grid, Colors("00", "00"), [[0, 1], [2, 3]]);
        var r = LinkPixSolver.Solve(p);
        Assert.Equal(2, r.Count);
        var (fixedP, unique) = LinkPixSolver.MakeUnique(p);
        Assert.True(unique);
        Assert.True(fixedP.IsValid);
    }

    [Fact]
    public void Generated_MadeUnique_IsSolvable()
    {
        var grid = new GridSize(10, 10);
        var colors = Enumerable.Range(0, 100).Select(i => { int c = i % 10, r = i / 10; return (c - 5) * (c - 5) + (r - 5) * (r - 5) < 12 ? 1 : 0; }).ToArray();
        var (p, unique) = LinkPixSolver.MakeUnique(LinkPixPuzzle.Generate(grid, colors, 6, 3));
        Assert.True(unique);
        Assert.Equal(1, LinkPixSolver.Solve(p).Count);
    }

    [Fact]
    public void Game_LinkRules_Undo_Restore()
    {
        var grid = new GridSize(3, 1);
        var p = new LinkPixPuzzle(grid, Colors("000"), [[0, 1, 2]]);
        var g = new LinkPixGame(p);
        Assert.True(g.CanStep([0], 1));
        Assert.False(g.CanStep([0, 1, 2], 1));
        Assert.False(g.AddLink([0, 1]));            // 길이 모자람
        Assert.True(g.AddLink([0, 1, 2]));
        Assert.True(g.IsSolved);
        var back = LinkPixGame.FromJson(g.ToJson(), p);
        Assert.True(back.IsSolved);
        Assert.True(g.RemoveAt(1));
        Assert.False(g.IsSolved);
        g.Undo();
        Assert.True(g.IsSolved);
    }
}
