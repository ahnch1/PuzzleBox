using PuzzleBox.Core.Grid;
using PuzzleBox.Sliding;

namespace PuzzleBox.Core.Tests;

public class SlidingBoardTests
{
    static int[] Tiles(SlidingBoard b) => Enumerable.Range(0, b.Grid.Count).Select(b.TileAt).ToArray();

    [Theory]
    [InlineData(4)] [InlineData(5)] [InlineData(9)]
    public void Shuffled_IsSolvable_NotSolved_Deterministic(int n)
    {
        var g = new GridSize(n, n);
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var b = SlidingBoard.Shuffled(g, seed);
            Assert.False(b.IsSolved);
            Assert.True(SlidingBoard.IsSolvable(Tiles(b), g));
            Assert.Equal(Tiles(b), Tiles(SlidingBoard.Shuffled(g, seed)));
        }
    }

    [Fact]
    public void Parity_DetectsUnsolvable()
    {
        var g = new GridSize(4, 4);
        var solved = Enumerable.Range(0, 16).ToArray();
        Assert.True(SlidingBoard.IsSolvable(solved, g));
        var swapped = (int[])solved.Clone();
        (swapped[0], swapped[1]) = (swapped[1], swapped[0]);   // 타일 두 개만 바꾼 배치는 풀 수 없음
        Assert.False(SlidingBoard.IsSolvable(swapped, g));
    }

    [Fact]
    public void Move_SlidesWholeLine_AndUndo()
    {
        var b = SlidingBoard.Solved(new GridSize(4, 4));   // 빈칸 15 (오른쪽 아래)
        Assert.False(b.CanMove(0));
        Assert.True(b.Move(12));                          // 같은 줄 맨 왼쪽 → 3칸이 오른쪽으로
        Assert.Equal(12, b.Blank);
        Assert.Equal(new[] { 12, 13, 14 }, new[] { b.TileAt(13), b.TileAt(14), b.TileAt(15) });
        Assert.True(b.Undo());
        Assert.True(b.IsSolved);
        Assert.Equal(2, b.Moves);
    }

    [Fact]
    public void Json_RoundTrip_RejectsUnsolvable()
    {
        var g = new GridSize(4, 4);
        var b = SlidingBoard.Shuffled(g, 3);
        var back = SlidingBoard.FromJson(b.ToJson())!;
        Assert.Equal(g, back.Grid);
        Assert.Equal(Tiles(b), Tiles(back));
        var bad = b.ToJson();
        var arr = bad["tiles"]!.AsArray();
        int i = b.Blank == 0 ? 1 : 0, j = b.Blank == 2 ? 3 : 2;
        (arr[i], arr[j]) = (arr[j]!.DeepClone(), arr[i]!.DeepClone());
        Assert.Null(SlidingBoard.FromJson(bad));
    }
}
