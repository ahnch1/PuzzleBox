using System.IO.Compression;
using PuzzleBox.Coloring;
using PuzzleBox.Coloring.Brushes;

namespace PuzzleBox.Core.Tests;

public class ColoringTests
{
    // 10×6 흰 바탕에 x=4 세로 선 (밝기 0) → 왼쪽 영역 (0~3), 오른쪽 영역 (5~9)
    static byte[] SplitImage(out int w, out int h)
    {
        w = 10; h = 6;
        var lum = Enumerable.Repeat((byte)255, w * h).ToArray();
        for (int y = 0; y < h; y++) lum[y * w + 4] = 0;
        return lum;
    }

    [Fact]
    public void LineArt_SplitsRegionsByLines()
    {
        var art = LineArt.Build(SplitImage(out int w, out int h), w, h, 128);
        Assert.Equal(2, art.RegionCount);
        Assert.Equal(LineArt.Line, art.LabelAt(4, 2));
        Assert.NotEqual(art.LabelAt(0, 0), art.LabelAt(9, 5));
        Assert.Equal(4 * 6, art.AreaOf(art.LabelAt(0, 0)));
        Assert.Equal(new PixelRect(5, 0, 5, 6), art.BoundsOf(art.LabelAt(9, 0)));
    }

    [Fact]
    public void LineArt_ClickOnLine_FindsNearestRegion()
    {
        var art = LineArt.Build(SplitImage(out int w, out int h), w, h, 128);
        Assert.NotEqual(LineArt.Line, art.RegionAt(4.2, 3));
        Assert.Equal(LineArt.Line, art.RegionAt(4, 3, search: 0));
    }

    [Fact]
    public void LineArt_ThresholdDecidesWhatIsLine()
    {
        var lum = SplitImage(out int w, out int h);
        for (int y = 0; y < h; y++) lum[y * w + 4] = 180;   // 흐린 선
        Assert.Equal(1, LineArt.Build(lum, w, h, 160).RegionCount);
        Assert.Equal(2, LineArt.Build(lum, w, h, 200).RegionCount);
    }

    [Fact]
    public void Mask_BleedsIntoLinePixelsOnly()
    {
        var art = LineArt.Build(SplitImage(out int w, out int h), w, h, 128);
        int left = art.LabelAt(0, 0);
        var plain = art.Mask(left, 0);
        Assert.Equal(24, plain.Inside.Count(b => b));
        var bled = art.Mask(left, 2);
        Assert.Equal(24 + 6, bled.Inside.Count(b => b));   // 선 한 줄만 더 (오른쪽 영역은 아님)
    }

    [Fact]
    public void Palette_AddRemoveReplace()
    {
        var p = new ColorPalette([0xFF000000, 0xFFFF0000]);
        Assert.True(p.Add(0x00123456));
        Assert.Equal(0xFF123456u, p[2]);                    // 불투명으로
        Assert.True(p.Replace(0, 0xFF00FF00));
        Assert.Equal(0xFF00FF00u, p[0]);
        Assert.True(p.RemoveAt(1));
        Assert.Equal(2, p.Count);
        Assert.True(p.RemoveAt(0));
        Assert.False(p.RemoveAt(0));                         // 마지막 한 색은 남김
        Assert.Equal(["#123456"], p.ToHex());
        Assert.Equal(0xFFABCDEFu, ColorPalette.ParseHex("#abcdef"));
        Assert.Null(ColorPalette.ParseHex("xyz"));
    }

    [Fact]
    public void Game_UndoRedo_AndJsonRoundTrip()
    {
        var g = new ColoringGame(new ColorPalette([0xFF112233, 0xFF445566]), 1);
        g.Add(ColoringOp.Fill(1, 2, 0xFF112233));
        g.Add(ColoringOp.Stroke(BrushKind.Watercolor, 0xFF445566, 30, true, 42, [1, 1, 0, 5, 5, 16]));
        Assert.Equal(1, g.Fills);
        Assert.Equal(1, g.Strokes);
        Assert.Equal(BrushKind.Watercolor, g.Undo()!.Brush);
        Assert.True(g.CanRedo);
        Assert.NotNull(g.Redo());

        var back = ColoringGame.FromJson(g.ToJson(), 10, 10)!;
        Assert.Equal(1, back.Selected);
        Assert.Equal(g.Palette.Colors, back.Palette.Colors);
        Assert.Equal(2, back.Ops.Count);
        var s = back.Ops[1];
        Assert.Equal((BrushKind.Watercolor, 30f, true, 42ul), (s.Brush, s.Width, s.OverLines, s.Seed));
        Assert.Equal([1, 1, 0, 5, 5, 16], s.Points!);
    }

    [Fact]
    public void Game_FromJson_DropsOpsOutsideImage()
    {
        var g = new ColoringGame(new ColorPalette());
        g.Add(ColoringOp.Fill(50, 2, 0xFF000000));
        g.Add(ColoringOp.Fill(3, 2, 0xFF000000));
        Assert.Single(ColoringGame.FromJson(g.ToJson(), 10, 10)!.Ops);
        Assert.Null(ColoringGame.FromJson(new System.Text.Json.Nodes.JsonObject(), 10, 10));
    }

    [Fact]
    public void Replay_SkipsFillsCoveredByLaterFillOfSameRegion()
    {
        var art = LineArt.Build(SplitImage(out int w, out int h), w, h, 128);
        var g = new ColoringGame(new ColorPalette());
        g.Add(ColoringOp.Fill(0, 0, 0xFFFF0000));   // 왼쪽 (나중에 다시 채움 → 건너뜀)
        g.Add(ColoringOp.Fill(9, 0, 0xFFFF0000));   // 오른쪽
        g.Add(ColoringOp.Stroke(BrushKind.Ballpen, 0xFF000000, 4, false, 1, [0, 0, 0]));
        g.Add(ColoringOp.Fill(2, 5, 0xFF00FF00));   // 왼쪽
        Assert.Equal([false, true, true, true], g.NeededForReplay(art));
    }

    [Fact]
    public void Library_AddRemoveUpdate_UserPalettesOnly()
    {
        var lib = new PaletteLibrary();
        int presets = PaletteLibrary.Presets.Count;
        Assert.True(lib.Add("  내 색  ", [0xFF102030, 0xFF405060]));
        Assert.NotNull(lib.Find("내 색"));                          // 이름 다듬기
        Assert.False(lib.Add("내 색", [0xFF000000]));                // 같은 이름
        Assert.False(lib.Add(PaletteLibrary.Presets[0].Name, [0xFF000000]));
        Assert.False(lib.Add("   ", [0xFF000000]));
        Assert.Equal("내 팔레트", lib.NewName());
        Assert.True(lib.Add(lib.NewName(), [0xFFFFFFFF]));
        Assert.Equal("내 팔레트 2", lib.NewName());
        Assert.Equal(presets + 2, lib.All.Count);

        Assert.True(lib.Update("내 색", [0xFFABCDEF]));
        Assert.Equal([0xFFABCDEFu], lib.Find("내 색")!.Colors);
        Assert.False(lib.Update(PaletteLibrary.Presets[1].Name, [0xFF000000]));   // 기본 제공은 못 고침
        Assert.False(lib.Remove(PaletteLibrary.Presets[1].Name));

        lib.Selected = "내 색";
        Assert.True(lib.Remove("내 색"));
        Assert.Equal(PaletteLibrary.Presets[0].Name, lib.Selected);   // 지운 팔레트를 고르고 있었으면 기본으로
    }

    [Fact]
    public void Library_JsonRoundTrip_SavesOnlyUserPalettes()
    {
        var lib = new PaletteLibrary();
        lib.Add("봄", [0xFFFFC0CB, 0xFF98FB98]);
        lib.Selected = "봄";
        var back = PaletteLibrary.FromJson(lib.ToJson());
        Assert.Single(back.User);
        Assert.Equal("봄", back.Selected);
        Assert.Equal([0xFFFFC0CBu, 0xFF98FB98u], back.Current.Colors);
        Assert.Empty(PaletteLibrary.FromJson("not json").User);
        Assert.All(PaletteLibrary.Presets, p => Assert.True(p.BuiltIn && p.Colors.Count > 0));
    }

    [Fact]
    public void Options_Clamp()
    {
        var o = ColoringOptions.FromJson(new ColoringOptions(999, -3).ToJson());
        Assert.Equal((ColoringOptions.MaxThreshold, 0), (o.LineThreshold, o.Bleed));
    }

    [Fact]
    public void Sampler_TaperedBrushIsThinAtEnds()
    {
        int[] pts = Enumerable.Range(0, 20).SelectMany(i => new[] { i * 10, 50, i * 10 }).ToArray();   // 1px/ms
        var s = StrokeSampler.Build(pts, BrushCatalog.Get(BrushKind.BrushThick), 20);
        Assert.True(s.Count > 20);
        Assert.True(s[0].Width < s[s.Count / 2].Width);
        Assert.True(s[^1].Width < s[s.Count / 2].Width);
        Assert.Single(StrokeSampler.Build([3, 3, 0], BrushCatalog.Get(BrushKind.Ballpen), 4));   // 점 하나
    }

    [Fact]
    public void Book_ListsImagesInNaturalOrder()
    {
        string dir = Path.Combine(Path.GetTempPath(), "pzbx-coloring-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string zip = Path.Combine(dir, "book.zip");
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (var name in new[] { "p10.png", "p2.jpg", "readme.txt", "sub/p1.png", "__MACOSX/._p1.png" })
                    using (var s = z.CreateEntry(name).Open()) s.Write([1, 2, 3]);
            var book = ColoringBook.Open(zip);
            Assert.Equal(3, book.Count);
            Assert.Equal(["p2.jpg", "p10.png", "sub/p1.png"], book.Entries);
            Assert.Equal([1, 2, 3], book.Read(1));
            Assert.Equal("p10", book.TitleOf(1));
            Assert.Equal(book.IdOf(0), ColoringBook.Open(zip).IdOf(0));
            Assert.NotEqual(book.IdOf(0), book.IdOf(1));
        }
        finally { Directory.Delete(dir, true); }
    }
}
