using PuzzleBox.Core.Grid;
using PuzzleBox.Core.Imaging;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 양자화 (Core.Imaging.BlockQuantizer) ↔ Bitmap: 그림을 블럭 그림으로, 블럭 그림을 다시 큰 그림으로 (최근접, 또렷한 블럭).
/// 회전 · 슬라이딩의 양자화 그림, 노노그램 · Link-a-Pix의 퍼즐 칸에 씀
/// </summary>
public static class BlockImaging
{
    public static BlockImage Quantize(Bitmap image, GridSize grid, int colors, bool smooth = true)
    {
        // 큰 그림은 먼저 1024px 안으로 줄여 계산량을 줄임 (양자화는 어차피 작업 크기 최대 512px에서)
        const int Max = 1024;
        if (Math.Max(image.Width, image.Height) <= Max) return Run(image);
        double s = (double)Max / Math.Max(image.Width, image.Height);
        using var small = new Bitmap(Math.Max(1, (int)(image.Width * s)), Math.Max(1, (int)(image.Height * s)));
        using (var g = Graphics.FromImage(small))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(image, new Rectangle(0, 0, small.Width, small.Height));
        }
        return Run(small);

        BlockImage Run(Bitmap bmp)
        {
            var px = PixelBuffer.From(bmp);
            return BlockQuantizer.Quantize(px.Data, px.Width, px.Height, grid, colors, smooth);
        }
    }

    /// <summary>가로 칸 수 → 그림 비율에 맞춘 격자</summary>
    public static GridSize GridFor(int columns, int imageWidth, int imageHeight) =>
        new(columns, Math.Max(1, (int)Math.Round((double)columns * imageHeight / imageWidth)));

    public static Color ColorOf(int rgb) => Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    /// <summary>블럭 그림을 width × height로 (칸 경계는 c * width / columns)</summary>
    public static Bitmap Render(BlockImage blocks, int width, int height)
    {
        var buf = new PixelBuffer(width, height);
        var d = buf.Data;
        var g = blocks.Grid;
        for (int y = 0; y < height; y++)
        {
            int r = Math.Min(g.Rows - 1, y * g.Rows / height);
            for (int x = 0; x < width; x++)
            {
                int c = Math.Min(g.Columns - 1, x * g.Columns / width);
                int rgb = blocks.Palette[blocks.Cells[g.IndexOf(c, r)]];
                int p = (y * width + x) * 4;
                d[p] = (byte)(rgb & 255); d[p + 1] = (byte)((rgb >> 8) & 255); d[p + 2] = (byte)((rgb >> 16) & 255); d[p + 3] = 255;
            }
        }
        return buf.ToBitmap();
    }
}
