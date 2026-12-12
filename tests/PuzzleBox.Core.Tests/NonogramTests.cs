using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;
using PuzzleBox.Nonogram;

namespace PuzzleBox.Core.Tests;

public class NonogramTests
{
    static bool[] Parse(params string[] rows) => rows.SelectMany(r => r.Select(ch => ch == '#')).ToArray();

    [Fact]
    public void Clues_AreRuns()
    {
        var grid = new GridSize(5, 2);
        var c = new NonogramClues(grid, Parse("##.#.", "....."));
        Assert.Equal([2, 1], c.RowClues[0]);
        Assert.Empty(c.RowClues[1]);
        Assert.Equal([1], c.ColumnClues[0]);
    }

    [Fact]
    public void LineSolver_Overlap()
    {
        // 길이 5, 힌트 4 → 가운데 3칸은 반드시 칠함
        var r = NonogramSolver.SolveLine([4], new sbyte[5])!;
        Assert.Equal(new sbyte[] { 0, 1, 1, 1, 0 }, r);
        Assert.Null(NonogramSolver.SolveLine([3, 3], new sbyte[5]));
    }

    [Fact]
    public void Unique_Picture_Solves()
    {
        var grid = new GridSize(5, 5);
        var frame = Parse("#####", "#...#", "#.#.#", "#...#", "#####");   // 테두리 + 가운데 점: 줄 논리로 풀림
        Assert.True(NonogramSolver.Solve(new NonogramClues(grid, frame)).Unique);
        // A: 해는 하나지만 줄 하나씩으로는 못 풂 → 추측 필요로 판정 (위 · 아래 줄 칸이 남음)
        var a = Parse(".###.", "#...#", "#####", "#...#", "#...#");
        var res = NonogramSolver.Solve(new NonogramClues(grid, a));
        Assert.False(res.Unique);
        Assert.All(res.Undetermined, i => Assert.True(i / 5 is 0 or 4));
    }

    [Fact]
    public void Ambiguous_ReportsCells()
    {
        // 대각선 두 칸: 반대 대각선도 같은 힌트 → 4칸 모두 불확정
        var grid = new GridSize(2, 2);
        var res = NonogramSolver.Solve(new NonogramClues(grid, Parse("#.", ".#")));
        Assert.False(res.Unique);
        Assert.Equal(4, res.Undetermined.Length);
    }

    [Fact]
    public void Game_FillStrokeUndo_Solve()
    {
        var grid = new GridSize(3, 1);
        var g = new NonogramGame(grid, Parse("#.#"));
        g.BeginStroke(); g.Set(0, NonogramMark.Filled); g.Set(1, NonogramMark.Cross); g.EndStroke();
        Assert.False(g.IsSolved);
        Assert.True(g.ColumnDone(1));
        g.BeginStroke(); g.Set(2, NonogramMark.Filled); g.EndStroke();
        Assert.True(g.IsSolved);
        var back = NonogramGame.FromJson(g.ToJson(), grid, Parse("#.#"))!;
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
        var o = NonogramOptions.FromJson(old);
        Assert.Equal(15, o.Size);
        Assert.Equal(0.45f, o.Threshold);
        Assert.True(o.Invert);
        Assert.Equal(NonogramMethod.Average, o.Method);   // 방식이 없는 예전 설정 = 평균 (예전과 같은 정답)
        Assert.Equal(4, o.Colors);
        Assert.Equal(new GridSize(15, 9), o.Grid(2520, 1440));
        var json = o.ToJson();
        Assert.False(json.ContainsKey("cells") || json.ContainsKey("rows"));
        Assert.True(JsonNode.DeepEquals(json, NonogramOptions.FromJson(json).ToJson()));
        Assert.Equal(25, NonogramOptions.FromJson(new JsonObject { ["size"] = 40, ["threshold"] = 2 }).Size);
        Assert.Equal(0.95f, NonogramOptions.FromJson(new JsonObject { ["threshold"] = 2 }).Threshold);
        Assert.Equal(new NonogramOptions(), NonogramOptions.FromJson(new JsonObject()));
    }

    [Fact]
    public void Options_Solution_FromLuminance()
    {
        float[] lum = [0.1f, 0.6f, 0.4f];
        Assert.Equal([true, false, true], new NonogramOptions(Threshold: 0.5f).Solution(lum));
        Assert.Equal([false, true, false], new NonogramOptions(Threshold: 0.5f, Invert: true).Solution(lum));
        Assert.Equal([true, false, false], new NonogramOptions(Threshold: 0.3f).Solution(lum));
    }

    [Fact]
    public void Options_Method_Colors_Normalized()
    {
        // 설정이 아예 없으면 기본값 (양자화, 4색)
        Assert.Equal(NonogramMethod.Quantize, NonogramOptions.FromJson(null).Method);
        var q = new NonogramOptions(Size: 20, Threshold: 0.35f, Method: NonogramMethod.Quantize, Colors: 6);
        var json = q.ToJson();
        Assert.Equal("quantize", (string?)json["method"]);
        Assert.Equal(q, NonogramOptions.FromJson(json));
        Assert.True(JsonNode.DeepEquals(json, NonogramOptions.FromJson(json).ToJson()));
        Assert.Equal(NonogramMethod.Average, NonogramOptions.FromJson(new NonogramOptions(Method: NonogramMethod.Average).ToJson()).Method);
        // 색 수 2~16으로 맞춤
        Assert.Equal(2, NonogramOptions.FromJson(new JsonObject { ["method"] = "quantize", ["colors"] = 1 }).Colors);
        Assert.Equal(16, NonogramOptions.FromJson(new JsonObject { ["method"] = "quantize", ["colors"] = 40 }).Colors);
        // 알 수 없는 방식 값 → 기본값
        Assert.Equal(new NonogramOptions(), NonogramOptions.FromJson(new JsonObject { ["method"] = 7 }));
    }

    [Fact]
    public void Quantize_Threshold_SelectsColors()
    {
        // 팔레트 밝은 색부터: 흰색(100%) · 회색(50%) · 검정(0%)
        var blocks = new BlockImage(new GridSize(3, 2), [0xFFFFFF, 0x808080, 0x000000], [0, 1, 2, 2, 1, 0]);
        var dark = new NonogramOptions(Threshold: 0.3f);
        Assert.Equal([false, false, true, true, false, false], dark.Solution(blocks));
        Assert.Equal([false, false, true], dark.BlockColors(blocks));
        Assert.Equal(33, NonogramOptions.DensityPercent(dark.Solution(blocks)));
        // 기준을 올리면 회색도 블럭 → 밀도가 늘어남
        var more = new NonogramOptions(Threshold: 0.55f);
        Assert.Equal([false, true, true, true, true, false], more.Solution(blocks));
        Assert.Equal(67, NonogramOptions.DensityPercent(more.Solution(blocks)));
        // 반전: 기준 이상인 밝은 색만
        Assert.Equal([true, false, false, false, false, true], new NonogramOptions(Threshold: 0.55f, Invert: true).Solution(blocks));
        // 가장 낮은 기준(5%)에서도 검정(0%)은 블럭: 가장 어두운 색만 남음
        Assert.Equal(33, NonogramOptions.DensityPercent(new NonogramOptions(Threshold: 0.05f).Solution(blocks)));
        Assert.Equal(0, NonogramOptions.DensityPercent(new NonogramOptions(Threshold: 0f).Solution(blocks)));
    }

    [Fact]
    public void Restore_OtherSolution_Rejected()
    {
        // 같은 격자라도 정답 칸이 달라지면 (그림 · 방식 · 기준이 바뀜) 복원하지 않음
        var grid = new GridSize(3, 1);
        var state = new NonogramGame(grid, Parse("#.#")).ToJson();
        Assert.NotNull(NonogramGame.FromJson(state, grid, Parse("#.#")));
        Assert.Null(NonogramGame.FromJson(state, grid, Parse("##.")));
        Assert.NotEqual(NonogramGame.Fingerprint(Parse("#.#")), NonogramGame.Fingerprint(Parse("##.")));
        // 지문이 없는 예전 상태는 그대로 복원
        Assert.NotNull(NonogramGame.FromJson(new JsonObject { ["marks"] = "000", ["moves"] = 0, ["columns"] = 3, ["rows"] = 1 }, grid, Parse("##.")));
    }

    [Fact]
    public void Restore_OtherGrid_Rejected()
    {
        var g = new NonogramGame(new GridSize(3, 2), Parse("#.#", "..."));
        Assert.Null(NonogramGame.FromJson(g.ToJson(), new GridSize(2, 3), Parse("#.", "#.", "..")));
        Assert.NotNull(NonogramGame.FromJson(g.ToJson(), new GridSize(3, 2), Parse("#.#", "...")));
        // 예전 상태 (격자 없음): 칸 수만 맞으면 복원
        Assert.NotNull(NonogramGame.FromJson(new JsonObject { ["marks"] = "000000", ["moves"] = 0 }, new GridSize(3, 2), Parse("#.#", "...")));
    }
}
