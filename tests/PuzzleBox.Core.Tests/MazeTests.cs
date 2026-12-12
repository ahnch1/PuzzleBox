using PuzzleBox.Core.Grid;
using PuzzleBox.Maze;

namespace PuzzleBox.Core.Tests;

public class MazeTests
{
    static int OpenEdges(MazeGrid g)
    {
        int n = 0;
        for (int c = 0; c < g.Columns * g.Rows; c++)
        {
            if (g.IsOpen(c, MazeGrid.E)) n++;
            if (g.IsOpen(c, MazeGrid.S)) n++;
        }
        return n;
    }

    [Fact]
    public void Generate_IsPerfectMaze_AndDeterministic()
    {
        var g = MazeGrid.Generate(20, 15, null, 42);
        // 완전 미로 = 모든 칸 연결 + 고리 없음 (간선 수 = 칸 수 - 1)
        Assert.Equal(20 * 15 - 1, OpenEdges(g));
        Assert.DoesNotContain(-1, g.Distances(0));
        Assert.Equal(g.Farthest(g.Start).Distance, g.Distances(g.Start)[g.Goal]);
        var h = MazeGrid.Generate(20, 15, null, 42);
        Assert.Equal((g.Start, g.Goal), (h.Start, h.Goal));
        for (int c = 0; c < 300; c++) Assert.Equal(g.IsOpen(c, MazeGrid.E), h.IsOpen(c, MazeGrid.E));
    }

    [Fact]
    public void Generate_StaysInsideMask_LargestPart()
    {
        // 왼쪽 반만 + 떨어진 작은 칸 하나
        var mask = new bool[20 * 20];
        for (int i = 0; i < mask.Length; i++) mask[i] = i % 20 < 10;
        mask[19] = true;
        var g = MazeGrid.Generate(20, 20, mask, 7);
        Assert.False(g.IsActive(19));
        Assert.Equal(10 * 20 - 1, OpenEdges(g));
        var dist = g.Distances(g.Start);
        for (int i = 0; i < mask.Length; i++) Assert.Equal(i % 20 < 10, dist[i] >= 0);
    }

    [Fact]
    public void Mask_RoundTrip()
    {
        var cells = Enumerable.Range(0, 403).Select(i => i % 3 == 0).ToArray();
        Assert.Equal(cells, CellMask.Decode(CellMask.Encode(cells), 403));
        Assert.Null(CellMask.Decode(CellMask.Encode(cells), 500));
    }

    [Fact]
    public void Options_ShapeFromImage_NotStored()
    {
        var shape = new bool[20 * 20];
        for (int i = 0; i < shape.Length; i++) shape[i] = i % 20 < 10;
        var o = new MazeOptions(SilhouetteShape: true);
        Assert.Same(shape, o.ActiveCells(shape));
        Assert.Null((o with { SilhouetteShape = false }).ActiveCells(shape));
        Assert.Null(o.ActiveCells(new bool[20 * 20]));        // 모양을 못 찾으면 전체
        Assert.Null(o.ActiveCells(new bool[10]));             // 칸 수가 다르면 전체
        var g = new MazeGame(o, 5, shape);
        Assert.False(g.Grid.IsActive(15));

        // 예전 파일의 mask는 무시하고, 범위를 맞추며, 다시 쓸 때 남지 않음
        var old = new System.Text.Json.Nodes.JsonObject { ["columns"] = 99, ["rows"] = 25, ["silhouetteShape"] = true, ["mask"] = "AAAA", ["trailRadius"] = 9 };
        var read = MazeOptions.FromJson(old);
        Assert.Equal((60, 25, true, 5), (read.Columns, read.Rows, read.SilhouetteShape, read.TrailRadius));
        Assert.False(read.ToJson().ContainsKey("mask"));
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(read.ToJson(), MazeOptions.FromJson(read.ToJson()).ToJson()));
    }

    [Fact]
    public void Drag_FollowsPassages_BacktrackErases_SolvesAtGoal()
    {
        var o = new MazeOptions();
        var game = new MazeGame(o, 3);
        var sol = game.Solution();
        Assert.False(game.BeginStroke(sol[^1]));       // 경로 밖에서는 시작 못 함
        Assert.True(game.BeginStroke(game.Grid.Start));
        foreach (int c in sol.Skip(1).Take(5)) Assert.True(game.DragTo(c));
        Assert.True(game.DragTo(sol[2]));               // 되돌아가면 지움
        Assert.Equal(3, game.Path.Count);
        game.EndStroke();
        Assert.Equal(1, game.Moves);

        var back = MazeGame.FromJson(game.ToJson(), o, 3)!;
        Assert.Equal(game.Path, back.Path);
        Assert.Null(MazeGame.FromJson(game.ToJson(), o, 4));   // 다른 시드의 상태는 거부

        game.BeginStroke(game.End);
        foreach (int c in sol.Skip(3)) game.DragTo(c);
        game.EndStroke();
        Assert.True(game.IsSolved);
        Assert.True(game.Undo());
        Assert.Equal(3, game.Path.Count);
    }

    [Fact]
    public void Drag_StraightJump_StopsAtWall()
    {
        var game = new MazeGame(new MazeOptions(), 11);
        game.BeginStroke(game.Grid.Start);
        int s = game.Grid.Start, c = s % 20;
        int far = c < 10 ? s - c + 19 : s - c;          // 같은 줄 끝
        game.DragTo(far);
        for (int i = 1; i < game.Path.Count; i++) Assert.True(game.Grid.Connected(game.Path[i - 1], game.Path[i]));
    }
}

public class MazeStrokeTests
{
    [Fact]
    public void TapOnPath_DoesNotErase_MovingDoes()
    {
        var game = new MazeGame(new MazeOptions(), 3);
        var sol = game.Solution();
        game.BeginStroke(game.Grid.Start);
        foreach (int c in sol.Skip(1).Take(6)) game.DragTo(c);
        game.EndStroke();
        Assert.Equal(7, game.Path.Count);

        game.BeginStroke(sol[2]);       // 누르기만
        game.EndStroke();
        Assert.Equal(7, game.Path.Count);
        Assert.Equal(1, game.Moves);

        game.BeginStroke(sol[2]);       // 경로 중간에서 다른 길로
        Assert.True(game.DragTo(sol[3]));
        Assert.Equal(4, game.Path.Count);
        game.EndStroke();
        Assert.Equal(2, game.Moves);
    }
}
