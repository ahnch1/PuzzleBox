using PuzzleBox.HiddenObject;

namespace PuzzleBox.Core.Tests;

public class HiddenObjectTests
{
    // 4×4 마스크: 왼쪽 절반만 채움
    static readonly string HalfMask = MaskBits.Encode(Enumerable.Range(0, 16).Select(i => i % 4 < 2).ToArray());

    static HiddenItem Cup(double x = 500, double y = 500, double rot = 0, bool flip = false) => new()
    {
        Id = "cup", Name = "컵", Asset = HiddenItem.AssetName("cup"), X = x, Y = y, Width = 200, Height = 200,
        Rotation = rot, FlipX = flip, MaskSize = 4, Mask = HalfMask,
    };

    [Fact]
    public void Mask_RespectsRotationAndFlip()
    {
        Assert.True(HitTester.Inside(Cup(), 450, 500));    // 왼쪽 절반
        Assert.False(HitTester.Inside(Cup(), 550, 500));   // 오른쪽 절반은 투명
        Assert.True(HitTester.Inside(Cup(flip: true), 550, 500));
        Assert.True(HitTester.Inside(Cup(rot: 90), 500, 450));   // 시계 90°: 왼쪽 → 위쪽
        Assert.False(HitTester.Inside(Cup(rot: 90), 500, 550));
    }

    [Fact]
    public void SmallItem_GetsMinimumRadius()
    {
        var tiny = Cup() with { Scale = 0.1 };   // 20px
        Assert.False(HitTester.Inside(tiny, 530, 500));
        Assert.True(HitTester.Hit(tiny, 530, 500, 0.15, 60));
        Assert.False(HitTester.Hit(tiny, 700, 500, 0.15, 60));
    }

    [Fact]
    public void Outline_PolygonHit()
    {
        var item = new HiddenItem { Id = "tree", Outline = [[0, 0], [100, 0], [100, 100], [0, 100]] };
        Assert.True(HitTester.Inside(item, 50, 50));
        Assert.False(HitTester.Inside(item, 150, 50));
    }

    [Fact]
    public void Game_FindWrongHintUndo_AndJson()
    {
        var opts = new HiddenObjectOptions([Cup(), Cup(1500, 500) with { Id = "hat" }], MinHitRadius: 0, HitPadding: 0);
        var g = new HiddenObjectGame(opts);
        Assert.Equal(HiddenObjectGame.Result.Wrong, g.Tap(1000, 1000).Result);
        Assert.Equal(HiddenObjectGame.Result.Found, g.Tap(450, 500).Result);
        Assert.Equal(HiddenObjectGame.Result.AlreadyFound, g.Tap(450, 500).Result);
        Assert.Equal("hat", g.Hint()!.Id);
        var back = HiddenObjectGame.FromJson(g.ToJson(), opts);
        Assert.True(back.IsFound("cup"));
        Assert.Equal(1, back.Wrong);
        Assert.Equal(1, back.Hints);
        Assert.True(g.Undo());
        Assert.False(g.IsFound("cup"));
        g.Tap(450, 500); g.Tap(1450, 500);
        Assert.True(g.IsSolved);
    }

    [Fact]
    public void Options_NormalizedClampsAndKeepsItems()
    {
        var o = new HiddenObjectOptions([Cup()], HitPadding: 0.1549, MinHitRadius: 999, WrongPenaltySeconds: -3, HintPenaltySeconds: 1000).Normalized();
        Assert.Equal(0.15, o.HitPadding);
        Assert.Equal(HiddenObjectOptions.MaxMinHitRadius, o.MinHitRadius);
        Assert.Equal(0, o.WrongPenaltySeconds);
        Assert.Equal(HiddenObjectOptions.MaxHintPenalty, o.HintPenaltySeconds);
        var back = HiddenObjectOptions.FromJson(o.ToJson());
        Assert.Equal("cup", Assert.Single(back.ItemList).Id);
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(o.ToJson(), back.Normalized().ToJson()));
    }
}
