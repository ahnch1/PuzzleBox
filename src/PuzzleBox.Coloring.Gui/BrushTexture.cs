using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PuzzleBox.Coloring.Brushes;

namespace PuzzleBox.Coloring.Gui;

/// <summary>
/// 질감 붓질: 모양을 가림막(흰색 → 덮인 정도)으로 그린 뒤 픽셀마다 투명도를 정해 색을 입힘.
///   연필 · 색연필 · 크레파스: 종이 결 무늬(이미지 좌표 고정 → 겹쳐 칠해도 같은 결)에 따라 듬성듬성
///   수채화: 가림막을 흐리게(번짐) → 가운데는 옅고 가장자리는 진하게(마르며 생기는 테두리) + 물감 얼룩
/// </summary>
static class BrushTexture
{
    const uint PaperSeed = 0x5EED;

    public static int BlurRadius(float width) => (int)Math.Clamp(width * 0.12f, 2, 10);

    public static void Draw(Graphics g, GraphicsPath path, Rectangle bounds, BrushInfo info, Color color, float width, ulong seed)
    {
        int w = bounds.Width, h = bounds.Height;
        using var mask = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var mg = Graphics.FromImage(mask))
        {
            mg.SmoothingMode = SmoothingMode.AntiAlias;
            mg.TranslateTransform(-bounds.X, -bounds.Y);
            mg.FillPath(System.Drawing.Brushes.White, path);
        }
        var px = Read(mask);
        var cover = new float[w * h];
        for (int i = 0; i < cover.Length; i++) cover[i] = px[i * 4 + 3] / 255f;

        uint strokeSeed = (uint)(seed ^ (seed >> 32));
        if (info.Style == BrushStyle.Watercolor)
        {
            int r = BlurRadius(width);
            BoxBlur(cover, w, h, r);
            BoxBlur(cover, w, h, r);
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float c = cover[i];
                if (c <= 0.003f) { px[i * 4 + 3] = 0; continue; }
                int ix = x + bounds.X, iy = y + bounds.Y;
                float a;
                if (info.Style == BrushStyle.Watercolor)
                {
                    float rim = 4 * c * (1 - c);                                   // 가장자리에서 가장 큼
                    float blot = 0.8f + 0.35f * Noise(ix / 18f, iy / 18f, strokeSeed);   // 물감 얼룩
                    a = info.Opacity * (0.6f * c + 0.7f * rim) * blot;
                }
                else
                {
                    float n = 0.7f * Noise(ix / info.GrainScale, iy / info.GrainScale, PaperSeed)
                            + 0.3f * Noise(ix / info.GrainScale, iy / info.GrainScale, strokeSeed);
                    a = c * info.Opacity * Math.Clamp(1 - info.Grain * (1 - n) * 1.6f, 0, 1);
                }
                px[i * 4] = color.B; px[i * 4 + 1] = color.G; px[i * 4 + 2] = color.R;
                px[i * 4 + 3] = (byte)Math.Clamp(a * 255, 0, 255);
            }
        Write(mask, px);
        g.DrawImage(mask, bounds.X, bounds.Y, w, h);
    }

    /// <summary>값 잡음 0~1 (격자 해시 + 부드러운 보간)</summary>
    static float Noise(float x, float y, uint seed)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    static float Hash(int x, int y, uint seed)
    {
        uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / 16777216f;
    }

    /// <summary>가로 · 세로 상자 흐림 (반지름 r)</summary>
    static void BoxBlur(float[] v, int w, int h, int r)
    {
        var tmp = new float[v.Length];
        float k = 1f / (2 * r + 1);
        for (int y = 0; y < h; y++)
        {
            float sum = 0;
            for (int x = -r; x <= r; x++) sum += v[y * w + Math.Clamp(x, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = sum * k;
                sum += v[y * w + Math.Min(x + r + 1, w - 1)] - v[y * w + Math.Max(x - r, 0)];
            }
        }
        for (int x = 0; x < w; x++)
        {
            float sum = 0;
            for (int y = -r; y <= r; y++) sum += tmp[Math.Clamp(y, 0, h - 1) * w + x];
            for (int y = 0; y < h; y++)
            {
                v[y * w + x] = sum * k;
                sum += tmp[Math.Min(y + r + 1, h - 1) * w + x] - tmp[Math.Max(y - r, 0) * w + x];
            }
        }
    }

    static byte[] Read(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var px = new byte[b.Width * b.Height * 4];
            for (int y = 0; y < b.Height; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * b.Width * 4, b.Width * 4);
            return px;
        }
        finally { b.UnlockBits(d); }
    }

    static void Write(Bitmap b, byte[] px)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { for (int y = 0; y < b.Height; y++) Marshal.Copy(px, y * b.Width * 4, d.Scan0 + y * d.Stride, b.Width * 4); }
        finally { b.UnlockBits(d); }
    }
}
