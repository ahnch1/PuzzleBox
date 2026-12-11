using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PuzzleBox.Gui.Imaging;

/// <summary>Bitmap ↔ BGRA 바이트 배열 (픽셀 단위 처리용: 실루엣, 차이 추출, 타일 비교)</summary>
public sealed class PixelBuffer
{
    public int Width { get; }
    public int Height { get; }
    /// <summary>B, G, R, A 순서, 줄 사이 여백 없음</summary>
    public byte[] Data { get; }

    public PixelBuffer(int width, int height) { Width = width; Height = height; Data = new byte[width * height * 4]; }

    public static PixelBuffer From(Bitmap bmp)
    {
        var buf = new PixelBuffer(bmp.Width, bmp.Height);
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < bmp.Height; y++)
                Marshal.Copy(d.Scan0 + y * d.Stride, buf.Data, y * bmp.Width * 4, bmp.Width * 4);
        }
        finally { bmp.UnlockBits(d); }
        return buf;
    }

    public Bitmap ToBitmap()
    {
        var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        var d = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < Height; y++)
                Marshal.Copy(Data, y * Width * 4, d.Scan0 + y * d.Stride, Width * 4);
        }
        finally { bmp.UnlockBits(d); }
        return bmp;
    }

    /// <summary>밝기 0~1 (Rec. 601)</summary>
    public float[] Luminance()
    {
        var l = new float[Width * Height];
        for (int i = 0, p = 0; i < l.Length; i++, p += 4)
            l[i] = (Data[p] * 0.114f + Data[p + 1] * 0.587f + Data[p + 2] * 0.299f) / 255f;
        return l;
    }
}
