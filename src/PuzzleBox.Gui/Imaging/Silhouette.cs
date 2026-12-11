using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 원본 → 실루엣 (기획서 4.2): 단색 · 윤곽선 · 짙은 명암 · 윤곽선+옅은 명암(기본).
/// 답안이 있는 퍼즐에서 플레이어가 보는 그림. 메모리에서만 만든다.
///   Threshold   단색: 어두운 쪽으로 칠할 밝기 기준 / 윤곽선: 선으로 잡을 경계 세기 (낮을수록 선이 많음)
///   ShadeAmount 명암 진하기 (0~1)
/// </summary>
public static class Silhouette
{
    static readonly (float B, float G, float R) Ink = (72, 52, 44);       // 짙은 남색 (BGR)
    static readonly (float B, float G, float R) Paper = (246, 242, 240);  // 옅은 회백색

    public static Bitmap Render(Bitmap source, SilhouetteStyle style)
    {
        var src = PixelBuffer.From(source);
        int w = src.Width, h = src.Height;
        var lum = Blur(src.Luminance(), w, h, Math.Max(1, Math.Min(w, h) / 600));
        float t = Math.Clamp(style.Threshold, 0.05f, 0.95f), shade = Math.Clamp(style.ShadeAmount, 0f, 1f);
        float[]? edge = style.Kind is SilhouetteKind.Outline or SilhouetteKind.OutlineShade ? Edges(lum, w, h, t) : null;

        var dst = new PixelBuffer(w, h);
        for (int i = 0, p = 0; i < lum.Length; i++, p += 4)
        {
            float v = style.Kind switch   // 0 = 종이, 1 = 잉크
            {
                SilhouetteKind.Solid => lum[i] < t ? 1f : 0f,
                SilhouetteKind.Outline => edge![i],
                SilhouetteKind.Shade => Math.Clamp((1 - lum[i]) * (0.4f + shade), 0, 1),
                SilhouetteKind.OutlineShade => Math.Max(edge![i], (1 - lum[i]) * shade),
                _ => -1f,
            };
            if (v < 0) { Array.Copy(src.Data, p, dst.Data, p, 4); continue; }   // None: 원본 그대로
            dst.Data[p] = (byte)(Paper.B + (Ink.B - Paper.B) * v);
            dst.Data[p + 1] = (byte)(Paper.G + (Ink.G - Paper.G) * v);
            dst.Data[p + 2] = (byte)(Paper.R + (Ink.R - Paper.R) * v);
            dst.Data[p + 3] = 255;
        }
        return dst.ToBitmap();
    }

    /// <summary>Sobel 경계 세기 → 0~1 (threshold 근처에서 부드럽게)</summary>
    static float[] Edges(float[] l, int w, int h, float threshold)
    {
        var e = new float[l.Length];
        float lo = threshold * 0.35f, hi = lo + 0.12f;
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                int i = y * w + x;
                float gx = l[i - w + 1] + 2 * l[i + 1] + l[i + w + 1] - l[i - w - 1] - 2 * l[i - 1] - l[i + w - 1];
                float gy = l[i + w - 1] + 2 * l[i + w] + l[i + w + 1] - l[i - w - 1] - 2 * l[i - w] - l[i - w + 1];
                float m = MathF.Sqrt(gx * gx + gy * gy);
                e[i] = Math.Clamp((m - lo) / (hi - lo), 0, 1);
            }
        return e;
    }

    /// <summary>상자 흐림 (가로 · 세로 두 번): 잡티를 줄여 선을 매끄럽게</summary>
    static float[] Blur(float[] src, int w, int h, int r)
    {
        var tmp = new float[src.Length];
        var dst = new float[src.Length];
        for (int y = 0; y < h; y++)
        {
            float sum = 0; int row = y * w;
            for (int x = -r; x <= r; x++) sum += src[row + Math.Clamp(x, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                tmp[row + x] = sum / (2 * r + 1);
                sum += src[row + Math.Min(x + r + 1, w - 1)] - src[row + Math.Max(x - r, 0)];
            }
        }
        for (int x = 0; x < w; x++)
        {
            float sum = 0;
            for (int y = -r; y <= r; y++) sum += tmp[Math.Clamp(y, 0, h - 1) * w + x];
            for (int y = 0; y < h; y++)
            {
                dst[y * w + x] = sum / (2 * r + 1);
                sum += tmp[Math.Min(y + r + 1, h - 1) * w + x] - tmp[Math.Max(y - r, 0) * w + x];
            }
        }
        return dst;
    }
}
