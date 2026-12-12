using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Imaging;

/// <summary>원본 비율이 퍼즐 크기와 다를 때 맞추는 방식</summary>
public enum ImageFit
{
    /// <summary>꽉 채움: 넘치는 부분은 잘라냄</summary>
    Fill,
    /// <summary>전체 보이기: 남는 곳은 같은 그림을 흐리게 깐 배경</summary>
    Fit,
    /// <summary>늘이기: 비율을 무시하고 가로 · 세로를 따로 맞춤</summary>
    Stretch,
}

/// <summary>
/// 자르기 보기: 확대(1 이상), 중심 (0~1, 원본 기준), 맞춤 방식.
/// record struct의 new CropView()는 매개변수 기본값을 쓰지 않고 0으로 채우므로 Center를 쓸 것.
/// </summary>
public readonly record struct CropView(double Zoom, double CenterX, double CenterY, ImageFit Fit = ImageFit.Fill)
{
    /// <summary>확대 없이 가운데</summary>
    public static CropView Center => new(1, 0.5, 0.5);
}

/// <summary>퍼즐 이미지 처리 (Windows · System.Drawing). 복호화한 이미지는 메모리에서만 다룬다.</summary>
public static class ImageTools
{
    /// <summary>바이트 → Bitmap (스트림과 분리된 복사본)</summary>
    public static Bitmap Load(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        using var img = Image.FromStream(ms);
        return new Bitmap(img);
    }

    public static byte[] ToPng(Image img)
    {
        using var ms = new MemoryStream();
        img.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// 결과(가로:세로 = aspect) 안에서 원본 그림 전체가 놓이는 자리 (결과 크기 대비 0~1 비율).
    /// 결과보다 큰 쪽은 결과를 덮도록, 작은 쪽은 가운데로 맞춘다 (가장자리에서 더 끌어도 빈 곳이 생기지 않게).
    /// </summary>
    public static RectangleF Placement(Size source, double aspect, CropView view)
    {
        double W = aspect, H = 1, sw = source.Width, sh = source.Height;
        double fx = W / sw, fy = H / sh, zoom = Math.Max(1, view.Zoom);
        var (sx, sy) = view.Fit switch
        {
            ImageFit.Fit => (Math.Min(fx, fy), Math.Min(fx, fy)),
            ImageFit.Stretch => (fx, fy),
            _ => (Math.Max(fx, fy), Math.Max(fx, fy)),
        };
        double dw = sw * sx * zoom, dh = sh * sy * zoom;
        static double Offset(double size, double extent, double center) =>
            size >= extent ? Math.Clamp(extent / 2 - center * size, extent - size, 0) : (extent - size) / 2;
        double ox = Offset(dw, W, view.CenterX), oy = Offset(dh, H, view.CenterY);
        return new RectangleF((float)(ox / W), (float)(oy / H), (float)(dw / W), (float)(dh / H));
    }

    /// <summary>Placement로 실제 쓰인 중심 (원본 기준 0~1)</summary>
    public static CropView Normalize(Size source, double aspect, CropView view)
    {
        var r = Placement(source, aspect, view);
        return view with { CenterX = (0.5 - r.X) / r.Width, CenterY = (0.5 - r.Y) / r.Height };
    }

    /// <summary>맞춤 방식대로 width×height로 (퍼즐 이미지 고정 크기 또는 미리보기 크기)</summary>
    public static Bitmap Crop(Image source, double aspect, CropView view, int width, int height)
    {
        var p = Placement(source.Size, aspect, view);
        var dest = new RectangleF(p.X * width, p.Y * height, p.Width * width, p.Height * height);
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        var visible = RectangleF.Intersect(dest, new RectangleF(0, 0, width, height));
        if (visible.Width < width - 0.5f || visible.Height < height - 0.5f) DrawBlurredBackground(g, source, aspect, width, height);
        if (visible.Width <= 0 || visible.Height <= 0) return bmp;
        // 보이는 부분만 원본에서 골라 그림 (크게 확대해도 가볍게)
        float kx = source.Width / dest.Width, ky = source.Height / dest.Height;
        var src = new RectangleF((visible.X - dest.X) * kx, (visible.Y - dest.Y) * ky, visible.Width * kx, visible.Height * ky);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var attr = new ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);   // 가장자리 번짐 방지
        g.DrawImage(source, Rectangle.Round(visible), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attr);
        return bmp;
    }

    /// <summary>전체 보이기의 여백: 같은 그림을 꽉 채워 아주 작게 줄였다 늘려(흐림) 조금 어둡게</summary>
    static void DrawBlurredBackground(Graphics g, Image source, double aspect, int width, int height)
    {
        int tw = Math.Max(4, (int)Math.Round(24 * Math.Max(1, aspect))), th = Math.Max(4, (int)Math.Round(tw / aspect));
        using var tiny = Crop(source, aspect, CropView.Center, tw, th);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        using var attr = new ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);
        attr.SetColorMatrix(new ColorMatrix { Matrix00 = 0.6f, Matrix11 = 0.6f, Matrix22 = 0.6f });
        g.DrawImage(tiny, new Rectangle(0, 0, width, height), 0, 0, tw, th, GraphicsUnit.Pixel, attr);
    }

    /// <summary>채우기로 맞출 때 잘려 나가는 원본 비율 (0~1)</summary>
    public static double FillLoss(Size source, double aspect)
    {
        double a = (double)source.Width / source.Height;
        return 1 - Math.Min(a, aspect) / Math.Max(a, aspect);
    }

    public static Bitmap Crop(Image source, ImagePreset preset, CropView view) =>
        Crop(source, preset.Aspect, view, preset.Width, preset.Height);

    /// <summary>비율 유지 축소 (긴 변 max)</summary>
    public static Bitmap Thumbnail(Image img, int max = 320)
    {
        double s = Math.Min(1.0, (double)max / Math.Max(img.Width, img.Height));
        return Scale(img, Math.Max(1, (int)(img.Width * s)), Math.Max(1, (int)(img.Height * s)));
    }

    public static Bitmap Scale(Image img, int width, int height)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var attr = new ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(img, new Rectangle(0, 0, width, height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attr);
        return bmp;
    }
}
