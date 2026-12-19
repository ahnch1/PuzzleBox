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
            {"columns":17,"rows":12,"colors":99,"maxLength":1,"palette":["#FFFFFF"],"cells":"000","paths":[[0,1]],"unique":true}
            """)!.AsObject();
        var o = LinkPixOptions.FromJson(old);
        Assert.Equal(new LinkPixOptions(15, LinkPixOptions.MaxColors, LinkPixOptions.MinLength), o);
        Assert.Equal(LinkPixMethod.Average, o.Method);                   // 예전 파일: 평균 · 모든 칸 블럭
        Assert.Equal(LinkPixOptions.AllBlocks, o.Threshold);
        var json = o.ToJson();
        Assert.Equal(6, json.Count);                                     // 가로 · 색 수 · 최대 길이 · 방식 · 기준 · 반전만
        Assert.Equal(o, LinkPixOptions.FromJson(json));
        Assert.Equal(new GridSize(20, 11), new LinkPixOptions(20).Grid(2520, 1440));   // 세로는 그림 비율
    }

    [Fact]
    public void Options_Threshold_Normalized()
    {
        var raw = System.Text.Json.Nodes.JsonNode.Parse("""{"columns":15,"method":"quantize","threshold":43,"invert":true}""")!.AsObject();
        var o = LinkPixOptions.FromJson(raw);
        Assert.Equal(LinkPixMethod.Quantize, o.Method);
        Assert.Equal(45, o.Threshold);
        Assert.True(o.Invert);
        Assert.Equal(100, LinkPixOptions.FromJson(System.Text.Json.Nodes.JsonNode.Parse("""{"threshold":250}""")!.AsObject()).Threshold);
        Assert.Equal(0, LinkPixOptions.FromJson(System.Text.Json.Nodes.JsonNode.Parse("""{"threshold":-7}""")!.AsObject()).Threshold);
        Assert.Equal(o, LinkPixOptions.FromJson(o.ToJson()));
    }

    [Fact]
    public void BlockColors_Threshold_Invert()
    {
        int[] palette = [0xFFFFFF, 0x808080, 0x000000];   // 밝기 1 · 0.5 · 0
        Assert.Equal(new[] { true, true, true }, new LinkPixOptions(Threshold: 100).BlockColors(palette));
        Assert.Equal(new[] { true, true, true }, new LinkPixOptions(Threshold: 100, Invert: true).BlockColors(palette));
        Assert.Equal(new[] { false, false, true }, new LinkPixOptions(Threshold: 40).BlockColors(palette));
        Assert.Equal(new[] { true, true, false }, new LinkPixOptions(Threshold: 40, Invert: true).BlockColors(palette));
        Assert.Equal(new[] { false, false, true }, new LinkPixOptions(Threshold: 0).BlockColors(palette));   // 하나도 없으면 가장 어두운 색
        Assert.Equal(new[] { -1, 1, 2, -1 }, new LinkPixOptions(Threshold: 60).ApplyBlocks([0, 1, 2, 0], palette));
    }

    [Fact]
    public void Threshold100_SameAsOldResult()
    {
        // 기준 100%(기본값)면 칸 색이 그대로 → 빈 칸 기능 전에 만든 결과와 같은 경로 (같은 시드)
        var grid = new GridSize(6, 4);
        var index = Enumerable.Range(0, 24).Select(i => i % 6 < 3 ? 0 : (i / 6 < 2 ? 1 : 2)).ToArray();
        var colors = new LinkPixOptions().ApplyBlocks(index, [0xFFFFFF, 0x888888, 0x000000]);
        Assert.Equal(index, colors);
        var p = LinkPixPuzzle.Generate(grid, colors, 5, 5);
        int[][] old = [[18, 12, 6, 7, 13], [4, 10, 11, 5], [17, 16, 22, 23], [15, 21], [19, 20], [3, 9], [0, 1, 2, 8, 14]];
        Assert.Equal(old, p.Paths.ToArray());
        var (u, unique) = LinkPixSolver.MakeUnique(p);
        Assert.True(unique);
        Assert.Equal(old, u.Paths.ToArray());
    }

    /// <summary>10×10, 가운데 원만 블럭(색 0 · 1 두 가지), 바깥은 빈 칸</summary>
    static int[] Disc() => Enumerable.Range(0, 100).Select(i =>
    {
        int c = i % 10, r = i / 10, d = (c - 5) * (c - 5) + (r - 5) * (r - 5);
        return d >= 20 ? LinkPixPuzzle.Empty : d < 6 ? 1 : 0;
    }).ToArray();

    [Fact]
    public void Generate_WithEmpties_SkipsThem_Deterministic()
    {
        var grid = new GridSize(10, 10);
        var colors = Disc();
        var a = LinkPixPuzzle.Generate(grid, colors, 6, 11);
        var b = LinkPixPuzzle.Generate(grid, colors, 6, 11);
        Assert.True(a.IsValid);
        Assert.Equal(a.Paths, b.Paths);
        Assert.Equal(colors.Count(c => c >= 0), a.BlockCount);
        Assert.Equal(a.BlockCount, a.Paths.Sum(p => p.Length));
        Assert.All(a.Paths.SelectMany(p => p), c => Assert.False(a.IsEmpty(c)));   // 빈 칸은 경로에 없음
        Assert.All(a.Clues.Keys, c => Assert.False(a.IsEmpty(c)));                 // 숫자도 없음
        var (u, unique) = LinkPixSolver.MakeUnique(a);
        Assert.True(unique);
        Assert.True(u.IsValid);
        Assert.Equal(1, LinkPixSolver.Solve(u).Count);
        Assert.Equal(u.Paths, LinkPixSolver.MakeUnique(b).Puzzle.Paths);
    }

    [Fact]
    public void IsValid_RejectsPathOverEmpty_OrUncoveredBlock()
    {
        var colors = new[] { 0, LinkPixPuzzle.Empty, 0 };
        var grid = new GridSize(3, 1);
        Assert.True(new LinkPixPuzzle(grid, colors, [[0], [2]]).IsValid);
        Assert.False(new LinkPixPuzzle(grid, colors, [[0, 1, 2]]).IsValid);       // 빈 칸을 덮음
        Assert.False(new LinkPixPuzzle(grid, colors, [[0]]).IsValid);             // 블럭 칸 2가 남음
    }

    [Fact]
    public void Game_WithEmpties_CannotCross_SolvedWithoutThem_RestoreChecks()
    {
        // 3×2: 위 줄 블럭 (0 1 2), 아래 줄 가운데만 블럭 (4), 3 · 5는 빈 칸
        const int E = LinkPixPuzzle.Empty;
        var grid = new GridSize(3, 2);
        var p = new LinkPixPuzzle(grid, [0, 0, 0, E, 0, E], [[0, 1, 2], [4]]);
        Assert.True(p.IsValid);
        var g = new LinkPixGame(p);
        Assert.False(g.CanStep([0], 3));                // 빈 칸으로 못 감
        Assert.False(g.AddLink([2, 5]));
        Assert.True(g.AddLink([0, 1, 2]));
        Assert.False(g.IsSolved);
        Assert.True(g.AddLink([4]));
        Assert.True(g.IsSolved);                        // 빈 칸은 잇지 않아도 완성
        var back = LinkPixGame.FromJson(g.ToJson(), p);
        Assert.NotNull(back);
        Assert.True(back.IsSolved);
        // 같은 격자지만 블럭이 다른 판(다른 기준 밝기)에는 복원하지 않음
        var full = new LinkPixPuzzle(grid, [0, 0, 0, 0, 0, 0], [[0, 1, 2], [3], [4], [5]]);
        Assert.Null(LinkPixGame.FromJson(g.ToJson(), full));
        var json = g.ToJson();
        json.Remove("blocks");                          // 블럭 수가 없는 예전 진행: 연결로만 검사
        Assert.NotNull(LinkPixGame.FromJson(json, p));
        // 빈 칸(1)을 지나는 연결 0 → 1 → 4는 양 끝이 맞아도 거부
        var gap = new LinkPixPuzzle(grid, [0, E, 0, 0, 0, 0], [[0, 3, 4], [2, 5]]);
        Assert.True(gap.IsValid);
        var bad = new System.Text.Json.Nodes.JsonObject { ["links"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonArray(0, 1, 4)), ["moves"] = 1 };
        Assert.Null(LinkPixGame.FromJson(bad, gap));
        bad["links"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonArray(0, 3, 4));
        Assert.NotNull(LinkPixGame.FromJson(bad, gap));
    }

    [Fact]
    public void Game_IsCorrect_ComparesWithAnswerPath()
    {
        // 2×2 한 색, 정답: 위 [0,1] · 아래 [2,3]
        var p = new LinkPixPuzzle(new GridSize(2, 2), Colors("00", "00"), [[0, 1], [2, 3]]);
        var g = new LinkPixGame(p);
        Assert.True(g.IsCorrect([0, 1]));
        Assert.True(g.IsCorrect([1, 0]));   // 방향 무관
        Assert.False(g.IsCorrect([0, 2]));  // 숫자는 맞아도 정답 경로가 아님
    }

    [Fact]
    public void Game_LinkAllOnes_OneUndoStep()
    {
        // 1 · 1 · 2(두 칸)
        var p = new LinkPixPuzzle(new GridSize(4, 1), Colors("0000"), [[0], [1], [2, 3]]);
        var g = new LinkPixGame(p);
        Assert.True(g.HasOpenOnes);
        Assert.Equal(2, g.LinkAllOnes());
        Assert.False(g.HasOpenOnes);
        Assert.Equal(0, g.LinkAllOnes());
        Assert.Equal(1, g.Moves);
        Assert.True(g.OwnerOf(0) >= 0 && g.OwnerOf(1) >= 0);
        Assert.True(g.Undo());
        Assert.True(g.OwnerOf(0) < 0 && g.OwnerOf(1) < 0);
        Assert.True(g.HasOpenOnes);
    }
}
