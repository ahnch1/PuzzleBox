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
        Assert.Equal(80, p.Paths.Sum(x => x.Length));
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
        Assert.NotNull(back);
        Assert.True(back.IsSolved);
        Assert.True(g.RemoveAt(1));
        Assert.False(g.IsSolved);
        g.Undo();
        Assert.True(g.IsSolved);
    }

    [Fact]
    public void Restore_RejectsOtherGrid_OrInvalidLinks()
    {
        var p = new LinkPixPuzzle(new GridSize(3, 1), Colors("000"), [[0, 1, 2]]);
        var g = new LinkPixGame(p);
        g.AddLink([0, 1, 2]);
        var other = new LinkPixPuzzle(new GridSize(1, 3), Colors("0", "0", "0"), [[0, 1, 2]]);
        Assert.Null(LinkPixGame.FromJson(g.ToJson(), other));           // 칸 수는 같지만 격자가 다름
        var split = new LinkPixPuzzle(new GridSize(3, 1), Colors("000"), [[0], [1, 2]]);
        Assert.Null(LinkPixGame.FromJson(g.ToJson(), split));           // 다른 시드로 만든 판: 연결이 맞지 않음
        Assert.Null(LinkPixGame.FromJson(new System.Text.Json.Nodes.JsonObject(), p));
    }

    [Fact]
    public void Solver_SameCellsDifferentRoute_CountsOnce()
    {
        // 3×3 한 색, 0 → 8 아홉 칸 경로: 길은 둘이지만 칸 묶음이 같아 같은 그림
        var p = new LinkPixPuzzle(new GridSize(3, 3), Colors("000", "000", "000"), [[0, 1, 2, 5, 4, 3, 6, 7, 8]]);
        Assert.Equal(1, LinkPixSolver.Solve(p).Count);
        var (_, unique) = LinkPixSolver.MakeUnique(p);
        Assert.True(unique);
    }

    [Fact]
    public void Options_StoreOnlySettings_IgnoreOldFields_AndNormalize()
    {
        var old = System.Text.Json.Nodes.JsonNode.Parse("""
            {"columns":17,"rows":12,"colors":9,"maxLength":1,"palette":["#FFFFFF"],"cells":"000","paths":[[0,1]],"unique":true}
            """)!.AsObject();
        var o = LinkPixOptions.FromJson(old);
        Assert.Equal(new LinkPixOptions(15, LinkPixOptions.MaxColors, LinkPixOptions.MinLength), o);
        var json = o.ToJson();
        Assert.Equal(3, json.Count);                                     // 가로 · 색 수 · 최대 길이만
        Assert.Equal(o, LinkPixOptions.FromJson(json));
        Assert.Equal(new GridSize(20, 11), new LinkPixOptions(20).Grid(2520, 1440));   // 세로는 그림 비율
    }
}
