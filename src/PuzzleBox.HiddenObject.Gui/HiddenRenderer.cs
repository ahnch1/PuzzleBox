using System.Drawing.Drawing2D;
using PuzzleBox.Gui.Imaging;

namespace PuzzleBox.HiddenObject.Gui;

/// <summary>
/// 아이템 합성 (기획서 6.1 숨은그림 제작 2~3): 배치(위치 · 크기 · 회전 · 좌우 반전 · 순서),
/// 숨기기 보정(색감 맞춤 · 가장자리 흐림 · 투명도), 판정 마스크 만들기.
/// </summary>
public static class HiddenRenderer
{
    public const int MaskSize = 32;

    /// <summary>배경 + 아이템(Z 순) → 플레이 그림. 자산이 없는 아이템은 건너뜀</summary>
    public static Bitmap Compose(Bitmap background, IEnumerable<HiddenItem> items, IReadOnlyDictionary<string, byte[]> assets)
    {
        var result = new Bitmap(background);
        var bg = PixelBuffer.From(background);
        using var g = Graphics.FromImage(result);
        Prepare(g);
        foreach (var item in items.Where(i => !i.IsOutline).OrderBy(i => i.Z))
        {
            if (item.Asset == null || !assets.TryGetValue(item.Asset, out var png)) continue;
            using var src = ImageTools.Load(png);
            using var processed = Process(src, item, bg);
            Draw(g, processed, item, 1, PointF.Empty);
        }
        return result;
    }

    public static void Prepare(Graphics g)
    {
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    /// <summary>배치대로 그림: 이미지 좌표 × scale + origin</summary>
    public static void Draw(Graphics g, Image processed, HiddenItem item, float scale, PointF origin)
    {
        var state = g.Save();
        g.TranslateTransform(origin.X + (float)item.X * scale, origin.Y + (float)item.Y * scale);
        g.RotateTransform((float)item.Rotation);
        if (item.FlipX) g.ScaleTransform(-1, 1);
        float w = (float)(item.Width * item.Scale) * scale, h = (float)(item.Height * item.Scale) * scale;
        g.DrawImage(processed, -w / 2, -h / 2, w, h);
        g.Restore(state);
    }

    /// <summary>숨기기 보정을 아이템 이미지에 적용 (배경 bg가 있으면 색감 맞춤)</summary>
    public static Bitmap Process(Bitmap src, HiddenItem item, PixelBuffer? bg)
    {
        var buf = PixelBuffer.From(src);
        var d = buf.Data;
        if (item.ColorMatch > 0 && bg != null)
        {
            var target = MeanUnder(bg, item);
            var mean = MeanItem(buf);
            for (int p = 0; p < d.Length; p += 4)
                for (int c = 0; c < 3; c++)
                    d[p + c] = (byte)Math.Clamp(d[p + c] + (target[c] - mean[c]) * item.ColorMatch, 0, 255);
        }
        int r = item.Feather > 0 ? Math.Max(1, (int)Math.Round(item.Feather / Math.Max(0.05, item.Scale))) : 0;
        var alpha = new float[buf.Width * buf.Height];
        for (int i = 0; i < alpha.Length; i++) alpha[i] = d[i * 4 + 3];
        if (r > 0) alpha = BlurAlpha(alpha, buf.Width, buf.Height, r);
        for (int i = 0; i < alpha.Length; i++)
            d[i * 4 + 3] = (byte)Math.Clamp(alpha[i] * item.Opacity, 0, 255);
        return buf.ToBitmap();
    }

    /// <summary>판정 마스크: 아이템을 MaskSize×MaskSize 칸으로 나눠 불투명한 픽셀이 있는 칸</summary>
    public static string BuildMask(Bitmap src)
    {
        var buf = PixelBuffer.From(src);
        var bits = new bool[MaskSize * MaskSize];
        for (int y = 0; y < buf.Height; y++)
            for (int x = 0; x < buf.Width; x++)
                if (buf.Data[(y * buf.Width + x) * 4 + 3] > 64)
                    bits[y * MaskSize / buf.Height * MaskSize + x * MaskSize / buf.Width] = true;
        return MaskBits.Encode(bits);
    }

    static double[] MeanItem(PixelBuffer buf)
    {
        double b = 0, g = 0, r = 0, n = 0;
        for (int p = 0; p < buf.Data.Length; p += 4)
        {
            double a = buf.Data[p + 3] / 255.0;
            b += buf.Data[p] * a; g += buf.Data[p + 1] * a; r += buf.Data[p + 2] * a; n += a;
        }
        return n == 0 ? [128, 128, 128] : [b / n, g / n, r / n];
    }

    static double[] MeanUnder(PixelBuffer bg, HiddenItem item)
    {
        var (x0, y0, x1, y1) = HitTester.Bounds(item);
        int ax = Math.Clamp((int)x0, 0, bg.Width - 1), bx = Math.Clamp((int)x1, ax + 1, bg.Width);
        int ay = Math.Clamp((int)y0, 0, bg.Height - 1), by = Math.Clamp((int)y1, ay + 1, bg.Height);
        double b = 0, g = 0, r = 0; long n = 0;
        int step = Math.Max(1, (bx - ax) / 64);
        for (int y = ay; y < by; y += step)
            for (int x = ax; x < bx; x += step)
            {
                int p = (y * bg.Width + x) * 4;
                b += bg.Data[p]; g += bg.Data[p + 1]; r += bg.Data[p + 2]; n++;
            }
        return n == 0 ? [128, 128, 128] : [b / n, g / n, r / n];
    }

    static float[] BlurAlpha(float[] a, int w, int h, int r)
    {
        // 가장자리만 부드럽게: 흐린 값과 원래 값 중 작은 쪽 (안쪽은 그대로 불투명)
        var tmp = new float[a.Length];
        var dst = new float[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int k = -r; k <= r; k++) s += a[y * w + Math.Clamp(x + k, 0, w - 1)];
                tmp[y * w + x] = s / (2 * r + 1);
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int k = -r; k <= r; k++) s += tmp[Math.Clamp(y + k, 0, h - 1) * w + x];
                dst[y * w + x] = Math.Min(a[y * w + x], s / (2 * r + 1));
            }
        return dst;
    }
}
