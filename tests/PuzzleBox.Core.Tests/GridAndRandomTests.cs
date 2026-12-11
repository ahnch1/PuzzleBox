using PuzzleBox.Core.Grid;

namespace PuzzleBox.Core.Tests;

public class GridAndRandomTests
{
    [Theory]
    [InlineData(4)] [InlineData(5)] [InlineData(7)] [InlineData(9)]
    public void CellRects_Tile_Image_Without_Gaps(int n)
    {
        var g = new GridSize(n, n);
        long area = 0;
        for (int i = 0; i < g.Count; i++) { var r = g.CellRect(i, 1000, 999); area += (long)r.W * r.H; }
        Assert.Equal(1000L * 999, area);
        var last = g.CellRect(g.Count - 1, 1000, 999);
        Assert.Equal((1000, 999), (last.X + last.W, last.Y + last.H));
    }

    [Fact]
    public void BaseSize2520_DividesEvenly()
    {
        for (int n = 4; n <= 9; n++)
            Assert.All(Enumerable.Range(0, n * n), i => Assert.Equal(2520 / n, new GridSize(n, n).CellRect(i, 2520, 2520).W));
    }

    [Fact]
    public void SeededRandom_IsDeterministic()
    {
        var a = new SeededRandom(123); var b = new SeededRandom(123);
        Assert.Equal(Enumerable.Range(0, 20).Select(_ => a.Next(1000)), Enumerable.Range(0, 20).Select(_ => b.Next(1000)));
        var list = Enumerable.Range(0, 16).ToList();
        new SeededRandom(7).Shuffle(list);
        Assert.Equal(Enumerable.Range(0, 16), list.Order());
    }
}
