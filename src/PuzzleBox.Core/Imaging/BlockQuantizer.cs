using PuzzleBox.Core.Grid;

namespace PuzzleBox.Core.Imaging;

/// <summary>퍼즐 그림 방식: 원본 그대로 / 양자화(블럭 그림)</summary>
public enum ImageStyle { Original, Quantized }

/// <summary>
/// 양자화 결과: 칸마다 팔레트 번호. 팔레트는 0xRRGGBB, 밝은 색부터 (쓰인 색만).
/// Blocks(threshold): 밝기가 기준보다 어두운 색의 칸을 블럭으로 → 기준으로 블럭 위치 · 밀도를 조절
/// </summary>
public sealed record BlockImage(GridSize Grid, int[] Palette, int[] Cells)
{
    /// <summary>밝기 0~1 (사람 눈 기준 가중치)</summary>
    public static float Luminance(int rgb) =>
        (0.299f * ((rgb >> 16) & 255) + 0.587f * ((rgb >> 8) & 255) + 0.114f * (rgb & 255)) / 255f;

    /// <summary>블럭인 팔레트 색: 밝기 &lt; threshold (invert면 밝기 ≥ threshold)</summary>
    public bool[] BlockColors(float threshold, bool invert = false) =>
        Palette.Select(c => Luminance(c) < threshold != invert).ToArray();

    /// <summary>칸마다 블럭인지</summary>
    public bool[] Blocks(float threshold, bool invert = false)
    {
        var colors = BlockColors(threshold, invert);
        return Cells.Select(i => colors[i]).ToArray();
    }

    /// <summary>블럭 칸 비율 0~1</summary>
    public double Density(float threshold, bool invert = false) =>
        Cells.Length == 0 ? 0 : Blocks(threshold, invert).Count(b => b) / (double)Cells.Length;
}

/// <summary>
/// 블럭 퍼즐용 색 양자화 (_incoming/block_puzzle_stage_pre_extraction_guide.md):
/// 1) 작업 크기로 영역 평균 축소 2) 양방향 필터(윤곽은 살리고 잔결은 뭉갬) 3) 대비 · 채도 살짝 올림
/// 4) 격자 크기로 영역 평균 축소(INTER_AREA) 5) K-평균으로 K색 (디더링 없음).
/// 같은 그림 · 설정이면 늘 같은 결과 (K-평균 시작점은 고정 시드)
/// </summary>
public static class BlockQuantizer
{
    /// <summary>회전 · 슬라이딩 양자화 격자 (가로 칸 수)</summary>
    public static readonly int[] Sizes = [16, 24, 32, 48, 64];
    public const int MinColors = 2, MaxColors = 16;

    /// <summary>가장 가까운 양자화 격자 크기 (Sizes 중)</summary>
    public static int SnapSize(int size) => Sizes.MinBy(s => Math.Abs(s - size));
    public static int ClampColors(int colors) => Math.Clamp(colors, MinColors, MaxColors);
    public static ImageStyle Valid(ImageStyle style) => Enum.IsDefined(style) ? style : ImageStyle.Original;

    /// <param name="bgra">B, G, R, A 순서 픽셀 (줄 여백 없음). 투명한 곳은 흰색 위에 합성</param>
    public static BlockImage Quantize(byte[] bgra, int width, int height, GridSize grid, int colors, bool smooth = true)
    {
        colors = Math.Clamp(colors, MinColors, MaxColors);
        // 1) 작업 크기: 격자의 8배 정도 (긴 변 최대 512)
        double scale = Math.Min(1.0, Math.Min(512.0 / Math.Max(width, height), 8.0 * Math.Max(grid.Columns, grid.Rows) / Math.Max(width, height)));
        int ww = Math.Max(grid.Columns, (int)Math.Round(width * scale)), wh = Math.Max(grid.Rows, (int)Math.Round(height * scale));
        var work = AreaResize(ToRgb(bgra, width, height), width, height, ww, wh);
        if (smooth)
        {
            work = Bilateral(work, ww, wh, radius: 3, sigmaSpace: 2.0, sigmaColor: 28.0);   // 2)
            Enhance(work, contrast: 1.1f, saturation: 1.15f);                                // 3)
        }
        var small = AreaResize(work, ww, wh, grid.Columns, grid.Rows);                       // 4)
        return KMeans(small, grid, colors);                                                  // 5)
    }

    static float[] ToRgb(byte[] bgra, int w, int h)
    {
        var rgb = new float[w * h * 3];
        for (int i = 0, n = w * h; i < n; i++)
        {
            float a = bgra[i * 4 + 3] / 255f;
            rgb[i * 3] = bgra[i * 4 + 2] * a + 255 * (1 - a);
            rgb[i * 3 + 1] = bgra[i * 4 + 1] * a + 255 * (1 - a);
            rgb[i * 3 + 2] = bgra[i * 4] * a + 255 * (1 - a);
        }
        return rgb;
    }

    /// <summary>영역 평균 축소: 대상 칸이 덮는 원본 픽셀을 겹친 넓이만큼 가중 평균 (INTER_AREA)</summary>
    static float[] AreaResize(float[] src, int sw, int sh, int dw, int dh)
    {
        var dst = new float[dw * dh * 3];
        double fx = (double)sw / dw, fy = (double)sh / dh;
        for (int y = 0; y < dh; y++)
        {
            double y0 = y * fy, y1 = y0 + fy;
            for (int x = 0; x < dw; x++)
            {
                double x0 = x * fx, x1 = x0 + fx;
                double r = 0, g = 0, b = 0, total = 0;
                for (int sy = (int)y0; sy < Math.Min(sh, (int)Math.Ceiling(y1)); sy++)
                {
                    double wy = Math.Min(y1, sy + 1) - Math.Max(y0, sy);
                    for (int sx = (int)x0; sx < Math.Min(sw, (int)Math.Ceiling(x1)); sx++)
                    {
                        double wgt = wy * (Math.Min(x1, sx + 1) - Math.Max(x0, sx));
                        int p = (sy * sw + sx) * 3;
                        r += src[p] * wgt; g += src[p + 1] * wgt; b += src[p + 2] * wgt; total += wgt;
                    }
                }
                int q = (y * dw + x) * 3;
                if (total > 0) { dst[q] = (float)(r / total); dst[q + 1] = (float)(g / total); dst[q + 2] = (float)(b / total); }
            }
        }
        return dst;
    }

    /// <summary>양방향 필터: 가까우면서 색도 비슷한 이웃만 평균 → 윤곽선은 유지</summary>
    static float[] Bilateral(float[] src, int w, int h, int radius, double sigmaSpace, double sigmaColor)
    {
        var dst = new float[src.Length];
        var spatial = new double[(2 * radius + 1) * (2 * radius + 1)];
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                spatial[(dy + radius) * (2 * radius + 1) + dx + radius] = Math.Exp(-(dx * dx + dy * dy) / (2 * sigmaSpace * sigmaSpace));
        double colorK = -1 / (2 * sigmaColor * sigmaColor);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int p = (y * w + x) * 3;
                double r = 0, g = 0, b = 0, total = 0;
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int yy = y + dy;
                    if (yy < 0 || yy >= h) continue;
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int xx = x + dx;
                        if (xx < 0 || xx >= w) continue;
                        int q = (yy * w + xx) * 3;
                        double dr = src[q] - src[p], dg = src[q + 1] - src[p + 1], db = src[q + 2] - src[p + 2];
                        double wgt = spatial[(dy + radius) * (2 * radius + 1) + dx + radius] * Math.Exp((dr * dr + dg * dg + db * db) * colorK);
                        r += src[q] * wgt; g += src[q + 1] * wgt; b += src[q + 2] * wgt; total += wgt;
                    }
                }
                dst[p] = (float)(r / total); dst[p + 1] = (float)(g / total); dst[p + 2] = (float)(b / total);
            }
        return dst;
    }

    /// <summary>대비(128 기준) · 채도(회색 기준)를 조금 올림</summary>
    static void Enhance(float[] rgb, float contrast, float saturation)
    {
        for (int i = 0; i < rgb.Length; i += 3)
        {
            float gray = 0.299f * rgb[i] + 0.587f * rgb[i + 1] + 0.114f * rgb[i + 2];
            for (int c = 0; c < 3; c++)
            {
                float v = gray + (rgb[i + c] - gray) * saturation;
                rgb[i + c] = Math.Clamp(128 + (v - 128) * contrast, 0, 255);
            }
        }
    }

    /// <summary>K-평균 (k-means++ 시작, 고정 시드). 쓰인 색만 밝은 색부터</summary>
    static BlockImage KMeans(float[] rgb, GridSize grid, int k)
    {
        int n = grid.Count;
        k = Math.Min(k, n);
        var rng = new SeededRandom(0x5EED_B10C);
        var centers = new double[k][];
        centers[0] = Pixel(rgb, rng.Next(n));
        var dist = new double[n];
        for (int c = 1; c < k; c++)
        {
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                dist[i] = double.MaxValue;
                for (int j = 0; j < c; j++) dist[i] = Math.Min(dist[i], Dist(rgb, i, centers[j]));
                sum += dist[i];
            }
            double pick = sum <= 0 ? 0 : rng.Next(1_000_000) / 1_000_000.0 * sum;
            int chosen = n - 1;
            for (int i = 0; i < n; i++) { pick -= dist[i]; if (pick <= 0) { chosen = i; break; } }
            centers[c] = Pixel(rgb, chosen);
        }
        var label = new int[n];
        for (int iter = 0; iter < 30; iter++)
        {
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                int best = 0;
                double bestD = double.MaxValue;
                for (int c = 0; c < k; c++) { double d = Dist(rgb, i, centers[c]); if (d < bestD) { bestD = d; best = c; } }
                if (label[i] != best || iter == 0) { changed |= label[i] != best; label[i] = best; }
            }
            var sums = new double[k][];
            var counts = new int[k];
            for (int c = 0; c < k; c++) sums[c] = new double[3];
            for (int i = 0; i < n; i++) { counts[label[i]]++; for (int ch = 0; ch < 3; ch++) sums[label[i]][ch] += rgb[i * 3 + ch]; }
            for (int c = 0; c < k; c++) if (counts[c] > 0) centers[c] = [sums[c][0] / counts[c], sums[c][1] / counts[c], sums[c][2] / counts[c]];
            if (!changed && iter > 0) break;
        }
        static int Rgb(double[] c) => ((int)Math.Round(c[0]) << 16) | ((int)Math.Round(c[1]) << 8) | (int)Math.Round(c[2]);
        var used = Enumerable.Range(0, k).Where(c => label.Contains(c)).OrderByDescending(c => BlockImage.Luminance(Rgb(centers[c]))).ToList();
        var remap = new int[k];
        for (int i = 0; i < used.Count; i++) remap[used[i]] = i;
        return new BlockImage(grid, used.Select(c => Rgb(centers[c])).ToArray(), label.Select(l => remap[l]).ToArray());
    }

    static double[] Pixel(float[] rgb, int i) => [rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]];

    static double Dist(float[] rgb, int i, double[] c)
    {
        double dr = rgb[i * 3] - c[0], dg = rgb[i * 3 + 1] - c[1], db = rgb[i * 3 + 2] - c[2];
        return dr * dr * 0.3 + dg * dg * 0.59 + db * db * 0.11;
    }
}
