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
        var o = new MinesweeperOptions(10, 10, 12, NoGuess: false, Placement: MinePlacement.InShape, Mask: CellMask.Encode(shape));
        var f = MineField.Generate(o, 3, 0);
        for (int i = 0; i < 100; i++) if (f.Mines[i]) Assert.True(shape[i]);
    }
}
