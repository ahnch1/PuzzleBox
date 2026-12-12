using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;

namespace PuzzleBox.Core.Tests;

public class BlockQuantizerTests
{
    /// <summary>왼쪽 반은 어두운 파랑, 오른쪽 반은 밝은 노랑 + 잡음</summary>
    static byte[] TwoHalves(int w, int h)
    {
        var d = new byte[w * h * 4];
        var rng = new SeededRandom(1);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = (y * w + x) * 4, n = rng.Next(20) - 10;
                (byte b, byte g, byte r) = x < w / 2 ? ((byte)(160 + n), (byte)(40 + n), (byte)(20 + n + 10)) : ((byte)(40 + n + 10), (byte)(220 + n), (byte)(240 + n));
                d[p] = b; d[p + 1] = g; d[p + 2] = r; d[p + 3] = 255;
            }
        return d;
    }

    [Fact]
    public void Quantize_SeparatesRegions_Deterministic_BrightFirst()
    {
        var img = TwoHalves(200, 100);
        var g = new GridSize(16, 8);
        var a = BlockQuantizer.Quantize(img, 200, 100, g, 2);
        var b = BlockQuantizer.Quantize(img, 200, 100, g, 2);
        Assert.Equal(a.Cells, b.Cells);
        Assert.Equal(a.Palette, b.Palette);
        Assert.Equal(2, a.Palette.Length);
        Assert.True(BlockImage.Luminance(a.Palette[0]) > BlockImage.Luminance(a.Palette[1]));   // 밝은 색부터
        for (int r = 0; r < 8; r++)
        {
            Assert.Equal(1, a.Cells[g.IndexOf(0, r)]);    // 왼쪽 = 어두운 색
            Assert.Equal(0, a.Cells[g.IndexOf(15, r)]);   // 오른쪽 = 밝은 색
        }
    }

    [Fact]
    public void Threshold_ControlsBlockDensity()
    {
        var q = BlockQuantizer.Quantize(TwoHalves(200, 100), 200, 100, new GridSize(16, 8), 2);
        Assert.Equal(0, q.Density(0.0f));
        Assert.Equal(0.5, q.Density(0.5f), 2);           // 어두운 왼쪽 반만 블럭
        Assert.Equal(1, q.Density(1.01f));
        Assert.Equal(0.5, q.Density(0.5f, invert: true), 2);
        Assert.True(q.Blocks(0.5f)[0] && !q.Blocks(0.5f)[15]);
    }
}
