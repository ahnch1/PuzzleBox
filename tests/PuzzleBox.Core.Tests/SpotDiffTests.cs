using PuzzleBox.SpotDiff;

namespace PuzzleBox.Core.Tests;

public class SpotDiffTests
{
    const int W = 200, H = 100;

    static byte[] Image(params (int X, int Y, int S)[] squares)
    {
        var d = new byte[W * H * 4];
        for (int i = 0; i < W * H; i++) { d[i * 4] = 100; d[i * 4 + 1] = 120; d[i * 4 + 2] = 140; d[i * 4 + 3] = 255; }
        foreach (var (x0, y0, s) in squares)
            for (int y = y0; y < y0 + s; y++)
                for (int x = x0; x < x0 + s; x++) { int p = (y * W + x) * 4; d[p] = 250; d[p + 1] = 20; d[p + 2] = 20; }
        return d;
    }

    [Fact]
    public void Extract_FindsSeparateRegions_IgnoresSmall()
    {
        var a = Image();
        var b = Image((20, 20, 16), (150, 60, 20), (100, 10, 2));   // 2×2 점은 최소 크기 미만
        var regions = DiffExtractor.Extract(a, b, W, H, threshold: 40, minPixels: 50, merge: 8);
        Assert.Equal(2, regions.Count);
        Assert.Contains(regions, r => r.Contains(28, 28, 0));
        Assert.Contains(regions, r => r.Contains(160, 70, 0));
    }

    [Fact]
    public void Extract_MergesNearby()
    {
        var b = Image((20, 20, 10), (40, 20, 10));   // 10px 떨어진 두 사각형 (칸 크기 4px보다 넓게)
        Assert.Single(DiffExtractor.Extract(Image(), b, W, H, 40, 50, merge: 8));
        Assert.Equal(2, DiffExtractor.Extract(Image(), b, W, H, 40, 50, merge: 0).Count);
    }

    [Fact]
    public void Game_TapFoundWrongHint()
    {
        var o = new SpotDiffOptions([new DiffRegion("a", 0, 0, 20, 20), new DiffRegion("b", 100, 0, 20, 20)], HitPadding: 0);
        var g = new SpotDiffGame(o);
        Assert.Equal(SpotDiffGame.Result.Found, g.Tap(10, 10).Result);
        Assert.Equal(SpotDiffGame.Result.AlreadyFound, g.Tap(10, 10).Result);
        Assert.Equal(SpotDiffGame.Result.Wrong, g.Tap(60, 60).Result);
        Assert.Equal("b", g.Hint()!.Id);
        var back = SpotDiffGame.FromJson(g.ToJson(), o);
        Assert.True(back.IsFound("a"));
        Assert.Equal(1, back.Wrong);
        g.Tap(110, 10);
        Assert.True(g.IsSolved);
    }
}

public class DiffRegionTests
{
    [Fact]
    public void Contains_RectangleCornersAndPadding()
    {
        var r = new DiffRegion("a", 0, 0, 300, 80);
        Assert.True(r.Contains(2, 2, 0));        // 모서리 (타원이면 빠짐)
        Assert.True(r.Contains(310, 40, 12));    // 오른쪽 여유
        Assert.False(r.Contains(320, 40, 12));
        Assert.False(r.Contains(-9, -9, 12));    // 모서리 여유는 둥글게
    }
}
