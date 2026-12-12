using PuzzleBox.Core.Grid;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 픽셀화 (노노그램 · Link-a-Pix 공용): 칸마다 평균 색 (투명한 곳은 흰색 위에 합성)
/// </summary>
public static class Pixelate
{
    public static Color[] Average(Bitmap image, GridSize grid)
    {
        var px = PixelBuffer.From(image);
        int w = px.Width, h = px.Height;
        var d = px.Data;
        var result = new Color[grid.Count];
        int step = Math.Max(1, Math.Min(w / grid.Columns, h / grid.Rows) / 24);
        for (int r = 0; r < grid.Rows; r++)
            for (int c = 0; c < grid.Columns; c++)
            {
                int x0 = c * w / grid.Columns, x1 = (c + 1) * w / grid.Columns, y0 = r * h / grid.Rows, y1 = (r + 1) * h / grid.Rows;
                long sr = 0, sg = 0, sb = 0, n = 0;
                for (int y = y0; y < y1; y += step)
                    for (int x = x0; x < x1; x += step)
                    {
                        int p = (y * w + x) * 4;
                        int a = d[p + 3];
                        sb += (d[p] * a + 255 * (255 - a)) / 255;
                        sg += (d[p + 1] * a + 255 * (255 - a)) / 255;
                        sr += (d[p + 2] * a + 255 * (255 - a)) / 255;
                        n++;
                    }
                result[grid.IndexOf(c, r)] = n == 0 ? Color.White : Color.FromArgb((int)(sr / n), (int)(sg / n), (int)(sb / n));
            }
        return result;
    }

    /// <summary>밝기 0~1 (사람 눈 기준 가중치)</summary>
    public static float Luminance(Color c) => (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;
}
