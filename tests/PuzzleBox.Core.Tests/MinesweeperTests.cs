using PuzzleBox.Core.Grid;
using PuzzleBox.Minesweeper;

namespace PuzzleBox.Core.Tests;

public class MinesweeperTests
{
    [Fact]
    public void FirstClick_IsSafe_AndOpensArea()
    {
        var o = new MinesweeperOptions(10, 10, 15);
        var g = new MinesweeperGame(o, 1);
        Assert.Equal(MinesweeperGame.Result.Opened, g.Open(55));
        Assert.Equal(0, g.Count(55));          // 둘레도 비어 있어 0
        Assert.True(Enumerable.Range(0, 100).Count(i => g[i] == CellState.Open) >= 9);
        Assert.Equal(15, g.Field!.Mines.Count(m => m));
    }

    [Fact]
    public void NoGuess_LayoutIsSolvableByLogic()
    {
        var o = new MinesweeperOptions(16, 16, 40, NoGuess: true);
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var f = MineField.Generate(o, seed, 100);
            Assert.True(f.Solvable);
            Assert.True(MineSolver.Solves(o.Grid, f.Mines, 100));
        }
    }

    [Fact]
    public void Solver_RejectsFiftyFifty()
    {
        // 4×2: 오른쪽 열 두 칸 중 하나가 지뢰. 옆 숫자 1, 1은 두 칸 모두에 닿아 구분 못 함
        var grid = new GridSize(4, 2);
        var mines = new bool[8];
        mines[grid.IndexOf(3, 0)] = true;
        Assert.False(MineSolver.Solves(grid, mines, grid.IndexOf(0, 0)));
        // 3×1 끝 칸이 지뢰: 왼쪽 끝에서 열면 숫자 1로 확정돼 풀림
        var g3 = new GridSize(3, 1);
        Assert.True(MineSolver.Solves(g3, [false, false, true], 0));
    }

    [Fact]
    public void Mine_CostsLife_FlagsAndChord_Restore()
    {
        var o = new MinesweeperOptions(10, 10, 20, Lives: 2, NoGuess: false);
        var g = new MinesweeperGame(o, 7);
        g.Open(0);
        int mine = Enumerable.Range(0, 100).First(i => g.Field!.Mines[i]);
        Assert.True(g.ToggleFlag(mine));
        Assert.Equal(MinesweeperGame.Result.None, g.Open(mine));   // 깃발 칸은 안 열림
        g.ToggleFlag(mine);
        Assert.Equal(MinesweeperGame.Result.Exploded, g.Open(mine));
        Assert.Equal(1, g.LivesLeft);
        Assert.False(g.IsLost);

        var back = MinesweeperGame.FromJson(g.ToJson(), o)!;
        Assert.Equal(g.LivesLeft, back.LivesLeft);
        for (int i = 0; i < 100; i++) { Assert.Equal(g[i], back[i]); Assert.Equal(g.Field!.Mines[i], back.Field!.Mines[i]); }

        // 모든 안전 칸 열면 완성
        for (int i = 0; i < 100; i++) if (!g.Field!.Mines[i]) g.Open(i);
        Assert.True(g.IsSolved);
    }

    [Fact]
    public void Placement_InShape_KeepsMinesInside()
    {
        var shape = Enumerable.Range(0, 100).Select(i => i % 10 >= 5).ToArray();   // 오른쪽 반
        var o = new MinesweeperOptions(10, 10, 12, NoGuess: false, Placement: MinePlacement.InShape);
        var f = MineField.Generate(o, 3, 0, shape);
        for (int i = 0; i < 100; i++) if (f.Mines[i]) Assert.True(shape[i]);
        var outside = MineField.Generate(o with { Placement = MinePlacement.OutsideShape }, 3, 0, shape);
        for (int i = 0; i < 100; i++) if (outside.Mines[i]) Assert.False(shape[i]);
        // 같은 시드 · 첫 칸 · 모양이면 같은 배치 (게임 복원도 같은 모양으로)
        var g = new MinesweeperGame(o, 3, shape);
        g.Open(0);
        var back = MinesweeperGame.FromJson(g.ToJson(), o, shape)!;
        Assert.Equal(g.Field!.Mines, back.Field!.Mines);
    }

    [Fact]
    public void Options_IgnoreOldMask_AndClamp()
    {
        var old = System.Text.Json.Nodes.JsonNode.Parse("""
            {"columns":40,"rows":5,"mines":9999,"lives":0,"noGuess":false,"placement":"inShape","mask":"AAAA"}
            """)!.AsObject();
        var o = MinesweeperOptions.FromJson(old);
        Assert.Equal(new MinesweeperOptions(30, 10, MinesweeperOptions.MaxMines(30, 10), 1, false, MinePlacement.InShape), o);
        var json = o.ToJson();
        Assert.False(json.ContainsKey("mask"));
        Assert.Equal(o, MinesweeperOptions.FromJson(json));
        Assert.Null(o.AllowedCells(null));                         // 모양이 없으면 전체 칸
        Assert.Null(o.AllowedCells(new bool[10]));                 // 칸 수가 다르면 전체 칸
    }

    [Fact]
    public void Restore_RejectsOtherSettings()
    {
        var o = new MinesweeperOptions(10, 20, 15, NoGuess: false);
        var g = new MinesweeperGame(o, 5);
        g.Open(0);
        var state = g.ToJson();
        Assert.NotNull(MinesweeperGame.FromJson(state, o));
        Assert.Null(MinesweeperGame.FromJson(state, o with { Columns = 20, Rows = 10 }));   // 칸 수는 같지만 모양이 다름
        Assert.Null(MinesweeperGame.FromJson(state, o with { Mines = 20 }));
        Assert.Null(MinesweeperGame.FromJson(state, o with { Rows = 10 }));
    }
}
