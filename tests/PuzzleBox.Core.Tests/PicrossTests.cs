using System.Text.Json.Nodes;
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

    [Fact]
    public void Options_OldFields_Ignored_Normalized()
    {
        // 예전 파일: Rows · Cells 저장됨 → 무시 (세로는 그림 비율, 정답 칸은 플레이할 때 픽셀화)
        var old = JsonNode.Parse("{\"size\":15,\"rows\":7,\"threshold\":0.47,\"invert\":true,\"cells\":\"AAAA\"}")!.AsObject();
        var o = PicrossOptions.FromJson(old);
        Assert.Equal(15, o.Size);
        Assert.Equal(0.45f, o.Threshold);
        Assert.True(o.Invert);
        Assert.Equal(new GridSize(15, 9), o.Grid(2520, 1440));
        var json = o.ToJson();
        Assert.False(json.ContainsKey("cells") || json.ContainsKey("rows"));
        Assert.True(JsonNode.DeepEquals(json, PicrossOptions.FromJson(json).ToJson()));
        Assert.Equal(25, PicrossOptions.FromJson(new JsonObject { ["size"] = 40, ["threshold"] = 2 }).Size);
        Assert.Equal(0.95f, PicrossOptions.FromJson(new JsonObject { ["threshold"] = 2 }).Threshold);
        Assert.Equal(new PicrossOptions(), PicrossOptions.FromJson(new JsonObject()));
    }

    [Fact]
    public void Options_Solution_FromLuminance()
    {
        float[] lum = [0.1f, 0.6f, 0.4f];
        Assert.Equal([true, false, true], new PicrossOptions(Threshold: 0.5f).Solution(lum));
        Assert.Equal([false, true, false], new PicrossOptions(Threshold: 0.5f, Invert: true).Solution(lum));
        Assert.Equal([true, false, false], new PicrossOptions(Threshold: 0.3f).Solution(lum));
    }

    [Fact]
    public void Restore_OtherGrid_Rejected()
    {
        var g = new PicrossGame(new GridSize(3, 2), Parse("#.#", "..."));
        Assert.Null(PicrossGame.FromJson(g.ToJson(), new GridSize(2, 3), Parse("#.", "#.", "..")));
        Assert.NotNull(PicrossGame.FromJson(g.ToJson(), new GridSize(3, 2), Parse("#.#", "...")));
        // 예전 상태 (격자 없음): 칸 수만 맞으면 복원
        Assert.NotNull(PicrossGame.FromJson(new JsonObject { ["marks"] = "000000", ["moves"] = 0 }, new GridSize(3, 2), Parse("#.#", "...")));
    }
}
