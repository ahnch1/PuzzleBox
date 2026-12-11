using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.Maze.Gui;

/// <summary>
/// 실루엣 모양 미로용 칸 마스크 (기획서 3.10). 투명 배경이 있으면 불투명한 곳,
/// 없으면 테두리 색(배경)과 다른 곳을 그림으로 봄. 칸의 절반 이상이 그림이면 미로 칸
/// </summary>
public static class MazeShape
{
    public static bool[] Build(Bitmap image, int columns, int rows)
    {
        var px = PixelBuffer.From(image);
        int w = px.Width, h = px.Height;
        var d = px.Data;
        int step = Math.Max(1, Math.Min(w, h) / 600);

        int transparent = 0, samples = 0;
        for (int y = 0; y < h; y += step * 4)
            for (int x = 0; x < w; x += step * 4) { samples++; if (d[(y * w + x) * 4 + 3] < 128) transparent++; }
        bool useAlpha = transparent > samples / 20;

        // 배경색: 테두리 띠의 평균
        long sb = 0, sg = 0, sr = 0, n = 0;
        int band = Math.Max(2, Math.Min(w, h) / 50);
        for (int y = 0; y < h; y += step)
            for (int x = 0; x < w; x += step)
            {
                if (x >= band && y >= band && x < w - band && y < h - band) continue;
                int p = (y * w + x) * 4;
                sb += d[p]; sg += d[p + 1]; sr += d[p + 2]; n++;
            }
        int bb = (int)(sb / n), bg = (int)(sg / n), br = (int)(sr / n);

        bool Foreground(int x, int y)
        {
            int p = (y * w + x) * 4;
            if (useAlpha) return d[p + 3] >= 128;
            return Math.Max(Math.Abs(d[p] - bb), Math.Max(Math.Abs(d[p + 1] - bg), Math.Abs(d[p + 2] - br))) > 48;
        }

        var cells = new bool[columns * rows];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int x0 = c * w / columns, x1 = (c + 1) * w / columns, y0 = r * h / rows, y1 = (r + 1) * h / rows;
                int fg = 0, total = 0;
                for (int y = y0; y < y1; y += step)
                    for (int x = x0; x < x1; x += step) { total++; if (Foreground(x, y)) fg++; }
                cells[r * columns + c] = total > 0 && fg * 2 >= total;
            }
        return cells;
    }
}
