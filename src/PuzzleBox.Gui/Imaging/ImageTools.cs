using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PuzzleBox.Core.Model;

namespace PuzzleBox.Gui.Imaging;

/// <summary>
/// 자르기 보기: 확대(1 이상)와 중심 (0~1, 원본 기준).
/// record struct의 new CropView()는 매개변수 기본값을 쓰지 않고 0으로 채우므로 Center를 쓸 것.
/// </summary>
public readonly record struct CropView(double Zoom, double CenterX, double CenterY)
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

    /// <summary>원본에서 preset 비율로 잘라낼 영역 (원본 좌표). 영역은 항상 원본 안</summary>
    public static RectangleF CropRect(Size source, double aspect, CropView view)
    {
        double w = source.Width, h = source.Height;
        if (w / h > aspect) w = h * aspect; else h = w / aspect;
        double zoom = Math.Max(1, view.Zoom);
        w /= zoom; h /= zoom;
        double x = Math.Clamp(view.CenterX * source.Width - w / 2, 0, source.Width - w);
        double y = Math.Clamp(view.CenterY * source.Height - h / 2, 0, source.Height - h);
        return new RectangleF((float)x, (float)y, (float)w, (float)h);
    }

    /// <summary>잘라서 width×height로 (퍼즐 이미지 고정 크기 또는 미리보기 크기)</summary>
    public static Bitmap Crop(Image source, double aspect, CropView view, int width, int height)
    {
        var src = CropRect(source.Size, aspect, view);
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        using var attr = new ImageAttributes();
        attr.SetWrapMode(WrapMode.TileFlipXY);   // 가장자리 번짐 방지
        g.DrawImage(source, new Rectangle(0, 0, width, height), src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, attr);
        return bmp;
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
