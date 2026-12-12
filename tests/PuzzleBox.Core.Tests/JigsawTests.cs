using System.Text.Json.Nodes;
using PuzzleBox.Core.Grid;
using PuzzleBox.Jigsaw;

namespace PuzzleBox.Core.Tests;

public class JigsawTests
{
    [Theory]
    [InlineData(48, 2520, 2520)]
    [InlineData(108, 2520, 1440)]
    [InlineData(192, 1440, 2520)]
    public void Choose_NearTarget_SquareishPieces(int target, int w, int h)
    {
        var g = JigsawOptions.Choose(target, w, h);
        Assert.InRange(g.Count, target * 0.8, target * 1.2);
        double aspect = (double)w / g.Columns / ((double)h / g.Rows);
        Assert.InRange(aspect, 0.75, 1.33);
    }

    [Fact]
    public void Outline_NeighborsShareEdge()
    {
        var cut = new JigsawCut(new GridSize(4, 3), 400, 300, 9);
        // 0번 오른쪽 경계(위→아래) = 1번 왼쪽 경계(아래→위)를 뒤집은 것, 1번 기준 좌표로 옮기면 같음
        var a = cut.Outline(0); var b = cut.Outline(1);
        var aRight = a.Skip(3).Take(19).ToList();                    // 위(직선 4점) 다음 오른쪽 19점
        var bLeft = b.Skip(b.Count - 19).Take(19).Reverse().ToList();
        for (int i = 0; i < 19; i++)
        {
            Assert.Equal(aRight[i].X - 100, bLeft[i].X, 6);
            Assert.Equal(aRight[i].Y, bLeft[i].Y, 6);
        }
        // 모서리 조각: 4변 중 2변이 직선 (점 4개)
        Assert.Equal(1 + 3 + 18 + 18 + 3, a.Count);
    }

    static void Drag(JigsawGame g, int piece, double toX, double toY)
    {
        Assert.True(g.BeginMove(piece));
        var (x, y) = g.Position(piece);
        g.MoveGroup(piece, toX - x, toY - y);
        g.Drop(piece);
    }

    [Fact]
    public void JoinNeighbors_ThenLockOnBoard_Solve()
    {
        var grid = new GridSize(3, 2);
        var g = JigsawGame.New(grid, 300, 200, 5);
        double w = g.Cut.CellWidth, h = g.Cut.CellHeight;
        // 0번을 빈 곳에 놓고, 1번을 0번 오른쪽 근처(조금 어긋나게)에 → 붙어서 한 묶음
        Drag(g, 0, 10, 10);
        Drag(g, 1, 10 + w + 5, 10 - 4);
        Assert.Equal(g.Position(0).X + w, g.Position(1).X, 6);
        Assert.Equal(2, g.GroupOf(0).Count());
        Assert.False(g.IsLocked(0));
        // 묶음을 판 제자리 근처로 → 고정
        var (tx, ty) = g.Target(0);
        Drag(g, 1, tx + w + 6, ty + 3);
        Assert.True(g.IsLocked(0) && g.IsLocked(1));
        Assert.False(g.BeginMove(0));
        // 나머지도 제자리로
        foreach (int p in new[] { 2, 3, 4, 5 }) { var t = g.Target(p); Drag(g, p, t.X + 3, t.Y - 3); }
        Assert.True(g.IsSolved);

        var back = JigsawGame.FromJson(g.ToJson(), grid, 300, 200)!;
        Assert.True(back.IsSolved);
        Assert.True(g.Undo());
        Assert.False(g.IsSolved);
    }

    [Fact]
    public void FarDrop_DoesNotJoin()
    {
        var g = JigsawGame.New(new GridSize(3, 2), 300, 200, 5);
        Drag(g, 0, 0, 0);
        Drag(g, 1, 250, 150);
        Assert.Single(g.GroupOf(0));
    }

    [Fact]
    public void Options_OldFields_Ignored_PiecesSnapped()
    {
        // 예전 파일: Columns/Rows 저장됨 → 무시하고 그림 비율로 계산
        var old = JsonNode.Parse("{\"pieces\":108,\"columns\":3,\"rows\":3}")!.AsObject();
        var o = JigsawOptions.FromJson(old);
        Assert.Equal(108, o.Pieces);
        Assert.Equal(JigsawOptions.Choose(108, 2520, 1440), o.GridFor(2520, 1440));
        Assert.False(o.ToJson().ContainsKey("columns"));
        Assert.Equal(192, JigsawOptions.FromJson(new JsonObject { ["pieces"] = 500 }).Pieces);
        Assert.Equal(48, JigsawOptions.FromJson(new JsonObject()).Pieces);
        // 정규화는 다시 해도 같음 (파일 설정과 비교)
        Assert.True(JsonNode.DeepEquals(o.ToJson(), JigsawOptions.FromJson(o.ToJson()).ToJson()));
    }

    [Fact]
    public void Restore_OtherGrid_Rejected()
    {
        var g = JigsawGame.New(new GridSize(3, 2), 300, 200, 5);
        Assert.Null(JigsawGame.FromJson(g.ToJson(), new GridSize(2, 3), 300, 200));
        Assert.NotNull(JigsawGame.FromJson(g.ToJson(), new GridSize(3, 2), 300, 200));
    }
}
