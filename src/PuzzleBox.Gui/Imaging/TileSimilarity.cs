using System.Drawing.Imaging;
using PuzzleBox.Core.Grid;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 똑같아 보이는 타일 찾기 (기획서 4.3): 타일마다 작게 줄인 색을 비교.
/// Classes: 타일 → 묶음 번호 (서로 바뀌어도 정답), Symmetry: 타일 → 돌려도 같은 회전 비트 (bit k: 90°×k)
/// </summary>
public static class TileSimilarity
{
    const int S = 12;              // 타일 하나를 S×S로 줄여 비교
    const double Tolerance = 6;    // 채널당 평균 차이 (0~255)

    public static (int[] Classes, int[] Symmetry) Analyze(Bitmap image, GridSize grid)
    {
        using var small = ImageTools.Scale(image, grid.Columns * S, grid.Rows * S);
        var px = ReadPixels(small);
        int w = small.Width;
        var tiles = new byte[grid.Count][];
        for (int t = 0; t < grid.Count; t++)
        {
            var (c, r) = grid.CellOf(t);
            var a = tiles[t] = new byte[S * S * 3];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int p = ((r * S + y) * w + c * S + x) * 4, q = (y * S + x) * 3;
                    a[q] = px[p]; a[q + 1] = px[p + 1]; a[q + 2] = px[p + 2];
                }
        }

        var classes = Enumerable.Range(0, grid.Count).ToArray();
        for (int i = 0; i < grid.Count; i++)
            for (int j = 0; j < i; j++)
                if (classes[j] == j && Diff(tiles[i], tiles[j], 0) < Tolerance) { classes[i] = j; break; }

        var sym = new int[grid.Count];
        for (int t = 0; t < grid.Count; t++)
            for (int k = 1; k < 4; k++)
                if (Diff(tiles[t], tiles[t], k) < Tolerance) sym[t] |= 1 << k;
        return (classes, sym);
    }

    /// <summary>a와 (b를 시계 방향 90°×turn 돌린 것)의 평균 차이</summary>
    static double Diff(byte[] a, byte[] b, int turn)
    {
        long sum = 0;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // 돌린 그림의 (x, y)에 오는 원래 좌표
                var (sx, sy) = turn switch { 1 => (y, S - 1 - x), 2 => (S - 1 - x, S - 1 - y), 3 => (S - 1 - y, x), _ => (x, y) };
                int p = (y * S + x) * 3, q = (sy * S + sx) * 3;
                sum += Math.Abs(a[p] - b[q]) + Math.Abs(a[p + 1] - b[q + 1]) + Math.Abs(a[p + 2] - b[q + 2]);
            }
        return sum / (double)(S * S * 3);
    }

    static byte[] ReadPixels(Bitmap bmp)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var buf = new byte[bmp.Width * bmp.Height * 4];
            for (int y = 0; y < bmp.Height; y++)
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, buf, y * bmp.Width * 4, bmp.Width * 4);
            return buf;
        }
        finally { bmp.UnlockBits(data); }
    }
}
